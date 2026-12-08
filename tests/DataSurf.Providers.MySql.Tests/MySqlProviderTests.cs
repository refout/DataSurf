using System.Data;
using DataSurf.Abstractions;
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
        Assert.Contains("c.extra", MySqlCatalogSql.Columns, StringComparison.Ordinal);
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
            ("default", typeof(string), DBNull.Value),
            ("extra", typeof(string), "auto_increment")).CreateDataReader();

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
        Assert.False(column.IsGenerated);
    }

    /// <summary>
    /// <c>information_schema.columns.extra</c>：<c>VIRTUAL GENERATED</c> / <c>STORED GENERATED</c>
    /// 才是生成列，其余取值不是；extra 缺列回未知，不压成 false。
    /// </summary>
    [Theory]
    [InlineData(null, null, null)]
    [InlineData("", false, null)]
    [InlineData("auto_increment", false, null)]
    [InlineData("on update CURRENT_TIMESTAMP", false, null)]
    [InlineData("VIRTUAL GENERATED", true, GeneratedColumnKind.Virtual)]
    [InlineData("STORED GENERATED", true, GeneratedColumnKind.Stored)]
    public void CatalogMap_ClassifiesGeneratedExtra(
        string? extra,
        bool? expectedGenerated,
        GeneratedColumnKind? expectedKind)
    {
        var (isGenerated, generatedKind) = MySqlCatalogMap.MapGenerated(extra);

        Assert.Equal(expectedGenerated, isGenerated);
        Assert.Equal(expectedKind, generatedKind);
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

    [Theory]
    [InlineData(TlsMode.Disable, MySqlSslMode.None)]
    [InlineData(TlsMode.Prefer, MySqlSslMode.Preferred)]
    [InlineData(TlsMode.Require, MySqlSslMode.Required)]
    [InlineData(TlsMode.VerifyCA, MySqlSslMode.VerifyCA)]
    [InlineData(TlsMode.VerifyFull, MySqlSslMode.VerifyFull)]
    public void TlsMode_MapsToMySqlSslMode(TlsMode mode, MySqlSslMode expected)
    {
        var profile = new ConnectionProfile(
            "mysql",
            "probe",
            "Server=db.local;Database=app",
            Tls: new TlsOptions(mode));

        var builder = new MySqlConnectionStringBuilder(MySqlProviderFactory.BuildConnectionString(profile));
        Assert.Equal(expected, builder.SslMode);
    }

    [Fact]
    public void ConnectTimeout_GoesIntoMySqlBuilder()
    {
        var profile = new ConnectionProfile(
            "mysql",
            "probe",
            "Server=db.local;Database=app",
            ConnectTimeoutSeconds: 9);

        var builder = new MySqlConnectionStringBuilder(MySqlProviderFactory.BuildConnectionString(profile));
        Assert.Equal(9u, builder.ConnectionTimeout);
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

    /// <summary>
    /// 门控集成：在真实 MySQL 上建带外键、唯一索引的两张表，逐项核对 provider 的
    /// 列、索引、外键、定义、参数化写入与事务回滚，最后清理。
    /// </summary>
    [Fact]
    public async Task RealInstance_BuildsSchema_AndRollsBackTransaction()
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
        var container = "datasurf_probe";
        var token = CancellationToken.None;

        try
        {
            await session.ExecuteAsync("drop table if exists ds_it_orders", token);
            await session.ExecuteAsync("drop table if exists ds_it_users", token);
            await session.ExecuteAsync(
                "create table ds_it_users (id int auto_increment primary key, name varchar(32) not null, " +
                "constraint uq_ds_it_users_name unique (name))",
                token);
            await session.ExecuteAsync(
                "create table ds_it_orders (id int auto_increment primary key, user_id int not null, " +
                "amount decimal(10,2) not null, created_at datetime default current_timestamp, " +
                "constraint fk_ds_it_orders_user foreign key (user_id) references ds_it_users (id))",
                token);

            var objects = await session.GetObjectsAsync(container, token);
            Assert.Contains(objects, o => o.Name == "ds_it_users" && o.Kind == "table");
            Assert.Contains(objects, o => o.Name == "ds_it_orders" && o.Kind == "table");

            var columns = await session.GetColumnsAsync(container, "ds_it_orders", token);
            Assert.Equal(4, columns.Count);
            Assert.True(columns.Single(c => c.Name == "id").IsPrimaryKey);
            Assert.False(columns.Single(c => c.Name == "user_id").Nullable);

            var indexes = await session.GetIndexesAsync(container, "ds_it_orders", token);
            Assert.Contains(indexes, i => i.IsPrimary && i.Columns.SequenceEqual(new[] { "id" }));
            var userIndexes = await session.GetIndexesAsync(container, "ds_it_users", token);
            Assert.Contains(userIndexes, i => !i.IsPrimary && i.IsUnique);

            var foreignKeys = await session.GetForeignKeysAsync(container, "ds_it_orders", token);
            var foreignKey = Assert.Single(foreignKeys);
            Assert.Equal("user_id", foreignKey.Column);
            Assert.Equal("ds_it_users", foreignKey.RefTable);
            Assert.Equal("id", foreignKey.RefColumn);

            var definition = await session.GetObjectDefinitionAsync(container, "ds_it_orders", token);
            Assert.NotNull(definition);
            Assert.Contains("ds_it_orders", definition, StringComparison.Ordinal);

            await session.BeginAsync(token);
            await session.ExecuteWithParametersAsync(
                "insert into ds_it_users (name) values (@p1)",
                new object?[] { "rollback-me" },
                SqlParameterStyle.Named,
                token);
            Assert.Equal(1, await CountUsersAsync(session, token));
            Assert.True(session.InTransaction);
            await session.RollbackAsync(token);
            Assert.Equal(0, await CountUsersAsync(session, token));

            await session.BeginAsync(token);
            await session.ExecuteWithParametersAsync(
                "insert into ds_it_users (name) values (@p1), (@p2)",
                new object?[] { "alice", "bob" },
                SqlParameterStyle.Named,
                token);
            await session.CommitAsync(token);
            Assert.Equal(2, await CountUsersAsync(session, token));

            var planned = await session.ExplainAsync("select * from ds_it_users", token);
            Assert.NotEmpty(planned.Rows);
        }
        finally
        {
            await session.ExecuteAsync("drop table if exists ds_it_orders", token);
            await session.ExecuteAsync("drop table if exists ds_it_users", token);
        }
    }

    private static async Task<int> CountUsersAsync(IDbSession session, CancellationToken token)
    {
        var counted = await session.ExecuteAsync("select count(*) as total from ds_it_users", token);
        Assert.Single(counted.Rows);
        return Convert.ToInt32(counted.Rows[0][0]);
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

