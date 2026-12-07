using DataSurf.Abstractions;
using DataSurf.Core.Schema.Dependency;
using DataSurf.Core.Schema.Diff;
using DataSurf.Core.Schema.Model;

namespace DataSurf.Ui.Tests;

/// <summary>
/// DDL 生成与依赖目录查询的三方言 SQL 口径校验：确认走的是真实系统目录函数/视图，
/// 而不是空串或占位 SQL；差异行分类只在 Core 层做纯计算。
/// </summary>
public sealed class SchemaDdlOpsTests
{
    private static readonly ISqlDialect Postgres = SqlDialects.For("postgres");
    private static readonly ISqlDialect MySql = SqlDialects.For("mysql");
    private static readonly ISqlDialect SqlServer = SqlDialects.For("sqlserver");
    private static readonly ISqlDialect Ansi = SqlDialects.For("sqlite");

    [Fact]
    public void PostgresRoutineDefinitionUsesPgGetFunctiondef()
    {
        var sql = SchemaDefinition.RoutineDefinitionSql(Postgres, "public", "add_total", "function");

        Assert.NotNull(sql);
        Assert.Contains("pg_get_functiondef", sql, StringComparison.Ordinal);
        Assert.Contains("pg_proc", sql, StringComparison.Ordinal);
        Assert.Contains("proname", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void PostgresIndexDefinitionUsesPgGetIndexdef()
    {
        var sql = SchemaDefinition.IndexDefinitionSql(Postgres, "public", "idx_orders_total");

        Assert.NotNull(sql);
        Assert.Contains("pg_get_indexdef", sql, StringComparison.Ordinal);
        Assert.Contains("pg_index", sql, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("function", "show create function")]
    [InlineData("procedure", "show create procedure")]
    public void MySqlRoutineDefinitionUsesShowCreate(string kind, string expectedPrefix)
    {
        var sql = SchemaDefinition.RoutineDefinitionSql(MySql, "app", "do_work", kind);

        Assert.NotNull(sql);
        Assert.StartsWith(expectedPrefix, sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("`app`.`do_work`", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void SqlServerRoutineDefinitionFallsBackToSyscomments()
    {
        var sql = SchemaDefinition.RoutineDefinitionSql(SqlServer, "dbo", "order_total", "function");

        Assert.NotNull(sql);
        Assert.Contains("syscomments", sql, StringComparison.Ordinal);
        Assert.Contains("colid", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void PostgresDependencyQueryHitsPgDepend()
    {
        Assert.Contains("pg_depend", SchemaDependencies.PostgresReferencingSql, StringComparison.Ordinal);
        Assert.Contains("pg_rewrite", SchemaDependencies.PostgresReferencingSql, StringComparison.Ordinal);
        Assert.Contains("pg_proc", SchemaDependencies.PostgresReferencingSql, StringComparison.Ordinal);
        Assert.Contains("to_regclass", SchemaDependencies.PostgresReferencedSql, StringComparison.Ordinal);
    }

    [Fact]
    public void SqlServerDependencyQueryHitsExpressionDependencies()
    {
        Assert.Contains("sys.sql_expression_dependencies", SchemaDependencies.SqlServerReferencingSql, StringComparison.Ordinal);
        Assert.Contains("sys.sql_expression_dependencies", SchemaDependencies.SqlServerReferencedSql, StringComparison.Ordinal);
    }

    [Fact]
    public void MySqlDependencyQueryUsesKeyColumnUsage()
    {
        Assert.Contains("information_schema.key_column_usage", SchemaDependencies.MySqlReferencingForeignKeySql, StringComparison.Ordinal);
        Assert.Contains("referenced_table_name", SchemaDependencies.MySqlReferencingForeignKeySql, StringComparison.Ordinal);
    }

    [Fact]
    public void DiffClassifiesEqualLeftAndRightLines()
    {
        var left = "create table a (\n  id int\n)";
        var right = "create table a (\n  id bigint,\n  name text\n)";

        var lines = SchemaDdlDiff.Compare(left, right);

        Assert.Contains(lines, static line => line.Side == "equal" && line.Text == "create table a (");
        Assert.Contains(lines, static line => line.Side == "left" && line.Text == "  id int");
        Assert.Contains(lines, static line => line.Side == "right" && line.Text == "  id bigint,");
        Assert.Contains(lines, static line => line.Side == "right" && line.Text == "  name text");
    }

    [Fact]
    public void UnsupportedDialectReturnsNullCatalogSqlAndEmptyDependencies()
    {
        Assert.False(SchemaDependencies.SupportsCatalog(Ansi));
        Assert.False(SchemaDefinition.SupportsRoutineDefinition(Ansi));
        Assert.Null(SchemaDefinition.RoutineDefinitionSql(Ansi, "main", "x", "function"));
        Assert.Null(SchemaDefinition.IndexDefinitionSql(Ansi, "main", "x"));
    }
}
