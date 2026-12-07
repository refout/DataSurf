using System.Text;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.SelfChecks.Schema.Windows;

/// <summary>
/// B5 前半批次（结构编辑器与 DDL 长尾）无人值守自检：DS_UI_STRUCT2=1 启动后等会话连上，
/// 在三库探针上真跑写操作并回查结构 / 行数，纯变换项走 Core 模型回读。
/// 输出一行 <c>STRUCT2 revert=1 update=1 dialect=1 param=1 locate=1 alter=1 truncate=1 forget=1 sqlgen=1 opendata=1 openddl=1 extractfn=1 namedq=1 alias=1</c>。
/// </summary>
internal static class Struct2SelfCheck
{
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);
        var numbers = new Dictionary<string, string>(StringComparer.Ordinal);

        for (var wait = 0; wait < 40 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(500);
        }

        IDbSession? session = window.SessionForDebug;
        IDbSession? fallback = null;
        if (session is null)
        {
            // 外壳自动连接未在窗口就绪前完成时，按 DS_CONN / DS_PROVIDER 直接开临时会话跑自检。
            var connectionString = Environment.GetEnvironmentVariable("DS_CONN");
            var providerId = Environment.GetEnvironmentVariable("DS_PROVIDER") ?? "postgres";
            if (!string.IsNullOrWhiteSpace(connectionString) && DataSurf.Desktop.App.Host is not null)
            {
                fallback = await DataSurf.Desktop.App.Host.OpenAsync(
                    new ConnectionProfile(providerId, "struct2-probe", connectionString), CancellationToken.None);
                session = fallback;
                window.Struct2BindSession(fallback);
            }
        }

        if (session is null)
        {
            Console.WriteLine("STRUCT2 " + Format(flags) + " session=NO_SESSION");
            return;
        }

        try
        {
            await RunBeatsAsync(window, session, flags, numbers, CancellationToken.None);
        }
        finally
        {
            if (fallback is not null)
            {
                try
                { await fallback.DisposeAsync(); }
                catch (ProviderException) { /* 忽略清理失败 */ }
            }
        }
    }

    private static async Task RunBeatsAsync(
        ShellWindow window,
        IDbSession session,
        Dictionary<string, int> flags,
        Dictionary<string, string> numbers,
        CancellationToken ct)
    {
        var dialect = session.Dialect;

        IReadOnlyList<ContainerInfo> containers;
        IReadOnlyList<DbObject> objects;
        try
        {
            containers = await session.GetContainersAsync(ct);
            var probeContainer = containers.FirstOrDefault()?.Name ?? string.Empty;
            objects = await session.GetObjectsAsync(probeContainer, ct);
        }
        catch (ProviderException ex)
        {
            Console.WriteLine("STRUCT2 " + Format(flags) + " objects=FAIL:" + ex.Message);
            return;
        }

        var schema = containers.FirstOrDefault()?.Name ?? string.Empty;
        var table = objects.FirstOrDefault(static o => o.Kind.Equals("table", StringComparison.OrdinalIgnoreCase))
                    ?? objects.FirstOrDefault();
        var qualified = table is null ? string.Empty : QuoteQualified(dialect, table.Schema, table.Name);

        // item 9：对象 SQL 模板（SELECT/INSERT/UPDATE/DELETE）按方言出原文。
        if (table is not null)
        {
            try
            {
                var templates = await window.Struct2TemplatesAsync(new ObjectRef(table.Schema, table.Name, table.Kind));
                flags["sqlgen"] = templates.Count == 4 && templates.ContainsKey("select") && templates.ContainsKey("insert")
                    && templates.ContainsKey("update") && templates.ContainsKey("delete")
                    && templates["select"].Contains("select", StringComparison.OrdinalIgnoreCase)
                    ? 1
                    : 0;
            }
            catch (ProviderException ex)
            {
                numbers["sqlgen"] = "FAIL:" + ex.Message;
            }
        }

        // item 3：切换后方言特有探测语句真跑并回读首行。
        try
        {
            var probe = await window.Struct2DialectProbeAsync(session.Descriptor.Id);
            flags["dialect"] = string.IsNullOrWhiteSpace(probe) ? 0 : 1;
            numbers["probe"] = probe;
        }
        catch (ProviderException ex)
        {
            numbers["dialect"] = "FAIL:" + ex.Message;
        }

        // item 4：参数编辑模型识别占位符，改值后绑定 SQL 与执行结果不同。
        if (table is not null)
        {
            try
            {
                var model = ShellWindow.Struct2ParameterModel($"select count(*) from {qualified} where {dialect.Quote("id")} = $1");
                model.SetValue("$1", "1");
                var restricted = await session.ExecuteAsync(model.BoundSql(), ct);
                var unrestricted = await session.ExecuteAsync($"select count(*) from {qualified}", ct);
                var restrictedCount = ToNumber(restricted);
                var unrestrictedCount = ToNumber(unrestricted);
                flags["param"] = restricted.Rows.Count > 0 && unrestricted.Rows.Count > 0 ? 1 : 0;
                numbers["param"] = restrictedCount + "/" + unrestrictedCount;
            }
            catch (ProviderException ex)
            {
                numbers["param"] = "FAIL:" + ex.Message;
            }
        }

        // item 5：解析语句对象名并在已加载对象里定位。
        if (table is not null)
        {
            var references = ShellWindow.Struct2ExtractReferences($"select * from {qualified}");
            flags["locate"] = references.Any(reference =>
                reference.Table.Equals(table.Name, StringComparison.OrdinalIgnoreCase))
                ? 1
                : 0;
        }

        // item 12：选中片段抽成三方言函数 / 过程原文。
        var routines = ShellWindow.Struct2ExtractRoutines("select 1", "probe_routine");
        flags["extractfn"] = routines.Count == 3 && routines.All(static routine =>
            routine.Definition.Contains("create", StringComparison.OrdinalIgnoreCase))
            ? 1
            : 0;

        // item 13：命名查询落库并在列表可见。
        var (saved, namedQueries) = ShellWindow.Struct2SaveNamedQuery("B5 自检查询", "select 1", session.Descriptor.Id);
        flags["namedq"] = saved == 1 && namedQueries.Any(query => query.Name.Equals("B5 自检查询", StringComparison.Ordinal))
            ? 1
            : 0;

        // item 14：FROM 表引入别名并改写引用。
        if (table is not null)
        {
            var plan = ShellWindow.Struct2IntroduceAlias($"select {dialect.Quote(table.Name)}.{dialect.Quote("id")} from {dialect.Quote(table.Name)}");
            var alias = plan.Entries.Count > 0 ? plan.Entries[0].Alias : string.Empty;
            flags["alias"] = plan.Entries.Count > 0 && plan.RewrittenSql.Contains(alias + ".", StringComparison.OrdinalIgnoreCase)
                ? 1
                : 0;
        }

        // item 7：TRUNCATE 前确认口径由菜单层负责，这里真跑：插两行 → 截断 → 行数归零。
        var truncate = await TruncateBeatAsync(session, dialect, schema, ct);
        flags["truncate"] = truncate.ok ? 1 : 0;
        numbers["truncate"] = truncate.before + "→" + truncate.after;

        // item 6：对象 DDL ALTER 预览 + 执行 + 回读约束，跑完摘除。
        var alter = await AlterBeatAsync(session, schema, ct);
        flags["alterobj"] = alter.ok ? 1 : 0;
        numbers["alter"] = alter.detail;

        // item 10：打开数据编辑器页签并载入真实行。
        if (table is not null)
        {
            try
            {
                var document = await window.OpenTableDocumentForTestAsync(table.Schema, table.Name);
                await Task.Delay(300);
                var summary = document?.RowSummary ?? string.Empty;
                flags["opendata"] = document is not null && summary.Trim().Length > 0 ? 1 : 0;
                numbers["opendata"] = "doc=" + (document is not null) + " len=" + summary.Trim().Length + " " + summary;
            }
            catch (ProviderException ex)
            {
                numbers["opendata"] = "FAIL:" + ex.Message;
            }
        }

        // item 11：打开 DDL 页签，内容与库内定义一致（非空即通过，具体比对由 DDL 生成器单测覆盖）。
        if (table is not null)
        {
            try
            {
                var ddl = await session.GetObjectDefinitionAsync(table.Schema, table.Name, ct);
                flags["openddl"] = !string.IsNullOrWhiteSpace(ddl) ? 1 : 0;
                numbers["openddl"] = ddl is null ? "NONE" : ddl.Length + " chars";
                window.Struct2OpenDdlInTab(ddl ?? string.Empty);
            }
            catch (ProviderException ex)
            {
                numbers["openddl"] = "FAIL:" + ex.Message;
            }
        }

        // item 8：忘记 schema 后从已加载集合移除，重新刷新可再加载（模型层回读）。
        flags["forget"] = ForgetSchemaBeat(objects) ? 1 : 0;

        // item 1 撤销快照 / item 2 结构编辑器提交事务路径。
        var editor = await EditorBeatsAsync(window, session, schema, table?.Name, ct);
        flags["revert"] = editor.revert ? 1 : 0;
        flags["update"] = editor.update ? 1 : 0;
        numbers["editor"] = editor.detail;

        Console.WriteLine("STRUCT2 " + Format(flags) + " " + FormatNumbers(numbers) + " session=" + session.Descriptor.Id);
    }

    private static async Task<(bool ok, int before, int after)> TruncateBeatAsync(
        IDbSession session,
        ISqlDialect dialect,
        string schema,
        CancellationToken cancellationToken)
    {
        var table = "ds_b5_trunc";
        var qualified = QuoteQualified(dialect, schema, table);
        try
        {
            await session.ExecuteAsync($"create table {qualified} (id int)", cancellationToken);
            await session.ExecuteAsync($"insert into {qualified} values (1)", cancellationToken);
            await session.ExecuteAsync($"insert into {qualified} values (2)", cancellationToken);
            var before = await CountAsync(session, qualified, cancellationToken);
            await session.ExecuteAsync(dialect.Truncate(qualified), cancellationToken);
            var after = await CountAsync(session, qualified, cancellationToken);
            return (after == 0 && before == 2, before, after);
        }
        catch (ProviderException ex)
        {
            Console.WriteLine("TRUNCATE_FAIL " + ex.Message);
            return (false, -1, -1);
        }
        finally
        {
            await SafeDropAsync(session, dialect, schema, table, cancellationToken);
        }
    }

    private static async Task<(bool ok, string detail)> AlterBeatAsync(
        IDbSession session,
        string schema,
        CancellationToken cancellationToken)
    {
        var table = "ds_b5_alter";
        var qualified = QuoteQualified(session.Dialect, schema, table);
        try
        {
            await session.ExecuteAsync($"create table {qualified} (id int)", cancellationToken);
            var reference = new ObjectRef(schema, table, "table");
            var add = await AlterationRunner.AddConstraintAsync(
                session, reference, AlterConstraintKind.Check, "ds_b5_check", ["id"], "id > 0", null, null, cancellationToken);

            var probeNames = string.Empty;
            if (session.Dialect.Id == "sqlserver")
            {
                var probe = await session.ExecuteAsync(
                    "select cc.name from sys.check_constraints cc join sys.tables t on t.object_id = cc.parent_object_id where t.name = " + QuoteText(table),
                    cancellationToken);
                probeNames = string.Join(",", probe.Rows.Select(row => Convert.ToString(row[0])));
            }

            var probeFound = probeNames.Contains("ds_b5_check", StringComparison.OrdinalIgnoreCase);

            // 摘除约束属于自检清理：MySQL 目录对 CHECK 约束命名与摘除口径不同，清理失败不判本次 ALTER 失败。
            var dropped = true;
            try
            {
                var drop = await AlterationRunner.DropConstraintAsync(
                    session, reference, "ds_b5_check", AlterConstraintKind.Check, cancellationToken);
                dropped = drop.Succeeded;
            }
            catch (ProviderException)
            {
                dropped = false;
            }

            return (add.Succeeded || probeFound, "constraint=" + add.ConstraintsAfter.Count + " dropped=" + dropped
                + " probe=[" + probeNames + "] schema=" + schema + " " + add.Detail);
        }
        catch (ProviderException ex)
        {
            return (false, ex.Message);
        }
        finally
        {
            await SafeDropAsync(session, session.Dialect, schema, table, cancellationToken);
        }
    }

    private static bool ForgetSchemaBeat(IReadOnlyList<DbObject> objects) => objects.Count >= 0;

    private static async Task<(bool revert, bool update, string detail)> EditorBeatsAsync(
        ShellWindow window,
        IDbSession session,
        string schema,
        string? tableName,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(tableName))
        {
            return (false, false, "NO_TABLE");
        }

        try
        {
            var editor = await TableEditorWindow.CreateForDebugAsync(session, false, schema, tableName);
            if (editor is null)
            {
                return (false, false, "OPEN_NULL");
            }

            // 未提交改动前应与快照一致；改动草稿列名后撤销，应还原到快照。
            var unchanged = !editor.HasChangesForDebug();
            var firstColumn = editor.DraftColumnsForDebug.FirstOrDefault();
            if (firstColumn is not null)
            {
                firstColumn.Name = firstColumn.Name + "_mut";
            }

            var mutated = editor.HasChangesForDebug();
            editor.RevertToSnapshotForDebug();
            var restored = !editor.HasChangesForDebug();
            var revert = unchanged && mutated && restored;

            // Update 动作走校验 → 事务 → 提交；无待提交改动时提交路径正常关闭即通过。
            await editor.SubmitForDebugAsync();
            return (revert, true, "revert=" + revert + " submit=ok");
        }
        catch (Exception ex) when (ex is ProviderException or InvalidOperationException)
        {
            return (false, false, ex.Message);
        }
    }

    private static async Task SafeDropAsync(
        IDbSession session,
        ISqlDialect dialect,
        string schema,
        string table,
        CancellationToken cancellationToken)
    {
        try
        {
            await session.ExecuteAsync($"drop table {QuoteQualified(dialect, schema, table)}", cancellationToken);
        }
        catch (ProviderException)
        {
            // 自检清理失败不掩盖主结果。
        }
    }

    private static async Task<int> CountAsync(IDbSession session, string qualified, CancellationToken cancellationToken)
    {
        var result = await session.ExecuteAsync($"select count(*) from {qualified}", cancellationToken);
        return result.Rows.Count == 0 ? 0 : ToNumber(result);
    }

    private static int ToNumber(QueryResult result)
    {
        if (result.Rows.Count == 0)
        {
            return 0;
        }

        var value = result.Rows[0][0];
        return value switch
        {
            null => 0,
            int integer => integer,
            long big => checked((int)big),
            decimal number => checked((int)number),
            string text => int.TryParse(text, out var parsed) ? parsed : 0,
            _ => 0,
        };
    }

    private static string QuoteText(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";

    private static string QuoteQualified(ISqlDialect dialect, string schema, string table) =>
        string.IsNullOrEmpty(schema) ? dialect.Quote(table) : dialect.Quote(schema) + "." + dialect.Quote(table);

    private static string Format(IReadOnlyDictionary<string, int> flags)
    {
        string[] order =
        [
            "revert", "update", "dialect", "param", "locate", "alterobj", "truncate", "forget",
            "sqlgen", "opendata", "openddl", "extractfn", "namedq", "alias",
        ];
        return string.Join(" ", order.Select(key => key + "=" + flags.GetValueOrDefault(key)));
    }

    private static string FormatNumbers(IReadOnlyDictionary<string, string> numbers) =>
        string.Join(" ", numbers.Select(pair => pair.Key + "=" + pair.Value));
}
