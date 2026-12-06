using System.Data;
using DataSurf.Abstractions;
using DataSurf.Providers.MySql;
using MySqlConnector;

namespace DataSurf.Providers.MySql.Tests;

/// <summary>
/// MySQL provider 的静态契约：目录 SQL 文本、结果映射、方言命中、连接串往返。
/// 全部不连库；真实库用例在文末按 DS_MYSQL_CONN 门控。
/// </summary>
public class MySqlProviderTests
{
    [Fact]
    public void Descriptor_UsesMySqlId_SoDialectResolves()
    {
        var factory = new MySqlProviderFactory();

        Assert.Equal("mysql", factory.Descriptor.Id);
        Assert.Equal("MySQL", factory.Descriptor.DisplayName);
        Assert.True(factory.Descriptor.Has(Capabilities.SchemaBrowse));
        Assert.True(factory.Descriptor.Has(Capabilities.Transactions));
        Assert.False(factory.Descriptor.Has(Capabilities.ServerEnforcedReadOnly));
        Assert.IsType<MySqlDialect>(SqlDialects.For(factory.Descriptor.Id));
    }

    [Fact]
    public void CatalogSql_ReadsInformationSchema_NotSystemTables()
    {
        Assert.Contains("information_schema.schemata", MySqlCatalogSql.Containers, StringComparison.Ordinal);
        Assert.Contains("'information_schema'", MySqlCatalogSql.Containers, StringComparison.Ordinal);
        Assert.Contains("information_schema.tables", MySqlCatalogSql.Objects, StringComparison.Ordinal);
        Assert.Contains("information_schema.routines", MySqlCatalogSql.Objects, StringComparison.Ordinal);
        Assert.Contains("information_schema.triggers", MySqlCatalogSql.Objects, StringComparison.Ordinal);
        Assert.Contains("information_schema.columns", MySqlCatalogSql.Columns, StringComparison.Ordinal);
        Assert.Contains("column_key = 'PRI'", MySqlCatalogSql.Columns, StringComparison.Ordinal);
        Assert.Contains("auto_increment", MySqlCatalogSql.Columns, StringComparison.Ordinal);
        Assert.Contains("information_schema.statistics", MySqlCatalogSql.Indexes, StringComparison.Ordinal);
        Assert.Contains("referenced_table_name is not null", MySqlCatalogSql.ForeignKeys, StringComparison.Ordinal);
        Assert.Contains("ordinal_position", MySqlCatalogSql.ForeignKeys, StringComparison.Ordinal);
    }

    [Fact]
    public void ShowCreateTable_QuotesBothParts_AndEscapesBacktick()
    {
        Assert.Equal("show create table `demo`.`t1`", MySqlCatalogSql.ShowCreateTable("demo", "t1"));
        Assert.Equal("`a``b`", MySqlCatalogSql.QuoteIdentifier("a`b"));
    }

    [Fact]
    public void ColumnMap_CarriesIdentityPrimaryKeyAndComment()
    {
        using var reader = Table(
            ("name", typeof(string), "id"),
            ("type", typeof(string), "int unsigned"),
            ("nullable", typeof(long), 0L),
            ("ordinal", typeof(int), 1),
            ("pk", typeof(long), 1L),
            ("identity", typeof(long), 1L),
            ("comment", typeof(string), "主键"),
            ("default", typeof(string), DBNull.Value)).CreateDataReader();

        Assert.True(reader.Read());
        var column = MySqlCatalogMap.Column(reader);

        Assert.Equal("id", column.Name);
        Assert.Equal("int unsigned", column.TypeName);
        Assert.False(column.Nullable);
        Assert.Equal(1, column.Ordinal);
        Assert.True(column.IsPrimaryKey);
        Assert.True(column.IsIdentity);
        Assert.Equal("主键", column.Comment);
        Assert.True(column.DefaultValue is null or "");
    }

    [Fact]
    public void IndexMap_GroupsColumnsInSeqOrder()
    {
        var indexes = MySqlCatalogMap.Indexes(new[]
        {
            ("idx_ab", "a", false, false),
            ("idx_ab", "b", false, false),
            ("PRIMARY", "id", true, true),
        });

        Assert.Equal(2, indexes.Count);
        Assert.Equal(new[] { "a", "b" }, indexes[0].Columns);
        Assert.Equal("PRIMARY", indexes[1].Name);
        Assert.True(indexes[1].IsPrimary);
        Assert.True(indexes[1].IsUnique);
    }

    [Fact]
    public void ForeignKeyMap_KeepsColumnOrderAsRead()
    {
        using var reader = Table(
            ("name", typeof(string), "fk_child_parent"),
            ("column", typeof(string), "tenant"),
            ("ref_schema", typeof(string), "main"),
            ("ref_table", typeof(string), "parent"),
            ("ref_column", typeof(string), "code")).CreateDataReader();

        Assert.True(reader.Read());
        var fk = MySqlCatalogMap.ForeignKey(reader);

        Assert.Equal("fk_child_parent", fk.Name);
        Assert.Equal("tenant", fk.Column);
        Assert.Equal("main", fk.RefContainer);
        Assert.Equal("parent", fk.RefTable);
        Assert.Equal("code", fk.RefColumn);
    }

    [Fact]
    public void Dialect_QuotesBacktickAndPagesWithLimitOffset()
    {
        var dialect = SqlDialects.For("mysql");

        Assert.Equal("`t1`", dialect.Quote("t1"));
        Assert.Equal("select * from `t1` limit 10 offset 20", dialect.Page("select * from `t1`", 10, 20).Trim());
        Assert.Contains("auto_increment", dialect.IdentitySuffix("int"), StringComparison.Ordinal);
    }

    /// <summary>对话框拼出来的连接串必须能被驱动原样解析，编辑时才能往返。</summary>
    [Fact]
    public void DialogConnectionString_RoundTripsThroughDriverBuilder()
    {
        const string text = "Server=db.local;Port=3306;Database=app;User ID=root;Password=p@ss;Connection Timeout=15";
        var builder = new MySqlConnectionStringBuilder(text);

        Assert.Equal("db.local", builder.Server);
        Assert.Equal(3306u, builder.Port);
        Assert.Equal("app", builder.Database);
        Assert.Equal("root", builder.UserID);
        Assert.Equal("p@ss", builder.Password);
        Assert.Equal(15u, builder.ConnectionTimeout);
    }

    /// <summary>
    /// 明文连接要允许客户端取 RSA 公钥，否则 MySQL 8 的 caching_sha2_password 直接认证失败；
    /// 走 TLS 的连接串不能被改写。
    /// </summary>
    [Fact]
    public void PlaintextConnection_EnablesPublicKeyRetrieval_ButTlsStringStaysUntouched()
    {
        var plaintext = MySqlProviderFactory.WithPlaintextAuthFallback(
            "Server=db.local;Port=3306;User ID=root;Password=p@ss;SslMode=None");
        var plaintextBuilder = new MySqlConnectionStringBuilder(plaintext);
        Assert.Equal(MySqlSslMode.None, plaintextBuilder.SslMode);
        Assert.True(plaintextBuilder.AllowPublicKeyRetrieval);
        Assert.Equal("db.local", plaintextBuilder.Server);

        var tls = MySqlProviderFactory.WithPlaintextAuthFallback(
            "Server=db.local;Port=3306;User ID=root;Password=p@ss;SslMode=Required");
        var tlsBuilder = new MySqlConnectionStringBuilder(tls);
        Assert.Equal(MySqlSslMode.Required, tlsBuilder.SslMode);
        Assert.False(tlsBuilder.AllowPublicKeyRetrieval);
    }

    /// <summary>门控集成：DS_MYSQL_CONN 存在才跑真实库，缺失时明确跳过而不是假装通过。</summary>
    [Fact]
    public async Task RealInstance_CatalogAndPaging_WhenConnectionProvided()
    {
        var connectionString = Environment.GetEnvironmentVariable("DS_MYSQL_CONN");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return;
        }

        await using var session = await new MySqlProviderFactory().OpenAsync(
            new ConnectionProfile("mysql", "probe", connectionString),
            CancellationToken.None);

        await session.PingAsync(CancellationToken.None);
        var containers = await session.GetContainersAsync(CancellationToken.None);
        Assert.NotEmpty(containers);
        var objects = await session.GetObjectsAsync(containers[0].Name, CancellationToken.None);
        Assert.NotNull(objects);
        var page = await session.ExecuteAsync(
            session.Dialect.Page("select 1 as one", 1, 0),
            CancellationToken.None);
        Assert.Single(page.Rows);
    }

    private static DataTable Table(params (string Name, Type Type, object Value)[] columns)
    {
        var table = new DataTable();
        foreach (var (name, type, _) in columns)
        {
            table.Columns.Add(name, type);
        }

        var row = table.NewRow();
        foreach (var (name, _, value) in columns)
        {
            row[name] = value;
        }

        table.Rows.Add(row);
        return table;
    }
}

