using DataSurf.Abstractions;

namespace DataSurf.ContractTests;

/// <summary>方言出口的静态契约：引号、分页、截断不能由界面层自己拼。</summary>
public sealed class SqlDialectTests
{
    [Fact]
    public void ReferencingCatalogSupportedOnPostgresAndSqliteOnly()
    {
        Assert.NotNull(DataSurf.Core.Schema.Dependency.ReferencingRows.CatalogSqlFor("public", "orders", SqlDialects.For("postgres")));
        Assert.NotNull(DataSurf.Core.Schema.Dependency.ReferencingRows.CatalogSqlFor("main", "orders", SqlDialects.For("sqlite")));
        Assert.Null(DataSurf.Core.Schema.Dependency.ReferencingRows.CatalogSqlFor("shop", "orders", SqlDialects.For("mysql")));
        Assert.Null(DataSurf.Core.Schema.Dependency.ReferencingRows.CatalogSqlFor("shop", "orders", SqlDialects.For("sqlserver")));
        Assert.Null(DataSurf.Core.Schema.Dependency.ReferencingRows.CatalogSqlFor("db", "orders", null));
    }
    [Fact]
    public void AnsiQuotesEmbeddedQuotesAndPagesWithOffset()
    {
        var dialect = SqlDialects.For("postgres");
        Assert.Equal("\"a\"\"b\"", dialect.Quote("a\"b"));
        Assert.Equal("select 1 limit 100", dialect.Page("select 1", 100, 0));
        Assert.Equal("select 1 limit 100 offset 200", dialect.Page("select 1", 100, 200));
    }

    [Fact]
    public void MySqlUsesBackticks()
    {
        var dialect = SqlDialects.For("mysql");
        Assert.Equal("`a``b`", dialect.Quote("a`b"));
        Assert.Equal("select 1 limit 50 offset 50", dialect.Page("select 1", 50, 50));
    }

    [Fact]
    public void SqlServerUsesBracketsAndFetch()
    {
        var dialect = SqlDialects.For("sqlserver");
        Assert.Equal("[a]]b]", dialect.Quote("a]b"));
        Assert.Equal("select 1 order by id offset 40 rows fetch next 20 rows only",
            dialect.Page("select 1 order by id", 20, 40));
    }

    [Fact]
    public void UnknownProviderFallsBackToAnsiAndTruncateIsExplicit()
    {
        var dialect = SqlDialects.For("redis");
        Assert.IsType<AnsiSqlDialect>(dialect);
        Assert.Equal("truncate table \"public\".\"orders\";", dialect.Truncate("\"public\".\"orders\""));
    }

    [Fact]
    public void SqliteUsesDeleteInsteadOfTruncate()
    {
        var dialect = SqlDialects.For("sqlite");
        Assert.IsType<SqliteSqlDialect>(dialect);
        Assert.Equal("delete from \"orders\";", dialect.Truncate("\"orders\""));
        Assert.Equal("select 1 limit 10 offset 20", dialect.Page("select 1", 10, 20));
    }

    [Fact]
    public void PostgresWrapsAnalyzeWithBuffersAndTextFormat()
    {
        var dialect = SqlDialects.For("postgres");
        var analyze = dialect.ExplainAnalyze("select 1");
        Assert.NotNull(analyze);
        Assert.Contains("explain", analyze, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("analyze true", analyze, StringComparison.Ordinal);
        Assert.Contains("format text", analyze, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("sqlite")]
    [InlineData("sqlserver")]
    [InlineData("redis")]
    public void OtherDialectsDoNotProvideAnalyze(string providerId)
    {
        Assert.Null(SqlDialects.For(providerId).ExplainAnalyze("select 1"));
        Assert.Null(SqlDialects.For(providerId).ExplainAnalyzeJson("select 1"));
    }

    [Fact]
    public void MySqlWrapsAnalyzeAsExplainAnalyzeAndRawAsTraditional()
    {
        var dialect = SqlDialects.For("mysql");
        Assert.Equal("explain analyze select 1", dialect.ExplainAnalyze("select 1"));
        Assert.Equal("explain format=traditional select 1", dialect.ExplainPlanRaw("select 1"));
    }

    [Fact]
    public void PostgresRawPlanKeepsTextFormat()
    {
        var raw = SqlDialects.For("postgres").ExplainPlanRaw("select 1");
        Assert.NotNull(raw);
        Assert.Contains("format text", raw, StringComparison.Ordinal);
        Assert.EndsWith("select 1", raw, StringComparison.Ordinal);
    }

    [Fact]
    public void SqlServerKeepsAnalyzeAndRawAtSessionLevel()
    {
        var dialect = SqlDialects.For("sqlserver");
        Assert.Null(dialect.ExplainAnalyze("select 1"));
        Assert.Null(dialect.ExplainPlanRaw("select 1"));
    }

    [Fact]
    public void OnlySnowflakeProvidesRoleWarehouseChooser()
    {
        Assert.True(SqlDialects.For("snowflake").SupportsRoleWarehouse);
        Assert.False(SqlDialects.For("postgres").SupportsRoleWarehouse);
        Assert.False(SqlDialects.For("mysql").SupportsRoleWarehouse);
        Assert.False(SqlDialects.For("sqlserver").SupportsRoleWarehouse);
        Assert.False(SqlDialects.For("redis").SupportsRoleWarehouse);
    }

    [Fact]
    public void PostgresWrapsAnalyzeAsJsonForPlanPanel()
    {
        var analyze = SqlDialects.For("postgres").ExplainAnalyzeJson("select 1");
        Assert.NotNull(analyze);
        Assert.Contains("format json", analyze, StringComparison.Ordinal);
        Assert.EndsWith("select 1", analyze, StringComparison.Ordinal);
    }
}
