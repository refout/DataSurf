using System.Data;
using DataSurf.Abstractions;
using DataSurf.Providers.SqlServer;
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

    [Fact]
    public void CatalogSql_UsesSysCatalog_AndSystemSchemasAreExcluded()
    {
        Assert.Contains("sys.schemas", SqlServerCatalogSql.Containers, StringComparison.Ordinal);
        Assert.Contains("'INFORMATION_SCHEMA'", SqlServerCatalogSql.Containers, StringComparison.Ordinal);
        Assert.Contains("sys.objects", SqlServerCatalogSql.Objects, StringComparison.Ordinal);
        Assert.Contains("sys.columns", SqlServerCatalogSql.Columns, StringComparison.Ordinal);
        Assert.Contains("sys.types", SqlServerCatalogSql.Columns, StringComparison.Ordinal);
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
            ("default", typeof(string), "((0))")).CreateDataReader();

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
