using System.Text;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Schema;
using DataSurf.Core.Schema.Batch;
using DataSurf.Core.Schema.Ddl;
using DataSurf.Core.Schema.Dependency;
using DataSurf.Core.Schema.Migration;
using DataSurf.Core.Schema.Sync;

namespace DataSurf.Desktop.Schema.Ddl;

/// <summary>
/// STRUCT-TOOLS 无人值守自检（DS_UI_STRUCT=1）：完整 DDL 导出回查、依赖图节点边、
/// 比较 → 同步 → diff 归零、迁移脚本落盘、ER 图三档缩放导出、批量检索 / 重命名 / 导出 DDL。
/// 读与写都走当前真实会话；探针对象节拍结束后清理。
/// </summary>
internal static class StructToolsSelfCheck
{
    private const string Parent = "ds_st_parent";
    private const string Child = "ds_st_child";
    private const string View = "ds_st_view";
    private const string Scratch = "ds_st_sync";
    private const string Copy = "ds_st_ddl_copy";

    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = Encoding.UTF8;

        for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(500);
        }

        IDbSession? session = window.SessionForDebug;
        IDbSession? fallback = null;
        if (session is null)
        {
            var connectionString = Environment.GetEnvironmentVariable("DS_CONN");
            var providerId = Environment.GetEnvironmentVariable("DS_PROVIDER") ?? "postgres";
            if (!string.IsNullOrWhiteSpace(connectionString) && App.Host is not null)
            {
                fallback = await App.Host.OpenAsync(
                    new ConnectionProfile(providerId, "struct-tools-probe", connectionString), CancellationToken.None);
                session = fallback;
            }
        }

        if (session is null)
        {
            Console.WriteLine("STRUCT session=NO_SESSION");
            return;
        }

        try
        {
            await RunBeatsAsync(window, session, CancellationToken.None);
        }
        finally
        {
            if (fallback is not null)
            {
                try
                {
                    await fallback.DisposeAsync();
                }
                catch (ProviderException)
                {
                    // 清理失败不掩盖主结果
                }
            }
        }
    }

    private static async Task RunBeatsAsync(ShellWindow window, IDbSession session, CancellationToken ct)
    {
        var provider = session.Dialect.Id;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);
        var numbers = new Dictionary<string, string>(StringComparer.Ordinal);

        IReadOnlyList<ContainerInfo> containers;
        try
        {
            containers = await session.GetContainersAsync(ct);
        }
        catch (ProviderException ex)
        {
            Console.WriteLine("STRUCT containers=FAIL:" + ex.Message);
            return;
        }

        var schema = containers.FirstOrDefault()?.Name ?? string.Empty;

        await SeedProbeAsync(session, provider, schema, ct);

        // 1. 完整 DDL：表元数据还原 → 改副本名执行 → 回查存在；视图 / 例程导出长度回读。
        var parentObj = new DbObject(schema, Parent, "table");
        var childObj = new DbObject(schema, Child, "table");
        ExportedDdl parentDdl;
        try
        {
            parentDdl = await ObjectDdlExporter.ExportAsync(session, parentObj, ct);
            flags["ddl_table"] = !string.IsNullOrWhiteSpace(parentDdl.Ddl) ? 1 : 0;
            numbers["ddl_table"] = (parentDdl.Ddl?.Length ?? 0) + " chars";
            await VerifyTableDdlExecutableAsync(session, parentDdl, provider, ct);
            flags["ddl_copy"] = await TableExistsAsync(session, Copy, ct) ? 1 : 0;
        }
        catch (ProviderException ex)
        {
            numbers["ddl_table"] = "FAIL:" + ex.Message;
            parentDdl = new ExportedDdl("table", Parent, null, false, ex.Message);
        }

        var viewObj = new DbObject(schema, View, "view");
        try
        {
            var viewDdl = await ObjectDdlExporter.ExportAsync(session, viewObj, ct);
            flags["ddl_view"] = !string.IsNullOrWhiteSpace(viewDdl.Ddl) ? 1 : 0;
            numbers["ddl_view"] = (viewDdl.Ddl?.Length ?? 0) + " chars";
        }
        catch (ProviderException ex)
        {
            numbers["ddl_view"] = "FAIL:" + ex.Message;
        }

        if (!string.IsNullOrWhiteSpace(parentDdl.Ddl))
        {
            var preview = DdlPreviewWindow.ForDdl("完整 DDL · " + Parent, parentDdl.Note, parentDdl.Ddl, null);
            preview.Show(window);
            await Task.Delay(300);
            StructSnapshot.Capture(preview, "ddl-table");
            preview.Close();
        }

        // 2. 对象依赖：目录条目 + SQLite/MySQL 正文补扫，汇成引用图。
        DepGraph graph;
        IReadOnlyList<DependencyEntry> entries;
        try
        {
            entries = await SchemaDependencies.LoadAsync(session, schema, Parent, "table", ct);
            graph = await DependencyGraphService.BuildAsync(session, parentObj, ct);
            flags["deps"] = 1;
            numbers["deps_nodes"] = graph.Nodes.Count.ToString();
            numbers["deps_edges"] = graph.Edges.Count.ToString();
        }
        catch (ProviderException ex)
        {
            entries = Array.Empty<DependencyEntry>();
            graph = new DepGraph(Array.Empty<DepNode>(), Array.Empty<DepEdge>());
            numbers["deps"] = "FAIL:" + ex.Message;
        }

        var depsWindow = DefinitionDependencyPopup.Show(window, "依赖与引用 · " + Parent, entries, "目录未返回依赖记录");
        await Task.Delay(300);
        StructSnapshot.Capture(depsWindow, "deps-graph");
        depsWindow.Close();

        // 3. 比较 → 同步 → diff 归零：先 DROP 回基线，再 ADD 补齐，两轮快照对比均为零差异。
        List<TableSnapshot> baseline = new();
        List<TableSnapshot> seeded = new();
        try
        {
            baseline = (await SchemaCompare.SnapshotAsync(session, ct)).ToList();
            await CreateScratchAsync(session, provider, schema, ct);
            seeded = (await SchemaCompare.SnapshotAsync(session, ct)).ToList();

            var dropPlan = SchemaSyncPlanBuilder.Plan(baseline, seeded, provider, includeDrops: true);
            await ExecuteStatementsAsync(session, dropPlan.Statements.Where(s => s.Section == "DROP"), ct);
            var afterDrop = (await SchemaCompare.SnapshotAsync(session, ct)).ToList();
            var zeroAfterDrop = SchemaSyncPlanBuilder.Plan(baseline, afterDrop, provider, includeDrops: false);
            flags["sync_drop_zero"] = zeroAfterDrop.AddCount == 0 && zeroAfterDrop.AlterCount == 0 && zeroAfterDrop.DropCount == 0 ? 1 : 0;
            numbers["sync_drop"] = "add=" + zeroAfterDrop.AddCount + " alter=" + zeroAfterDrop.AlterCount + " drop=" + zeroAfterDrop.DropCount;

            var addPlan = SchemaSyncPlanBuilder.Plan(seeded, baseline, provider, includeDrops: false);
            await ExecuteStatementsAsync(session, addPlan.Statements.Where(s => s.Section == "ADD"), ct);
            var afterAdd = (await SchemaCompare.SnapshotAsync(session, ct)).ToList();
            var zeroAfterAdd = SchemaSyncPlanBuilder.Plan(seeded, afterAdd, provider, includeDrops: false);
            flags["sync_add_zero"] = zeroAfterAdd.AddCount == 0 && zeroAfterAdd.AlterCount == 0 && zeroAfterAdd.DropCount == 0 ? 1 : 0;
            numbers["sync_add"] = "add=" + zeroAfterAdd.AddCount + " alter=" + zeroAfterAdd.AlterCount + " drop=" + zeroAfterAdd.DropCount;
            numbers["sync_plan"] = "add=" + addPlan.AddCount + " alter=" + addPlan.AlterCount + " drop=" + addPlan.DropCount;

            var compareWindow = new SchemaCompareWindow(new SessionHost(Array.Empty<IProviderFactory>()), _ => { });
            compareWindow.Show(window);
            await compareWindow.CompareLiveSelfAsync(session);
            await Task.Delay(300);
            StructSnapshot.Capture(compareWindow, "compare-plan");
            compareWindow.Close();
        }
        catch (ProviderException ex)
        {
            numbers["sync"] = "FAIL:" + ex.Message;
        }

        // 4. 迁移脚本：事务包裹 + 文件头摘要，落盘到 artifacts\struct。
        try
        {
            var seedPlan = SchemaSyncPlanBuilder.Plan(seeded, baseline, provider, includeDrops: false);
            var migration = MigrationScriptBuilder.Build("datasurf_probe_src", "datasurf_probe_dst", provider, seedPlan);
            var dir = Path.Combine("artifacts", "struct");
            Directory.CreateDirectory(dir);
            var migrationPath = Path.Combine(dir, "migration-" + provider + ".sql");
            await MigrationScriptBuilder.SaveToFileAsync(migrationPath, migration, ct);
            var wrapped = migration.Text.Contains("begin;", StringComparison.OrdinalIgnoreCase)
                       || migration.Text.Contains("begin transaction", StringComparison.OrdinalIgnoreCase);
            flags["migration"] = wrapped && migration.Text.Contains("源库：", StringComparison.Ordinal) ? 1 : 0;
            numbers["migration"] = migrationPath + " add=" + migration.Add + " alter=" + migration.Alter + " drop=" + migration.Drop;

            var migrationPreview = DdlPreviewWindow.ForDdl("迁移脚本 · " + provider, "事务包裹 · 含文件头摘要", migration.Text, null);
            migrationPreview.Show(window);
            await Task.Delay(300);
            StructSnapshot.Capture(migrationPreview, "migration-file");
            migrationPreview.Close();
        }
        catch (ProviderException ex)
        {
            numbers["migration"] = "FAIL:" + ex.Message;
        }

        // 5. ER 图：表 + 外键布局，三档缩放离屏导出 PNG。
        DiagramWindow? diagram = null;
        try
        {
            diagram = new DiagramWindow(session, schema, window.SettingsForTest);
            diagram.Show(window);
            for (var i = 0; i < 40 && diagram.Current is null; i++)
            {
                await Task.Delay(150);
            }

            numbers["er_tables"] = diagram.Current?.Tables.Count.ToString() ?? "0";
            numbers["er_edges"] = diagram.Current?.Edges.Count.ToString() ?? "0";
            flags["er"] = diagram.Current is not null ? 1 : 0;

            await CaptureErAsync(diagram, 1.0, "er-zoom-100");
            await CaptureErAsync(diagram, 1.5, "er-zoom-150");
            await CaptureErAsync(diagram, 2.0, "er-zoom-200");
        }
        catch (ProviderException ex)
        {
            numbers["er"] = "FAIL:" + ex.Message;
        }
        finally
        {
            diagram?.Close();
        }

        // 6. 批量：检索命中、批量导出 DDL、批量重命名往返、改 schema 口径回读。
        try
        {
            var hits = await DefinitionSearch.SearchAsync(session, "ds_st", ct);
            numbers["batch_search"] = hits.Count.ToString();

            var exported = await ObjectDdlExporter.ExportBatchAsync(
                session, new[] { parentObj, childObj, new DbObject(schema, Scratch, "table") }, ct);
            var exportPlan = BatchOperations.ExportDdl(exported);
            flags["batch_export"] = exportPlan.Statements.Count > 0 ? 1 : 0;
            numbers["batch_export"] = exportPlan.Statements.Count.ToString();

            var renamePlan = BatchOperations.Rename(session.Dialect, new[] { (new BatchSelection(schema, Scratch, "table"), "ds_st_renamed") });
            var renameSql = renamePlan.Statements[0].Sql;
            if (!string.IsNullOrWhiteSpace(renameSql))
            {
                await session.ExecuteAsync(renameSql, ct);
                var renamed = await TableExistsAsync(session, "ds_st_renamed", ct);
                var revert = BatchOperations.Rename(session.Dialect, new[]
                {
                    (new BatchSelection(schema, "ds_st_renamed", "table"), Scratch),
                });
                var revertSql = revert.Statements[0].Sql;
                if (!string.IsNullOrWhiteSpace(revertSql))
                {
                    await session.ExecuteAsync(revertSql, ct);
                }

                flags["batch_rename"] = renamed ? 1 : 0;
                numbers["batch_rename"] = renamed ? "roundtrip=ok" : "rename_missing";
            }

            var schemaPlan = BatchOperations.ChangeSchema(session.Dialect, new[]
            {
                (new BatchSelection(schema, Scratch, "table"), "archive"),
            });
            numbers["batch_changeschema"] = schemaPlan.Statements[0].Sql is null ? "unsupported" : "supported";

            var searchWindow = ObjectSearchWindow.ForTest(window, session, SharedObjectHistory.Instance);
            searchWindow.Show(window);
            await Task.Delay(300);
            var shown = searchWindow.SetQueryForTest("ds_st");
            numbers["batch_search_ui"] = shown.ToString();
            StructSnapshot.Capture(searchWindow, "batch-search");
            searchWindow.Close();
        }
        catch (ProviderException ex)
        {
            numbers["batch"] = "FAIL:" + ex.Message;
        }

        await TeardownAsync(session, provider, schema, ct);

        Console.WriteLine("STRUCT " + Format(flags) + " " + FormatNumbers(numbers) + " session=" + provider);
    }

    private static async Task SeedProbeAsync(IDbSession session, string provider, string schema, CancellationToken ct)
    {
        var dialect = session.Dialect;
        var parentQ = Qualified(dialect, schema, Parent);
        var childQ = Qualified(dialect, schema, Child);
        var viewQ = Qualified(dialect, schema, View);
        var drops = provider.Equals("postgres", StringComparison.OrdinalIgnoreCase)
            ? new[] { "drop view if exists " + viewQ + " cascade", "drop table if exists " + childQ, "drop table if exists " + parentQ }
            : new[] { "drop view if exists " + viewQ, "drop table if exists " + childQ, "drop table if exists " + parentQ };
        foreach (var drop in drops)
        {
            try
            {
                await session.ExecuteAsync(drop, ct);
            }
            catch (ProviderException)
            {
                // 探针清理失败不阻断节拍
            }
        }

        var (parentDdl, childDdl, viewDdl) = SeedDdl(provider, dialect, schema);
        try
        {
            await session.ExecuteAsync(parentDdl, ct);
            await session.ExecuteAsync(childDdl, ct);
            await session.ExecuteAsync(viewDdl, ct);
        }
        catch (ProviderException ex)
        {
            Console.WriteLine("SEED_FAIL [" + ex.Kind + "] " + ex.Message);
        }
    }

    private static (string Parent, string Child, string View) SeedDdl(string provider, ISqlDialect dialect, string schema)
    {
        var parentQ = Qualified(dialect, schema, Parent);
        var childQ = Qualified(dialect, schema, Child);
        var viewQ = Qualified(dialect, schema, View);
        return provider switch
        {
            "mysql" => (
                "create table " + parentQ + " (id int primary key, label text)",
                "create table " + childQ + " (id int primary key, parent_id int, constraint fk_st_child foreign key (parent_id) references " + parentQ + "(id))",
                "create view " + viewQ + " as select id, label from " + parentQ),
            "sqlserver" or "mssql" => (
                "create table " + parentQ + " (id int primary key, label nvarchar(100))",
                "create table " + childQ + " (id int primary key, parent_id int, constraint fk_st_child foreign key (parent_id) references " + parentQ + "(id))",
                "create view " + viewQ + " as select id, label from " + parentQ),
            "sqlite" => (
                "create table " + parentQ + " (id integer primary key, label text)",
                "create table " + childQ + " (id integer primary key, parent_id integer, foreign key (parent_id) references " + parentQ + "(id))",
                "create view " + viewQ + " as select id, label from " + parentQ),
            _ => (
                "create table " + parentQ + " (id int primary key, label text)",
                "create table " + childQ + " (id int primary key, parent_id int references " + parentQ + "(id))",
                "create view " + viewQ + " as select id, label from " + parentQ),
        };
    }

    private static async Task CreateScratchAsync(IDbSession session, string provider, string schema, CancellationToken ct)
    {
        var scratchQ = Qualified(session.Dialect, schema, Scratch);
        var ddl = provider switch
        {
            "mysql" => "create table " + scratchQ + " (id int, note text)",
            "sqlserver" or "mssql" => "create table " + scratchQ + " (id int, note nvarchar(100))",
            "sqlite" => "create table " + scratchQ + " (id integer, note text)",
            _ => "create table " + scratchQ + " (id int, note text)",
        };
        try
        {
            await session.ExecuteAsync(ddl, ct);
        }
        catch (ProviderException ex)
        {
            Console.WriteLine("SCRATCH_FAIL " + ex.Message);
        }
    }

    private static string Qualified(ISqlDialect dialect, string schema, string name) =>
        dialect.Id.Equals("sqlite", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(schema)
            ? dialect.Quote(name)
            : dialect.Quote(schema) + "." + dialect.Quote(name);

    private static async Task VerifyTableDdlExecutableAsync(
        IDbSession session,
        ExportedDdl exported,
        string provider,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(exported.Ddl))
        {
            return;
        }

        var renamed = exported.Ddl
            .Replace(session.Dialect.Quote(Parent), session.Dialect.Quote(Copy), StringComparison.Ordinal);
        try
        {
            await session.ExecuteAsync(renamed, ct);
        }
        catch (ProviderException ex)
        {
            Console.WriteLine("DDL_COPY_FAIL " + ex.Message);
        }
    }

    private static async Task ExecuteStatementsAsync(
        IDbSession session,
        IEnumerable<SyncStatement> statements,
        CancellationToken ct)
    {
        foreach (var statement in statements)
        {
            if (string.IsNullOrWhiteSpace(statement.Sql))
            {
                continue;
            }

            try
            {
                await session.ExecuteAsync(statement.Sql, ct);
            }
            catch (ProviderException ex)
            {
                Console.WriteLine("SYNC_SQL_FAIL [" + statement.Section + "] " + ex.Message);
            }
        }
    }

    private static async Task CaptureErAsync(DiagramWindow diagram, double zoom, string name)
    {
        var suffix = Environment.GetEnvironmentVariable("DS_THEME")?.Equals("light", StringComparison.OrdinalIgnoreCase) == true
            ? "-light"
            : string.Empty;
        var path = Path.Combine(@"C:\ds-wt-struct-tools\artifacts\ui-struct", name + suffix + ".png");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var stats = await diagram.CaptureDiagramAsync(path, zoom);
        Console.WriteLine("ER_SHOT " + stats + " path=" + path);
    }

    private static async Task TeardownAsync(IDbSession session, string provider, string schema, CancellationToken ct)
    {
        var dialect = session.Dialect;
        var viewQ = Qualified(dialect, schema, View);
        var childQ = Qualified(dialect, schema, Child);
        var parentQ = Qualified(dialect, schema, Parent);
        var scratchQ = Qualified(dialect, schema, Scratch);
        var copyQ = Qualified(dialect, schema, Copy);
        var drops = provider.Equals("postgres", StringComparison.OrdinalIgnoreCase)
            ? new[] { "drop view if exists " + viewQ + " cascade", "drop table if exists " + childQ, "drop table if exists " + parentQ, "drop table if exists " + scratchQ, "drop table if exists " + copyQ }
            : new[] { "drop view if exists " + viewQ, "drop table if exists " + childQ, "drop table if exists " + parentQ, "drop table if exists " + scratchQ, "drop table if exists " + copyQ };
        foreach (var drop in drops)
        {
            try
            {
                await session.ExecuteAsync(drop, ct);
            }
            catch (ProviderException)
            {
                // 清理失败不掩盖主结果
            }
        }
    }

    private static async Task<bool> TableExistsAsync(IDbSession session, string table, CancellationToken ct)
    {
        var provider = session.Dialect.Id;
        var lower = table.ToLowerInvariant();
        var sql = provider switch
        {
            "sqlite" => "select count(*) from sqlite_master where lower(name) = '" + lower + "' and type = 'table'",
            "sqlserver" or "mssql" => "select count(*) from sys.tables where lower(name) = '" + lower + "'",
            _ => "select count(*) from information_schema.tables where lower(table_name) = '" + lower + "'",
        };
        try
        {
            var result = await session.ExecuteAsync(sql, ct);
            return result.Rows.Count > 0 && Convert.ToInt32(result.Rows[0][0]) > 0;
        }
        catch (ProviderException)
        {
            return false;
        }
    }

    private static string Format(IReadOnlyDictionary<string, int> flags)
    {
        string[] order =
        [
            "ddl_table", "ddl_view", "ddl_copy", "deps", "sync_drop_zero", "sync_add_zero",
            "migration", "er", "batch_export", "batch_rename",
        ];
        return string.Join(" ", order.Select(key => key + "=" + flags.GetValueOrDefault(key)));
    }

    private static string FormatNumbers(IReadOnlyDictionary<string, string> numbers) =>
        string.Join(" ", numbers.Select(pair => pair.Key + "=" + pair.Value));
}
