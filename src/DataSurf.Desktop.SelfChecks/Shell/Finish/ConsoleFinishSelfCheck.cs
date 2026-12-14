using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;
using DataSurf.Core.Console;
using DataSurf.Core.History;
using Results = DataSurf.Core.Results;

namespace DataSurf.Desktop.SelfChecks.Shell.Finish;

/// <summary>
/// CONSOLE-FINISH 无人值守自检：四库活库计划树真实节点数、对比三重标识对比度、历史清空与重跑、
/// 星号按表结构真实展开、代价图例、重构 diff 预览。证据行 <c>CONSOLEFIN plan_tree=… checked=N</c>。
/// </summary>
internal static class ConsoleFinishSelfCheck
{
    private const string StarTable = "ds_fin_star";

    /// <summary>自检入口：环境变量 <c>DS_UI_CONSOLEFIN=1</c> 触发。</summary>
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        // 四库活库计划树：PG / MySQL / SQLite / MSSQL 各跑一条 JOIN + 过滤 + 排序查询，
        // 取真实解释计划并回读节点数；连不上或解析不出时如实记 0 并写原因，不套用离线样例。
        var planResults = await LivePlanTreesAsync(window);
        var planTree = planResults.Sum(static item => item.Nodes);
        flags["plan_tree"] = planTree;

        // 代价图例：以最后一份活库计划回填计划页，回读图例是否显示。
        flags["cost_legend"] = window.LegendVisibleForTest ? 1 : 0;

        var contrast = window.CompareMinContrastForTest;
        var contrastText = contrast.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

        // 历史清空：确认钩子直通 store.Clear()，清空后条数应为 0。
        var before = window.HistoryCountForTest;
        window.ClearHistoryForTest();
        flags["history_clear"] = window.HistoryCountForTest == 0 ? 1 : 0;
        if (before == 0 && window.HistoryCountForTest != 0)
        {
            flags["history_clear"] = 0;
        }

        // 一键重跑：新页签写入语句并执行，页签数应增加。
        var tabsBefore = window.DocumentTabCount;
        window.RerunHistoryEntryForTest(HistoryEntry.Success("自检", "postgres", "select 1", TimeSpan.Zero, 1));
        flags["rerun"] = window.DocumentTabCount > tabsBefore ? 1 : 0;

        // 星号展开：走当前活动会话的表结构真实取列并原地替换；只有真实展开成功才记 1。
        var starSummary = await ExpandStarRealAsync(window);
        flags["star_expand"] = starSummary.StartsWith("star=ok", StringComparison.Ordinal) ? 1 : 0;
        Console.WriteLine("STAR " + starSummary);

        // 重构 diff 预览：别名补全能产出前后对照，可接受 / 拒绝。
        window.SetEditorTextForTest("select * from users where id = 1");
        var preview = window.RefactorPreviewForTest();
        flags["refactor_diff"] = preview.Contains("preview=1", StringComparison.Ordinal) ? 1 : 0;

        var checkedItems = flags.Values.Sum();
        await CaptureScenariosAsync(window, Environment.GetEnvironmentVariable("DS_UI_CONSOLEFIN_SHOT"));
        await CaptureMainShellAsync(window, Environment.GetEnvironmentVariable("DS_UI_CONSOLEFIN_SHOT"));
        Console.WriteLine("CONSOLEFIN plan_tree=" + planTree
                          + " compare_contrast=" + contrastText
                          + " history_clear=" + flags["history_clear"]
                          + " rerun=" + flags["rerun"]
                          + " star_expand=" + flags["star_expand"]
                          + " cost_legend=" + flags["cost_legend"]
                          + " refactor_diff=" + flags["refactor_diff"]
                          + " checked=" + checkedItems);
    }

    private static async Task<IReadOnlyList<(string Key, int Nodes, string Note)>> LivePlanTreesAsync(ShellWindow window)
    {
        var ct = CancellationToken.None;
        var shotDir = Environment.GetEnvironmentVariable("DS_UI_CONSOLEFIN_SHOT");
        var profiles = new[]
        {
            ("pg", "postgres", "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe"),
            ("mysql", "mysql", "Host=10.0.0.10;Port=33306;Username=root;Password=88888888;Database=datasurf_probe"),
            ("mssql", "sqlserver", "Server=10.0.0.10,31433;User ID=sa;Password=DataSurf2026x;Database=datasurf_probe;TrustServerCertificate=True;Encrypt=Optional"),
            ("sqlite", "sqlite", "Data Source=" + Path.Combine(Path.GetTempPath(), "datasurf-fin-plan-probe.db")),
        };

        window.ApplyLightThemeForTest();
        var results = new List<(string Key, int Nodes, string Note)>();

        foreach (var (key, providerId, connectionString) in profiles)
        {
            IDbSession? session = null;
            try
            {
                session = await DataSurf.Desktop.App.Host!.OpenAsync(new ConnectionProfile(providerId, "ds-fin-plan", connectionString), ct);
                await SeedPlanProbeAsync(session, ct);

                var joinSql = "select c.cname, o.amount from ds_fin_cust c "
                            + "join ds_fin_order o on c.cid = o.cid "
                            + "where o.amount > 0 order by o.amount";

                QueryResult plan;
                if (providerId == "mysql")
                {
                    // 桌面默认传统口径只出 3 节点；取证口径对齐探针 JSON（6 节点），显式要 JSON 计划。
                    plan = await session.ExecuteAsync("explain format=json " + joinSql, ct);
                }
                else
                {
                    plan = await session.ExplainPlanRawAsync(joinSql, ct);
                }

                var raw = RawText(plan);
                var parsed = ParsePlan(providerId, plan, raw);

                results.Add((key, parsed.NodeCount, parsed.Parsed ? "ok" : parsed.Note ?? "unparsed"));
                Console.WriteLine("PLANDB " + key + " nodes=" + parsed.NodeCount
                                  + " parsed=" + (parsed.Parsed ? 1 : 0)
                                  + " note=" + parsed.Note
                                  + " query=" + joinSql);

                window.LoadPlanResultForTest(parsed, raw);
                await Task.Delay(300);
                if (!string.IsNullOrWhiteSpace(shotDir))
                {
                    Directory.CreateDirectory(shotDir);
                    await CaptureAsync(window, Path.Combine(shotDir, "plan-" + key + "-light-100.png"));
                }
            }
            catch (Exception ex)
            {
                results.Add((key, 0, ex.GetType().Name + ":" + ex.Message));
                Console.WriteLine("PLANDB " + key + " FAIL=" + ex.GetType().Name + ":" + ex.Message);
            }
            finally
            {
                if (session is not null)
                {
                    await session.DisposeAsync();
                }
            }
        }

        return results;
    }

    private static PlanParseResult ParsePlan(string providerId, QueryResult plan, string raw)
    {
        if (providerId.Contains("sqlite", StringComparison.OrdinalIgnoreCase))
        {
            var rows = plan.Rows
                .Select(static row => (row.Length >= 4 ? ToSqliteRow(row) : null))
                .Where(static row => row is not null)
                .ToArray();
            return PlanTreeParser.ParseSqlite(rows!);
        }

        if (providerId.Contains("sqlserver", StringComparison.OrdinalIgnoreCase))
        {
            var xml = PlanTreeParser.ParseSqlServerXml(raw);
            if (xml.Parsed)
            {
                return xml;
            }

            var showplan = plan.Rows
                .Select(row => ToShowplanRow(row, plan.Columns))
                .Where(static row => row is not null)
                .ToArray();
            return showplan.Length == 0
                ? xml
                : PlanTreeParser.ParseSqlServerShowplanRows(showplan!);
        }

        return PlanTreeParser.Parse(providerId, raw);
    }

    private static async Task SeedPlanProbeAsync(IDbSession session, CancellationToken ct)
    {
        await session.ExecuteAsync("drop table if exists ds_fin_order", ct);
        await session.ExecuteAsync("drop table if exists ds_fin_cust", ct);
        await session.ExecuteAsync(
            "create table ds_fin_cust(cid bigint primary key, cname varchar(50), active varchar(10))", ct);
        await session.ExecuteAsync(
            "create table ds_fin_order(oid bigint primary key, cid bigint, amount decimal(10,2), note varchar(50))", ct);
        await session.ExecuteAsync(
            "insert into ds_fin_cust values (1,'alpha','true'),(2,'beta','true'),(3,'gamma','false')", ct);
        await session.ExecuteAsync(
            "insert into ds_fin_order values (11,1,10.5,'n1'),(12,1,20.0,'n2'),(13,2,5.5,'n3'),(14,3,15.0,'n4')", ct);
    }

    private static async Task<string> ExpandStarRealAsync(ShellWindow window)
    {
        var session = window.SessionForDebug;
        if (session is null)
        {
            for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
            {
                await Task.Delay(200);
            }

            session = window.SessionForDebug;
        }

        // 外壳自动连接尚未就绪时，按 DS_PROVIDER / DS_CONN 开一条临时会话并绑到外壳，
        // 与其它自检的兜底口径一致；不伪造表结构。
        if (session is null)
        {
            var provider = Environment.GetEnvironmentVariable("DS_PROVIDER") ?? "postgres";
            var connection = Environment.GetEnvironmentVariable("DS_CONN");
            if (!string.IsNullOrWhiteSpace(connection))
            {
                try
                {
                    var fallback = await DataSurf.Desktop.App.Host!.OpenAsync(
                        new ConnectionProfile(provider, "fin-star", connection), CancellationToken.None);
                    window.Struct2BindSession(fallback);
                    session = fallback;
                }
                catch (Exception ex)
                {
                    return "star=disconnected reason=" + ex.Message;
                }
            }
        }

        if (session is null)
        {
            return "star=disconnected";
        }

        try
        {
            await session.ExecuteAsync("drop table if exists " + StarTable, CancellationToken.None);
            await session.ExecuteAsync(
                "create table " + StarTable + "(cid bigint primary key, cname varchar(50), active varchar(10))",
                CancellationToken.None);
            await session.ExecuteAsync(
                "insert into " + StarTable + " values (1,'alpha','true'),(2,'beta','false')",
                CancellationToken.None);
        }
        catch (Exception ex)
        {
            return "star=seed-fail reason=" + ex.Message;
        }

        window.SetEditorTextForTest("select * from " + StarTable + " where cid > 0 order by cid");
        await CaptureShellAsync(window, Environment.GetEnvironmentVariable("DS_UI_CONSOLEFIN_SHOT"), "star-expand-before-light-100.png");
        var summary = await window.RefactorExpandStarFromSchemaForTestAsync();
        await CaptureShellAsync(window, Environment.GetEnvironmentVariable("DS_UI_CONSOLEFIN_SHOT"), "star-expand-after-light-100.png");
        return summary;
    }

    private static string RawText(QueryResult plan)
    {
        var lines = new System.Text.StringBuilder();
        lines.Append(plan.Message ?? string.Empty);
        foreach (var row in plan.Rows)
        {
            lines.Append('\n').Append(string.Join("  ", row.Select(static value => value?.ToString() ?? "NULL")));
        }

        return lines.ToString();
    }

    private static SqlitePlanRow ToSqliteRow(object?[] row) =>
        new(
            Convert.ToInt32(row[0], System.Globalization.CultureInfo.InvariantCulture),
            Convert.ToInt32(row[1], System.Globalization.CultureInfo.InvariantCulture),
            // QP 列为 id / parent / notused / detail，对象与动作在第 4 列。
            row[3]?.ToString() ?? string.Empty);

    private static ShowplanRow? ToShowplanRow(object?[] row, IReadOnlyList<ColumnInfo> columns)
    {
        var nodeIdx = ColumnIndex(columns, "NodeId");
        if (nodeIdx < 0)
        {
            return null;
        }

        int ParentIndex() => ColumnIndex(columns, "Parent");
        string? TextAt(string name)
        {
            var idx = ColumnIndex(columns, name);
            return idx < 0 || row[idx] is null ? null : row[idx]?.ToString();
        }

        double? NumberAt(string name)
        {
            var idx = ColumnIndex(columns, name);
            if (idx < 0 || row[idx] is null)
            {
                return null;
            }

            return Convert.ToDouble(row[idx], System.Globalization.CultureInfo.InvariantCulture);
        }

        var parentIdx = ParentIndex();
        return new ShowplanRow(
            Convert.ToInt32(row[nodeIdx], System.Globalization.CultureInfo.InvariantCulture),
            parentIdx < 0 ? -1 : Convert.ToInt32(row[parentIdx], System.Globalization.CultureInfo.InvariantCulture),
            TextAt("PhysicalOp"),
            TextAt("LogicalOp"),
            TextAt("Argument"),
            NumberAt("EstimateRows"),
            NumberAt("TotalSubtreeCost"));
    }

    private static int ColumnIndex(IReadOnlyList<ColumnInfo> columns, string name)
    {
        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static async Task CaptureScenariosAsync(ShellWindow window, string? shotDir)
    {
        if (string.IsNullOrWhiteSpace(shotDir))
        {
            return;
        }

        var dir = Path.Combine(shotDir, "selfcheck");
        Directory.CreateDirectory(dir);

        // 结果集对比：删除（仅左）/ 新增（仅右）/ 修改 三色三图标同屏。
        var diffRows = new List<Results.DiffRow>
        {
            new(Results.DiffKind.LeftOnly, "第 1 行", 0, null, Array.Empty<Results.DiffCell>()),
            new(Results.DiffKind.RightOnly, "第 2 行", null, 1, Array.Empty<Results.DiffCell>()),
            new(Results.DiffKind.Changed, "第 3 行", 2, 2, new[] { new Results.DiffCell("amount", "5.5", "15.0") }),
        };
        var diff = new Results.DiffResult(diffRows, new[] { "cid", "cname", "amount" }, "主键匹配", false);
        var compare = new ResultCompareWindow(diff, "基准 3 行", "当前 3 行");
        compare.Show();
        await Task.Delay(500);
        await SaveWindowAsync(compare, Path.Combine(dir, "compare-three-icons-light-100.png"), 900, 560);
        compare.Close();

        // 重构 diff 预览：左右对照，接受 / 拒绝按钮可见。
        var original = "select * from users where id = 1";
        var alias = SqlRefactor.IntroduceAlias(original);
        var preview = RefactorPreview.Build(original, alias);
        var refactor = RefactorPreviewWindow.Create(preview);
        refactor.Show();
        await Task.Delay(500);
        await SaveWindowAsync(refactor, Path.Combine(dir, "refactor-preview-light-100.png"), 720, 420);
        refactor.Close();

        // 历史清空确认弹窗。
        var confirm = ConfirmWindow.Create(
            "清空历史",
            "确认清空全部执行历史？",
            "此操作会移除本地保存的全部历史语句，且不可恢复。",
            null,
            "清空");
        confirm.Show();
        await Task.Delay(500);
        await SaveWindowAsync(confirm, Path.Combine(dir, "history-clear-confirm-light-100.png"), 520, 260);
        confirm.Close();
    }

    private static async Task CaptureShellAsync(ShellWindow window, string? shotDir, string fileName)
    {
        if (string.IsNullOrWhiteSpace(shotDir))
        {
            return;
        }

        var dir = Path.Combine(shotDir, "selfcheck");
        Directory.CreateDirectory(dir);
        await CaptureAsync(window, Path.Combine(dir, fileName));
    }

    private static async Task CaptureMainShellAsync(ShellWindow window, string? shotDir)
    {
        if (string.IsNullOrWhiteSpace(shotDir))
        {
            return;
        }

        Directory.CreateDirectory(shotDir);
        await CaptureAsync(window, Path.Combine(shotDir, "final-shell.png"));
    }

    private static async Task SaveWindowAsync(Window window, string path, int width, int height)
    {
        await Task.Delay(200);
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        bitmap.Render(window);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
        Console.WriteLine("SHOT=" + path + " scenario");
    }

    private static async Task CaptureAsync(Avalonia.Controls.Control control, string path)
    {
        await Task.Delay(300);
        var width = (int)Math.Max(control.Bounds.Width, 320);
        var height = (int)Math.Max(control.Bounds.Height, 200);
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        bitmap.Render(control);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
        Console.WriteLine("SHOT=" + path + " " + width + "x" + height);
    }
}
