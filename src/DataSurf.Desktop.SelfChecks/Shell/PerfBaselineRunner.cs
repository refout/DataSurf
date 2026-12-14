using System.Diagnostics;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.SelfChecks.Shell;

/// <summary>
/// PERF-BASELINE 桌面侧性能基线探针：在同一条 PG 探针连接上分阶段测量
/// 连接（桌面路径）、对象树加载、结果集渲染（120 行 jsonb / 1000 行 series）、
/// 大表滚动帧耗时。只做测量与断言，不改业务行为。
/// 口径与不可比因素见 docs/perf-baseline.md。
/// </summary>
internal static class PerfBaselineRunner
{
    private const string ProbeHost = "10.0.0.10";
    private const string ProbePort = "54321";
    private const string ProbeDatabase = "datasurf_probe";
    private const string ProbeUser = "postgres";
    private const string ProbePassword = "88888888";

    private const string EventTable = "ds_perf_event";
    private const string SeriesTable = "ds_perf_series";
    private const int EventRows = 120;
    private const int SeriesRows = 1000;

    private static readonly string DefaultPg =
        "Host=" + ProbeHost + ";Port=" + ProbePort + ";Username=" + ProbeUser
        + ";Password=" + ProbePassword + ";Database=" + ProbeDatabase;

    /// <summary>跑一轮基线测量，返回失败计数；非 0 时调度侧判自检失败。</summary>
    public static async Task<int> RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var outDir = Environment.GetEnvironmentVariable("DS_PERF_OUT");
        if (string.IsNullOrWhiteSpace(outDir))
        {
            outDir = Path.Combine("artifacts", "perf-baseline", DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture));
        }

        Directory.CreateDirectory(outDir);
        var provider = Environment.GetEnvironmentVariable("DS_UI_PERF_PROVIDER") ?? "postgres";
        var dsn = Environment.GetEnvironmentVariable("DS_UI_PERF_DSN") ?? DefaultPg;

        var rows = new List<string> { "stage,variant,metric,ms,rows,capture" };

        // 阶段 1：桌面路径连接（OpenAsync 经桌面连接链路 → 会话就绪）。
        var connectWatch = Stopwatch.StartNew();
        await window.DebugConnectForTestAsync(provider, dsn);
        for (var wait = 0; wait < 60 && window.UiMemorySession is null; wait++)
        {
            await Task.Delay(200);
        }

        var session = window.UiMemorySession;
        if (session is null)
        {
            Console.WriteLine("PERFB session=0 connect-failed");
            rows.Add("connect,postgres,connect_ms,0,0,none");
            WriteResult(outDir, rows);
            return 1;
        }

        connectWatch.Stop();
        var connectMs = connectWatch.Elapsed.TotalMilliseconds;
        Console.WriteLine("PERFB stage=connect provider=" + provider + " connect_ms=" + connectMs.ToString("F1", CultureInfo.InvariantCulture));
        rows.Add("connect," + provider + ",connect_ms," + connectMs.ToString("F1", CultureInfo.InvariantCulture) + ",0,none");

        // M1：连接后首次加载（默认折叠，不展开）。连接段 connect_ms 已单独登记，不混入本段。
        var m1Watch = Stopwatch.StartNew();
        await window.ForceLoadModelForTestAsync();
        var m1Roots = 0;
        for (var wait = 0; wait < 60; wait++)
        {
            var roots = window.TreeForTest.RootCountForTest;
            if (roots > 0 && roots == m1Roots)
            {
                break;
            }

            m1Roots = roots;
            await Task.Delay(200);
        }

        m1Watch.Stop();
        var m1Ms = m1Watch.Elapsed.TotalMilliseconds;
        var m1Visible = window.TreeForTest.VisibleRowCountForTest;
        Console.WriteLine("PERFB stage=m1 first_load_ms=" + m1Ms.ToString("F1", CultureInfo.InvariantCulture)
            + " roots=" + m1Roots + " visible=" + m1Visible);
        rows.Add("m1," + provider + ",first_load_ms," + m1Ms.ToString("F1", CultureInfo.InvariantCulture)
            + "," + m1Visible + ",none");

        // M2：一键全展开到 5000 节点；对象计数连续两次轮询稳定即视为展开完成。
        var m2Watch = Stopwatch.StartNew();
        window.ExpandTreeForTest();
        var treeCount = 0;
        for (var wait = 0; wait < 60; wait++)
        {
            var current = window.TreeLoadedObjectsForTest().ToList();
            if (current.Count > 0 && current.Count == treeCount)
            {
                break;
            }

            treeCount = current.Count;
            await Task.Delay(200);
        }

        m2Watch.Stop();
        var m2Ms = m2Watch.Elapsed.TotalMilliseconds;
        var m2Visible = window.TreeForTest.VisibleRowCountForTest;
        var m2Realized = window.TreeForTest.RealizedRowContainersForTest;
        Console.WriteLine("PERFB stage=m2 expand_ms=" + m2Ms.ToString("F1", CultureInfo.InvariantCulture)
            + " objects=" + treeCount + " visible=" + m2Visible + " realized=" + m2Realized);
        rows.Add("m2," + provider + ",expand_ms," + m2Ms.ToString("F1", CultureInfo.InvariantCulture)
            + "," + treeCount + ",none");
        rows.Add("m2," + provider + ",visible_rows," + m2Visible + "," + treeCount + ",none");
        rows.Add("m2," + provider + ",realized_containers," + m2Realized + "," + treeCount + ",none");

        // M3：树区域中段带连续滚动（481 帧，先下行再回退），p50/p95 与网格连续滚动口径分开登记。
        var m3 = await MeasureTreeContinuousAsync(window);
        var m3Ordered = m3.Frames.OrderBy(static value => value).ToArray();
        var m3P50 = Percentile(m3Ordered, 50);
        var m3P95 = Percentile(m3Ordered, 95);
        var m3FpsP50 = m3P50 > 0 ? 1000.0 / m3P50 : 0;
        var m3FpsP95 = m3P95 > 0 ? 1000.0 / m3P95 : 0;
        Console.WriteLine("PERFB_CONT stage=tree rows=" + m3.Visible
            + " frames=" + m3.Frames.Count
            + " fps_p50=" + m3FpsP50.ToString("0.0", CultureInfo.InvariantCulture)
            + " fps_p95=" + m3FpsP95.ToString("0.0", CultureInfo.InvariantCulture)
            + " p50_ms=" + m3P50.ToString("0.00", CultureInfo.InvariantCulture)
            + " p95_ms=" + m3P95.ToString("0.00", CultureInfo.InvariantCulture)
            + " containers=" + m3.Containers);
        rows.Add("m3," + provider + ",frame_p50_ms," + m3P50.ToString("0.00", CultureInfo.InvariantCulture)
            + "," + m3.Visible + ",continuous");
        rows.Add("m3," + provider + ",frame_p95_ms," + m3P95.ToString("0.00", CultureInfo.InvariantCulture)
            + "," + m3.Visible + ",continuous");
        rows.Add("m3," + provider + ",realized_containers," + m3.Containers + "," + m3.Visible + ",continuous");

        if (Environment.GetEnvironmentVariable("DS_UI_PERF_TREE_ONLY") == "1")
        {
            await Task.Delay(120);
            WriteTreeContinuousCsv(outDir, m3.Frames);
            CaptureWindow(window, Path.Combine(outDir, "perf-tree-expanded.png"));
            WriteResult(outDir, rows);
            window.CloseAllDocumentsForTest();
            return 0;
        }

        await SeedAsync(session);

        // 阶段 3 / 4：结果集渲染。SQL 耗时取 Provider 层 ExecuteAsync；UI 耗时取 SetSql+执行→网格就绪。
        // render_ms = ui_ms − sql_ms 为近似口径：UI 路径会二次拉取，故 render 内仍含一次 fetch。
        var eventGrid = await RunGridAsync(window, session, EventTable, EventRows, "event", rows);
        var seriesGrid = await RunGridAsync(window, session, SeriesTable, SeriesRows, "series", rows);

        // 阶段 5：1000 行网格滚到底再回顶，计每跳帧耗时；截图走 RenderTargetBitmap 离屏渲染。
        if (seriesGrid is not null)
        {
            var frameMs = await ScrollToBottomAndBackAsync(seriesGrid);
            var ordered = frameMs.OrderBy(static value => value).ToArray();
            var frameMedian = Percentile(ordered, 50);
            var frameP95 = Percentile(ordered, 95);
            var frameAvg = frameMs.Count > 0 ? frameMs.Average() : 0;
            Console.WriteLine("PERFB stage=scroll rows=" + SeriesRows
                + " frame_avg_ms=" + frameAvg.ToString("F1", CultureInfo.InvariantCulture)
                + " frame_p50_ms=" + frameMedian.ToString("F1", CultureInfo.InvariantCulture)
                + " frame_p95_ms=" + frameP95.ToString("F1", CultureInfo.InvariantCulture)
                + " hops=" + frameMs.Count + " capture=offscreen-rtb");
            rows.Add("scroll,series,frame_avg_ms," + frameAvg.ToString("F1", CultureInfo.InvariantCulture) + "," + SeriesRows + ",offscreen-rtb");
            rows.Add("scroll,series,frame_p50_ms," + frameMedian.ToString("F1", CultureInfo.InvariantCulture) + "," + SeriesRows + ",offscreen-rtb");
            rows.Add("scroll,series,frame_p95_ms," + frameP95.ToString("F1", CultureInfo.InvariantCulture) + "," + SeriesRows + ",offscreen-rtb");

            await Task.Delay(120);
            CaptureWindow(window, Path.Combine(outDir, "perf-baseline-scroll.png"));
        }

        window.CloseAllDocumentsForTest();
        WriteResult(outDir, rows);
        return 0;
    }

    private static async Task<ResultGridView?> RunGridAsync(
        ShellWindow window,
        IDbSession session,
        string table,
        int expectedRows,
        string variant,
        List<string> rows)
    {
        // 预热一次，避免冷解析/首包计入 SQL 耗时。
        await session.ExecuteAsync("select id from " + table + " limit 1", CancellationToken.None);

        var sqlWatch = Stopwatch.StartNew();
        var result = await session.ExecuteAsync("select id, payload from " + table + " order by id", CancellationToken.None);
        sqlWatch.Stop();
        var sqlMs = sqlWatch.Elapsed.TotalMilliseconds;
        var providerRows = result.Rows.Count;

        var uiWatch = Stopwatch.StartNew();
        window.SetSql("select id, payload from " + table + " order by id");
        await window.RunVisibleAsync();

        ResultGridView? grid = null;
        for (var wait = 0; wait < 80; wait++)
        {
            grid = window.UiMemoryCurrentGrid;
            if (grid is { TotalRowCount: > 0 })
            {
                break;
            }

            await Task.Delay(100);
        }

        uiWatch.Stop();
        var uiMs = uiWatch.Elapsed.TotalMilliseconds;
        var renderMs = Math.Max(0, uiMs - sqlMs);

        Console.WriteLine("PERFB stage=grid variant=" + variant
            + " rows=" + providerRows + " expect=" + expectedRows
            + " sql_ms=" + sqlMs.ToString("F1", CultureInfo.InvariantCulture)
            + " ui_ms=" + uiMs.ToString("F1", CultureInfo.InvariantCulture)
            + " render_ms=" + renderMs.ToString("F1", CultureInfo.InvariantCulture));
        rows.Add("grid," + variant + ",sql_ms," + sqlMs.ToString("F1", CultureInfo.InvariantCulture) + "," + providerRows + ",none");
        rows.Add("grid," + variant + ",ui_ms," + uiMs.ToString("F1", CultureInfo.InvariantCulture) + "," + providerRows + ",none");
        rows.Add("grid," + variant + ",render_ms," + renderMs.ToString("F1", CultureInfo.InvariantCulture) + "," + providerRows + ",none");

        return grid;
    }

    private static async Task<List<double>> ScrollToBottomAndBackAsync(ResultGridView grid)
    {
        var frameMs = new List<double>();
        var last = grid.TotalRowCount;
        if (last <= 1)
        {
            return frameMs;
        }

        var targets = Enumerable.Range(1, 10).Select(i => Math.Min(last, last * i / 10))
            .Concat(Enumerable.Range(1, 10).Select(i => Math.Max(1, last - last * i / 10)))
            .ToArray();

        foreach (var target in targets)
        {
            var frameWatch = Stopwatch.StartNew();
            grid.GoToRow(target);
            frameWatch.Stop();
            frameMs.Add(frameWatch.Elapsed.TotalMilliseconds);
            // 让出一帧渲染排空，测量口径只计定位+滚动，不计等待。
            await Task.Delay(16);
        }

        return frameMs;
    }

    /// <summary>
    /// 结构树连续滚动实测：可见行集合中段带（481 行）内逐行相邻推进，先下行再回退，
    /// 每步一行；帧耗时记到行定位加一轮 Loaded 优先级布局排空为止。与网格远跳/连续滚动口径分开。
    /// </summary>
    private static async Task<(List<double> Frames, int Containers, int Visible)> MeasureTreeContinuousAsync(ShellWindow window)
    {
        var tree = window.TreeForTest;
        var viewer = tree.TreeScrollViewerForTest();
        var total = tree.VisibleRowCountForTest;
        if (viewer is null || total <= 1)
        {
            return (new List<double>(), tree.RealizedRowContainersForTest, total);
        }

        var frames = new List<double>();
        const int halfBand = 240;
        var start = Math.Max(0, total / 2 - halfBand);
        var end = Math.Min(total - 1, total / 2 + halfBand);

        await SweepAsync(forward: true);
        await SweepAsync(forward: false);
        return (frames, tree.RealizedRowContainersForTest, total);

        async Task SweepAsync(bool forward)
        {
            for (var row = forward ? start : end; forward ? row <= end : row >= start; row += forward ? 1 : -1)
            {
                var watch = Stopwatch.StartNew();
                tree.ScrollToIndexForTest(row);
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Loaded);
                watch.Stop();
                frames.Add(watch.Elapsed.TotalMilliseconds);
            }
        }
    }

    private static async Task SeedAsync(IDbSession session)
    {
        await session.ExecuteAsync("drop table if exists " + EventTable, CancellationToken.None);
        await session.ExecuteAsync(
            "create table " + EventTable + "(id int primary key, payload jsonb)",
            CancellationToken.None);
        await session.ExecuteAsync(
            "insert into " + EventTable + " select g, jsonb_build_object('label', 'event-' || g, 'score', g) "
            + "from generate_series(1," + EventRows + ") g",
            CancellationToken.None);

        await session.ExecuteAsync("drop table if exists " + SeriesTable, CancellationToken.None);
        await session.ExecuteAsync(
            "create table " + SeriesTable + "(id int primary key, payload jsonb)",
            CancellationToken.None);
        await session.ExecuteAsync(
            "insert into " + SeriesTable + " select g, jsonb_build_object('label', 'row-' || g, 'score', g) "
            + "from generate_series(1," + SeriesRows + ") g",
            CancellationToken.None);
    }

    private static double Percentile(IReadOnlyList<double> sorted, int percentile)
    {
        if (sorted.Count == 0)
        {
            return 0;
        }

        var index = (int)Math.Ceiling(percentile / 100.0 * sorted.Count) - 1;
        index = Math.Clamp(index, 0, sorted.Count - 1);
        return sorted[index];
    }

    private static void WriteResult(string outDir, List<string> rows)
    {
        File.WriteAllLines(Path.Combine(outDir, "perf-baseline-samples.csv"), rows, Encoding.UTF8);
    }

    private static void WriteTreeContinuousCsv(string outDir, IReadOnlyList<double> frames)
    {
        var csv = new List<string> { "frame,ms" };
        for (var i = 0; i < frames.Count; i++)
        {
            csv.Add((i + 1) + "," + frames[i].ToString("0.000", CultureInfo.InvariantCulture));
        }

        File.WriteAllLines(Path.Combine(outDir, "tree-perf-continuous.csv"), csv, Encoding.UTF8);
    }

    private static void CaptureWindow(Window target, string path)
    {
        var width = (int)Math.Max(target.Bounds.Width, 320);
        var height = (int)Math.Max(target.Bounds.Height, 240);
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        bitmap.Render(target);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
    }
}
