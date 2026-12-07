using DataSurf.Abstractions;
using DataSurf.Core.Schema.Batch;
using DataSurf.Core.Schema.Ddl;
using DataSurf.Core.Schema.Dependency;
using DataSurf.Core.Schema.Migration;
using DataSurf.Core.Schema.Sync;
using DataSurf.Core.Schema.Diff;

namespace DataSurf.Core.Tests;

/// <summary>STRUCT-TOOLS：依赖图、同步计划、迁移脚本、批量动作的纯口径测试。</summary>
public sealed class StructToolsCoreTests
{
    private static ColumnInfo Col(string name, string type, bool pk = false) =>
        new(name, type, true, 0, pk);

    private static TableSnapshot Table(string schema, string name, params ColumnInfo[] columns) =>
        new(schema, name, columns, Array.Empty<IndexInfo>());

    // ── 依赖图 ──────────────────────────────────────────────────────────────

    [Fact]
    public void DepGraphBuildsBidirectionalEdges()
    {
        var seed = new DbObject("public", "users", "table");
        var entries = new[]
        {
            new DependencyEntry("引用者", "view", "public.orders_view", string.Empty),
            new DependencyEntry("被引用", "table", "public.addresses", string.Empty),
        };

        var graph = DepGraphBuilder.Build(seed, entries);

        Assert.Equal(3, graph.Nodes.Count);
        Assert.Contains(graph.Edges, e => e.Source == "public.orders_view" && e.Target == "public.users");
        Assert.Contains(graph.Edges, e => e.Source == "public.users" && e.Target == "public.addresses");
        Assert.Equal(2, graph.Neighbors("public.users").Count);
    }

    [Fact]
    public void SqliteParserExtractsOnlyKnownNames()
    {
        var sql = "select * from orders join customers on orders.id = customers.user_id";
        var found = SqliteReferenceParser.Extract(sql, new[] { "orders", "customers", "users" });

        Assert.Contains("orders", found);
        Assert.Contains("customers", found);
        Assert.DoesNotContain("users", found);
    }

    // ── 同步计划 ──────────────────────────────────────────────────────────────

    [Fact]
    public void SyncPlanAddsMissingTableAndReportsChangedColumn()
    {
        var desired = new[] { Table("public", "users", Col("id", "int", true), Col("name", "text")) };
        var current = Array.Empty<TableSnapshot>();

        var plan = SchemaSyncPlanBuilder.Plan(desired, current, "postgres", includeDrops: false);

        Assert.Equal(1, plan.AddCount);
        Assert.Equal(0, plan.DropCount);
        Assert.Contains(plan.Statements, s => s.Section == "ADD" && s.Sql.Contains("create table"));
        Assert.Contains(plan.Differences, d => d.Direction == SchemaDiffKind.RightOnly);
    }

    [Fact]
    public void SyncPlanDropStatementsOnlyWhenEnabled()
    {
        var desired = Array.Empty<TableSnapshot>();
        var current = new[] { Table("public", "legacy", Col("id", "int", true)) };

        var conservative = SchemaSyncPlanBuilder.Plan(desired, current, "postgres", includeDrops: false);
        var aggressive = SchemaSyncPlanBuilder.Plan(desired, current, "postgres", includeDrops: true);

        Assert.Equal(0, conservative.DropCount);
        Assert.Equal(1, aggressive.DropCount);
        Assert.Contains(aggressive.Statements, s => s.Section == "DROP" && s.Sql.Contains("drop table"));
    }

    [Fact]
    public void SyncPlanOrdersAddAlterDrop()
    {
        var desired = new[] { Table("public", "users", Col("id", "int", true), Col("email", "text")) };
        var current = new[] { Table("public", "users", Col("id", "int", true), Col("old", "text")) };

        var plan = SchemaSyncPlanBuilder.Plan(desired, current, "postgres", includeDrops: true);

        var sections = plan.Statements.Select(static s => s.Section).ToList();
        var addLast = sections.LastIndexOf("ADD");
        var alterFirst = sections.IndexOf("ALTER");
        var dropFirst = sections.IndexOf("DROP");
        Assert.True(addLast < alterFirst || alterFirst < 0);
        Assert.True(alterFirst < dropFirst || dropFirst < 0);
    }

    [Fact]
    public void SyncPlanIdenticalSnapshotsHaveZeroStatements()
    {
        var snapshot = new[] { Table("public", "users", Col("id", "int", true)) };

        var plan = SchemaSyncPlanBuilder.Plan(snapshot, snapshot, "sqlite", includeDrops: true);

        Assert.Equal(0, plan.AddCount);
        Assert.Equal(0, plan.AlterCount);
        Assert.Equal(0, plan.DropCount);
        Assert.Contains("没有需要同步的语句", plan.ToScript());
    }

    // ── 迁移脚本 ──────────────────────────────────────────────────────────────

    [Fact]
    public void MigrationScriptIncludesHeaderAndTransaction()
    {
        var desired = new[] { Table("public", "users", Col("id", "int", true)) };
        var plan = SchemaSyncPlanBuilder.Plan(desired, Array.Empty<TableSnapshot>(), "postgres", includeDrops: false);

        var file = MigrationScriptBuilder.Build("probe_src", "probe_dst", "postgres", plan,
            new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.FromHours(8)));

        Assert.Contains("源库：probe_src", file.Text);
        Assert.Contains("目标库：probe_dst", file.Text);
        Assert.Contains("2026-12-07 10:00:00", file.Text);
        Assert.Contains("ADD 1", file.Text);
        Assert.Contains("begin;", file.Text);
        Assert.Contains("commit;", file.Text);
    }

    [Fact]
    public void MigrationScriptUsesSqlServerTransactionBoundary()
    {
        var desired = new[] { Table("dbo", "users", Col("id", "int", true)) };
        var plan = SchemaSyncPlanBuilder.Plan(desired, Array.Empty<TableSnapshot>(), "sqlserver", includeDrops: false);

        var file = MigrationScriptBuilder.Build("src", "dst", "sqlserver", plan);

        Assert.Contains("begin transaction;", file.Text);
        Assert.Contains("commit transaction;", file.Text);
    }

    // ── 批量动作 ──────────────────────────────────────────────────────────────

    [Fact]
    public void BatchRenameProducesDialectStatements()
    {
        var selection = new BatchSelection("public", "users", "table");

        var pg = BatchOperations.Rename(new PostgresSqlDialect(), new[] { (selection, "accounts") });
        var mysql = BatchOperations.Rename(new MySqlDialect(), new[] { (selection, "accounts") });
        var mssql = BatchOperations.Rename(new SqlServerDialect(), new[] { (selection, "accounts") });

        Assert.Contains("alter table", pg.Statements[0].Sql);
        Assert.Contains("rename to", pg.Statements[0].Sql);
        Assert.Contains("rename table", mysql.Statements[0].Sql);
        Assert.Contains("sp_rename", mssql.Statements[0].Sql);
    }

    [Fact]
    public void BatchChangeSchemaUnsupportedOnSqlite()
    {
        var selection = new BatchSelection("main", "users", "table");

        var plan = BatchOperations.ChangeSchema(new SqliteSqlDialect(), new[] { (selection, "archive") });

        Assert.Null(plan.Statements[0].Sql);
        Assert.Contains("不支持", plan.Statements[0].Note);
    }

    [Fact]
    public void BatchExportDdlEmitsOneStatementPerObject()
    {
        var exported = new[]
        {
            new ExportedDdl("table", "\"public\".\"users\"", "create table ...", true, "元数据还原"),
            new ExportedDdl("view", "\"public\".\"v\"", "create view ...", true, "服务器原文"),
        };

        var plan = BatchOperations.ExportDdl(exported);

        Assert.Equal(2, plan.Statements.Count);
        Assert.All(plan.Statements, static s => Assert.Equal("export-ddl", s.Action));
    }
}
