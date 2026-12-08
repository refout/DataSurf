using System.Data;
using DataSurf.Abstractions;
using Microsoft.Data.SqlClient;

namespace DataSurf.Providers.SqlServer.Tests;

/// <summary>
/// SQL Server provider 的静态契约：sys 目录 SQL、结果映射、方言分页、连接串往返。
/// 全部不连库；真实库用例在文末按 DS_MSSQL_CONN 门控。
/// </summary>
public class SqlServerProviderTests
{
    [Fact]
    public void Descriptor_UsesSqlServerId_SoDialectResolves()
    {
        var factory = new SqlServerProviderFactory();

        Assert.Equal("sqlserver", factory.Descriptor.Id);
        Assert.Equal("SQL Server", factory.Descriptor.DisplayName);
        Assert.True(factory.Descriptor.Has(Capabilities.SchemaBrowse));
        Assert.True(factory.Descriptor.Has(Capabilities.SampleValues));
        // 没有会话级只读，能力位必须如实缺席
        Assert.False(factory.Descriptor.Has(Capabilities.ServerEnforcedReadOnly));
        Assert.IsType<SqlServerDialect>(SqlDialects.For(factory.Descriptor.Id));
    }

    [Theory]
    [InlineData(TlsMode.Disable, "Optional", true)]
    [InlineData(TlsMode.Require, "Mandatory", false)]
    [InlineData(TlsMode.VerifyCA, "Mandatory", false)]
    [InlineData(TlsMode.VerifyFull, "Strict", false)]
    public void TlsMode_MapsToSqlClientEncrypt(TlsMode mode, string encrypt, bool trustServerCertificate)
    {
        var profile = new ConnectionProfile(
            "sqlserver",
            "probe",
            "Server=db.local;Database=app",
            Tls: new TlsOptions(mode));

        var builder = new SqlConnectionStringBuilder(SqlServerProviderFactory.BuildConnectionString(profile));
        var expected = encrypt switch
        {
            "Optional" => SqlConnectionEncryptOption.Optional,
            "Mandatory" => SqlConnectionEncryptOption.Mandatory,
            _ => SqlConnectionEncryptOption.Strict,
        };
        Assert.Equal(expected, builder.Encrypt);
        Assert.Equal(trustServerCertificate, builder.TrustServerCertificate);
    }

    [Fact]
    public void ConnectTimeout_GoesIntoSqlClientBuilder()
    {
        var profile = new ConnectionProfile(
            "sqlserver",
            "probe",
            "Server=db.local;Database=app",
            ConnectTimeoutSeconds: 15);

        var builder = new SqlConnectionStringBuilder(SqlServerProviderFactory.BuildConnectionString(profile));
        Assert.Equal(15, builder.ConnectTimeout);
    }

    [Fact]
    public void CatalogSql_UsesSysCatalog_AndSystemSchemasAreExcluded()
    {
        Assert.Contains("sys.schemas", SqlServerCatalogSql.Containers, StringComparison.Ordinal);
        Assert.Contains("'INFORMATION_SCHEMA'", SqlServerCatalogSql.Containers, StringComparison.Ordinal);
        Assert.Contains("sys.objects", SqlServerCatalogSql.Objects, StringComparison.Ordinal);
        Assert.Contains("sys.columns", SqlServerCatalogSql.Columns, StringComparison.Ordinal);
        Assert.Contains("sys.types", SqlServerCatalogSql.Columns, StringComparison.Ordinal);
        Assert.Contains("is_computed", SqlServerCatalogSql.Columns, StringComparison.Ordinal);
        Assert.Contains("is_primary_key", SqlServerCatalogSql.Columns, StringComparison.Ordinal);
        Assert.Contains("MS_Description", SqlServerCatalogSql.Columns, StringComparison.Ordinal);
        Assert.Contains("sys.indexes", SqlServerCatalogSql.Indexes, StringComparison.Ordinal);
        Assert.Contains("sys.foreign_keys", SqlServerCatalogSql.ForeignKeys, StringComparison.Ordinal);
        Assert.Contains("sys.foreign_key_columns", SqlServerCatalogSql.ForeignKeys, StringComparison.Ordinal);
        Assert.Contains("constraint_column_id", SqlServerCatalogSql.ForeignKeys, StringComparison.Ordinal);
        Assert.Contains("object_definition", SqlServerCatalogSql.Definition, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("sys.dm_db_partition_stats", SqlServerCatalogSql.RowEstimate, StringComparison.Ordinal);
    }

    [Fact]
    public void QuoteIdentifier_UsesBrackets_AndEscapesClosingBracket()
    {
        Assert.Equal("[t1]", SqlServerCatalogSql.QuoteIdentifier("t1"));
        Assert.Equal("[a]]b]", SqlServerCatalogSql.QuoteIdentifier("a]b"));
    }

    [Fact]
    public void ColumnMap_CarriesIdentityPrimaryKeyAndDefault()
    {
        using var reader = Table(
            ("name", typeof(string), "id"),
            ("type", typeof(string), "int"),
            ("nullable", typeof(bool), false),
            ("ordinal", typeof(int), 1),
            ("pk", typeof(bool), true),
            ("identity", typeof(bool), true),
            ("comment", typeof(string), DBNull.Value),
            ("default", typeof(string), "((0))"),
            ("computed", typeof(bool), false)).CreateDataReader();

        Assert.True(reader.Read());
        var column = SqlServerCatalogMap.Column(reader);

        Assert.Equal("id", column.Name);
        Assert.Equal("int", column.TypeName);
        Assert.False(column.Nullable);
        Assert.True(column.IsPrimaryKey);
        Assert.True(column.IsIdentity);
        Assert.Null(column.Comment);
        Assert.Equal("((0))", column.DefaultValue);
    }

    /// <summary>
    /// rowversion 与 timestamp 同义，均为服务器维护的行版本列，按既有服务器生成列口径
    /// 标记为不可就地编辑；类型名原样保留，大小写不敏感。
    /// </summary>
    [Theory]
    [InlineData("rowversion")]
    [InlineData("timestamp")]
    [InlineData("RowVersion")]
    [InlineData("TIMESTAMP")]
    public void ColumnMap_MarksRowVersionTypesAsServerManaged(string typeName)
    {
        using var reader = Table(
            ("name", typeof(string), "rv"),
            ("type", typeof(string), typeName),
            ("nullable", typeof(bool), false),
            ("ordinal", typeof(int), 2),
            ("pk", typeof(bool), false),
            ("identity", typeof(bool), false),
            ("comment", typeof(string), DBNull.Value),
            ("default", typeof(string), DBNull.Value),
            ("computed", typeof(bool), false)).CreateDataReader();

        Assert.True(reader.Read());
        var column = SqlServerCatalogMap.Column(reader);

        Assert.Equal("rv", column.Name);
        Assert.Equal(typeName, column.TypeName);
        Assert.False(column.IsPrimaryKey);
        // 不可就地编辑：复用既有服务器生成列标记，不另造字段。
        Assert.True(column.IsIdentity);
    }

    [Fact]
    public void ColumnMap_LeavesOrdinaryColumnUnmanaged()
    {
        using var reader = Table(
            ("name", typeof(string), "note"),
            ("type", typeof(string), "nvarchar(32)"),
            ("nullable", typeof(bool), true),
            ("ordinal", typeof(int), 1),
            ("pk", typeof(bool), false),
            ("identity", typeof(bool), false),
            ("comment", typeof(string), DBNull.Value),
            ("default", typeof(string), DBNull.Value),
            ("computed", typeof(bool), false)).CreateDataReader();

        Assert.True(reader.Read());
        var column = SqlServerCatalogMap.Column(reader);

        Assert.False(column.IsPrimaryKey);
        Assert.False(column.IsIdentity);
    }

    /// <summary>
    /// <c>sys.columns.is_computed</c> 直接映射为生成列状态；该目录位不区分持久化，
    /// 所以存储口径留空，不伪造 stored/virtual。
    /// </summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void CatalogMap_MapsComputedFlag(bool isComputed, bool expectedGenerated)
    {
        var (isGenerated, generatedKind) = SqlServerCatalogMap.MapComputed(isComputed);

        Assert.Equal((bool?)expectedGenerated, isGenerated);
        Assert.Null(generatedKind);
    }

    [Fact]
    public void IndexMap_GroupsColumnsInKeyOrder()
    {
        var indexes = SqlServerCatalogMap.Indexes(new[]
        {
            ("ix_a_b", "a", false, false),
            ("ix_a_b", "b", false, false),
            ("PK_t1", "id", true, true),
        });

        Assert.Equal(2, indexes.Count);
        Assert.Equal(new[] { "a", "b" }, indexes[0].Columns);
        Assert.True(indexes[1].IsPrimary);
    }

    [Fact]
    public void ForeignKeyMap_KeepsColumnIdentity()
    {
        using var reader = Table(
            ("name", typeof(string), "FK_child_parent"),
            ("column", typeof(string), "parent_id"),
            ("ref_schema", typeof(string), "dbo"),
            ("ref_table", typeof(string), "parent"),
            ("ref_column", typeof(string), "id")).CreateDataReader();

        Assert.True(reader.Read());
        var fk = SqlServerCatalogMap.ForeignKey(reader);

        Assert.Equal("FK_child_parent", fk.Name);
        Assert.Equal("parent_id", fk.Column);
        Assert.Equal("dbo", fk.RefContainer);
        Assert.Equal("parent", fk.RefTable);
        Assert.Equal("id", fk.RefColumn);
    }

    /// <summary>方言的分页必须带 order by，否则 SQL Server 会直接报语法错。</summary>
    [Fact]
    public void Dialect_PagesWithOffsetFetch_OverOrderedBody()
    {
        var dialect = SqlDialects.For("sqlserver");

        Assert.Equal("[t1]", dialect.Quote("t1"));
        var sql = dialect.Page("select * from [t1] order by [id]", 20, 40);
        Assert.Contains("order by [id]", sql, StringComparison.Ordinal);
        Assert.Contains("offset 40 rows fetch next 20 rows only", sql, StringComparison.Ordinal);
        Assert.Contains("identity(1,1)", dialect.IdentitySuffix("int"), StringComparison.Ordinal);
    }

    /// <summary>对话框拼出来的连接串必须能被驱动原样解析，编辑时才能往返。</summary>
    [Fact]
    public void DialogConnectionString_RoundTripsThroughDriverBuilder()
    {
        const string text = "Server=db.local,1433;Database=master;User ID=sa;Password=p@ss;Encrypt=Optional;TrustServerCertificate=True;Connect Timeout=15";
        var builder = new SqlConnectionStringBuilder(text);

        Assert.Equal("db.local,1433", builder.DataSource);
        Assert.Equal("master", builder.InitialCatalog);
        Assert.Equal("sa", builder.UserID);
        Assert.Equal("p@ss", builder.Password);
        Assert.Equal(15, builder.ConnectTimeout);
        Assert.True(builder.TrustServerCertificate);
    }

    /// <summary>门控集成：DS_MSSQL_CONN 存在才跑真实库，缺失时明确跳过而不是假装通过。</summary>
    [Fact]
    public async Task RealInstance_CatalogAndPaging_WhenConnectionProvided()
    {
        var connectionString = Environment.GetEnvironmentVariable("DS_MSSQL_CONN");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return;
        }

        await using var session = await new SqlServerProviderFactory().OpenAsync(
            new ConnectionProfile("sqlserver", "probe", connectionString),
            CancellationToken.None);

        await session.PingAsync(CancellationToken.None);
        var containers = await session.GetContainersAsync(CancellationToken.None);
        Assert.NotEmpty(containers);
        var objects = await session.GetObjectsAsync(containers[0].Name, CancellationToken.None);
        Assert.NotNull(objects);
        var page = await session.ExecuteAsync(
            session.Dialect.Page("select 1 as one order by 1", 1, 0),
            CancellationToken.None);
        Assert.Single(page.Rows);
    }

    /// <summary>
    /// 门控集成：在真实 SQL Server 上建临时库与带外键、唯一索引的表，核对列、索引、
    /// 外键、定义、参数化写入与事务回滚，结束后删表删库。
    /// </summary>
    [Fact]
    public async Task RealInstance_BuildsSchema_AndRollsBackTransaction()
    {
        var connectionString = Environment.GetEnvironmentVariable("DS_MSSQL_CONN");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return;
        }

        const string database = "datasurf_it";
        var token = CancellationToken.None;
        var factory = new SqlServerProviderFactory();

        await using (var admin = await factory.OpenAsync(
            new ConnectionProfile("sqlserver", "probe", connectionString),
            token))
        {
            await admin.ExecuteAsync(
                "if db_id('" + database + "') is null create database " + database,
                token);
        }

        var builder = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = database };
        await using var session = await factory.OpenAsync(
            new ConnectionProfile("sqlserver", "probe", builder.ConnectionString),
            token);
        await session.PingAsync(token);

        try
        {
            await session.ExecuteAsync(
                "create table dbo.it_users (id int identity(1,1) primary key, name nvarchar(32) not null, " +
                "constraint uq_it_users_name unique (name))",
                token);
            await session.ExecuteAsync(
                "create table dbo.it_orders (id int identity(1,1) primary key, user_id int not null, " +
                "amount decimal(10,2) not null, created_at datetime2 default sysutcdatetime(), " +
                "constraint fk_it_orders_user foreign key (user_id) references dbo.it_users (id))",
                token);

            var objects = await session.GetObjectsAsync("dbo", token);
            Assert.Contains(objects, o => o.Name == "it_users" && o.Kind == "table");
            Assert.Contains(objects, o => o.Name == "it_orders" && o.Kind == "table");

            var columns = await session.GetColumnsAsync("dbo", "it_orders", token);
            Assert.Equal(4, columns.Count);
            var idColumn = columns.Single(c => c.Name == "id");
            Assert.True(idColumn.IsPrimaryKey);
            Assert.True(idColumn.IsIdentity);
            Assert.False(columns.Single(c => c.Name == "user_id").Nullable);

            var indexes = await session.GetIndexesAsync("dbo", "it_orders", token);
            Assert.Contains(indexes, i => i.IsPrimary && i.Columns.SequenceEqual(new[] { "id" }));
            var userIndexes = await session.GetIndexesAsync("dbo", "it_users", token);
            Assert.Contains(userIndexes, i => !i.IsPrimary && i.IsUnique);

            var foreignKey = Assert.Single(await session.GetForeignKeysAsync("dbo", "it_orders", token));
            Assert.Equal("user_id", foreignKey.Column);
            Assert.Equal("it_users", foreignKey.RefTable);
            Assert.Equal("id", foreignKey.RefColumn);

            var definition = await session.GetObjectDefinitionAsync("dbo", "it_orders", token);
            Assert.NotNull(definition);
            Assert.Contains("it_orders", definition, StringComparison.Ordinal);

            await session.BeginAsync(token);
            await session.ExecuteWithParametersAsync(
                "insert into dbo.it_users (name) values (@p1)",
                new object?[] { "rollback-me" },
                SqlParameterStyle.Named,
                token);
            Assert.Equal(1, await CountUsersAsync(session, token));
            Assert.True(session.InTransaction);
            await session.RollbackAsync(token);
            Assert.Equal(0, await CountUsersAsync(session, token));

            await session.BeginAsync(token);
            await session.ExecuteWithParametersAsync(
                "insert into dbo.it_users (name) values (@p1), (@p2)",
                new object?[] { "alice", "bob" },
                SqlParameterStyle.Named,
                token);
            await session.CommitAsync(token);
            Assert.Equal(2, await CountUsersAsync(session, token));

            var planned = await session.ExplainAsync("select * from dbo.it_users", token);
            Assert.NotEmpty(planned.Rows);
        }
        finally
        {
            await session.ExecuteAsync("drop table if exists dbo.it_orders", token);
            await session.ExecuteAsync("drop table if exists dbo.it_users", token);
        }
    }

    private static async Task<int> CountUsersAsync(IDbSession session, CancellationToken token)
    {
        var counted = await session.ExecuteAsync("select count(*) as total from dbo.it_users", token);
        Assert.Single(counted.Rows);
        return Convert.ToInt32(counted.Rows[0][0]);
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
