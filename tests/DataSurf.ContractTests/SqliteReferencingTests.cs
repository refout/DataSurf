using DataSurf.Abstractions;
using DataSurf.Providers.Redis;
using DataSurf.Providers.Sqlite;
using DataSurf.Core.Schema.Dependency;

namespace DataSurf.ContractTests;

/// <summary>
/// SQLite 反向引用：临时文件库建父表 + 两个子表（其中一个是组合外键），
/// 跑目录查询、按 seq 分组保序、生成 SELECT 并在真实库上查到引用行。
/// </summary>
public sealed class SqliteReferencingTests : IAsyncLifetime
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "ds-ref-" + Guid.NewGuid().ToString("N")[..8] + ".db");
    private SqliteProviderFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new SqliteProviderFactory();
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        try
        {
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }
        }
        catch (IOException)
        {
            // 连接池还没释放文件句柄，临时目录里的残留下次开跑前会覆盖，这里不阻断用例。
        }

        return Task.CompletedTask;
    }

    private ConnectionProfile Profile() =>
        new("sqlite", "contract", "Data Source=" + _path, false);

    [Fact]
    public async Task CatalogListsChildrenWithCompositeKeyInSeqOrder()
    {
        await using var session = await _factory.OpenAsync(Profile(), CancellationToken.None);
        await session.ExecuteAsync("create table parent(id integer primary key, code text, unique(id, code))", CancellationToken.None);
        await session.ExecuteAsync("create table child_a(parent_id integer references parent(id))", CancellationToken.None);
        await session.ExecuteAsync(
            "create table child_b(parent_id integer, tenant text, foreign key(parent_id, tenant) references parent(id, code))",
            CancellationToken.None);
        await session.ExecuteAsync("insert into parent values (1, 'x')", CancellationToken.None);
        await session.ExecuteAsync("insert into child_a values (1)", CancellationToken.None);
        await session.ExecuteAsync("insert into child_b values (1, 'x')", CancellationToken.None);

        var dialect = session.Dialect;
        Assert.Equal("sqlite", dialect.Id);

        var catalogSql = ReferencingRows.CatalogSqlFor("main", "parent", dialect);
        Assert.NotNull(catalogSql);

        var catalog = await session.ExecuteAsync(catalogSql!, CancellationToken.None);
        var keys = ReferencingRows.Parse(catalog);

        Assert.Equal(2, keys.Count);
        var byTable = keys.ToDictionary(key => key.Table, StringComparer.Ordinal);
        Assert.Equal(
            new[] { "child_a", "child_b" },
            byTable.Keys.OrderBy(table => table, StringComparer.Ordinal).ToArray());

        var single = byTable["child_a"];
        Assert.Equal("main", single.Schema);
        Assert.Equal("child_a", single.Table);
        Assert.Equal(new[] { "parent_id" }, single.Columns);
        Assert.Equal(new[] { "id" }, single.ReferencedColumns);

        var composite = byTable["child_b"];
        Assert.Equal("main", composite.Schema);
        Assert.Equal("child_b", composite.Table);
        Assert.Equal(new[] { "parent_id", "tenant" }, composite.Columns);
        Assert.Equal(new[] { "id", "code" }, composite.ReferencedColumns);

        // 生成的 SELECT 在真实库上可执行，并按父键值查到引用行。
        var parentValues = new Dictionary<string, object?> { ["id"] = 1, ["code"] = "x" };
        foreach (var key in keys)
        {
            var selectSql = ReferencingRows.SelectFor(key, parentValues, dialect: dialect);
            Assert.NotNull(selectSql);
            Assert.Contains("\"main\".\"" + key.Table + "\"", selectSql!, StringComparison.Ordinal);

            var rows = await session.ExecuteAsync(selectSql!, CancellationToken.None);
            Assert.Single(rows.Rows);
        }
    }

    [Fact]
    public void NonRelationalDialectsAreUnsupported()
    {
        Assert.Null(ReferencingRows.CatalogSqlFor("shop", "orders", SqlDialects.For("mysql")));
        Assert.Null(ReferencingRows.CatalogSqlFor("shop", "orders", SqlDialects.For("sqlserver")));
        Assert.Null(ReferencingRows.CatalogSqlFor("db", "orders", null));

        Assert.False(ReferencingRows.SupportsCatalog(SqlDialects.For("mysql")));
        Assert.False(ReferencingRows.SupportsCatalog(SqlDialects.For("sqlserver")));
        Assert.False(ReferencingRows.SupportsCatalog(null));
        Assert.True(ReferencingRows.SupportsCatalog(SqlDialects.For("sqlite")));
        Assert.True(ReferencingRows.SupportsCatalog(SqlDialects.For("postgres")));

        // Redis 是非关系型 provider：不声明关系型元数据/目录浏览能力，反向引用目录对它不开放。
        var redis = new RedisProviderFactory().Descriptor;
        Assert.False(redis.Has(Capabilities.Metadata));
        Assert.False(redis.Has(Capabilities.SchemaBrowse));
    }
}
