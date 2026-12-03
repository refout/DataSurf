using DataSurf.Abstractions;
using DataSurf.Providers.Sqlite;

namespace DataSurf.ContractTests;

/// <summary>
/// 事务、脚本、执行计划、对象定义四条新能力，在 SQLite 上端到端跑一遍。
/// 用临时文件库，退出即删，不需要外部服务。
/// </summary>
public sealed class SqliteWorkflowTests : IAsyncLifetime
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "ds-contract-" + Guid.NewGuid().ToString("N")[..8] + ".db");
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

    private ConnectionProfile Profile(bool readOnly = false) =>
        new("sqlite", "contract", "Data Source=" + _path, readOnly);

    [Fact]
    public async Task CommitPersistsAndRollbackDiscards()
    {
        await using var session = await _factory.OpenAsync(Profile(), CancellationToken.None);
        await session.ExecuteAsync("create table t(id integer primary key, name text)", CancellationToken.None);

        await session.BeginAsync(CancellationToken.None);
        await session.ExecuteAsync("insert into t values (1, 'committed')", CancellationToken.None);
        Assert.True(session.InTransaction);
        await session.CommitAsync(CancellationToken.None);
        Assert.False(session.InTransaction);

        await session.BeginAsync(CancellationToken.None);
        await session.ExecuteAsync("insert into t values (2, 'rolled back')", CancellationToken.None);
        await session.RollbackAsync(CancellationToken.None);

        var rows = await session.ExecuteAsync("select id, name from t order by id", CancellationToken.None);
        Assert.Single(rows.Rows);
        Assert.Equal("committed", rows.Rows[0][1]);
    }

    [Fact]
    public async Task DisposeRollsBackUncommittedWork()
    {
        await using (var first = await _factory.OpenAsync(Profile(), CancellationToken.None))
        {
            await first.ExecuteAsync("create table t(id integer primary key)", CancellationToken.None);
        }

        var session = await _factory.OpenAsync(Profile(), CancellationToken.None);
        await session.BeginAsync(CancellationToken.None);
        await session.ExecuteAsync("insert into t values (1)", CancellationToken.None);
        await session.DisposeAsync();

        await using var check = await _factory.OpenAsync(Profile(), CancellationToken.None);
        var rows = await check.ExecuteAsync("select count(*) as n from t", CancellationToken.None);
        Assert.Equal(0L, Convert.ToInt64(rows.Rows[0][0]));
    }

    [Fact]
    public async Task ScriptRunsStatementsInOrderAndRollsBackTogether()
    {
        var pipeline = new DataSurf.Core.ExecutionPipeline();
        await using var session = await _factory.OpenAsync(Profile(), CancellationToken.None);

        var outcomes = await pipeline.RunScriptAsync(
            session,
            "create table t(id integer primary key, name text);\ninsert into t values (1, 'a;b');\n-- 注释里带 ; 不算语句\nselect * from t;",
            CancellationToken.None);
        Assert.Equal(3, outcomes.Count);
        Assert.Single(outcomes[2].Result.Rows);

        await session.BeginAsync(CancellationToken.None);
        await Assert.ThrowsAnyAsync<ProviderException>(async () =>
            await pipeline.RunScriptAsync(
                session,
                "insert into t values (2, 'x'); insert into t values (1, 'dup');",
                CancellationToken.None));
        await session.RollbackAsync(CancellationToken.None);

        var rows = await session.ExecuteAsync("select count(*) as n from t", CancellationToken.None);
        Assert.Equal(1L, Convert.ToInt64(rows.Rows[0][0]));
    }

    [Fact]
    public async Task ExplainAndDefinitionWork()
    {
        var pipeline = new DataSurf.Core.ExecutionPipeline();
        await using var session = await _factory.OpenAsync(Profile(), CancellationToken.None);
        await pipeline.RunAsync(session, "create table t(id integer primary key, name text not null)", CancellationToken.None);

        var plan = await session.ExplainAsync("select * from t where id = 1", CancellationToken.None);
        Assert.NotEmpty(plan.Rows);

        var definition = await session.GetObjectDefinitionAsync("main", "t", CancellationToken.None);
        Assert.NotNull(definition);
        Assert.Contains("create table t", definition!, StringComparison.OrdinalIgnoreCase);

        Assert.Null(await session.GetObjectDefinitionAsync("main", "missing_table", CancellationToken.None));
    }
}
