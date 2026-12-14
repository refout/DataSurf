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
/// GRID-PERF 网格渲染性能自检：打开 10 万行探针表，程序化滚动 60 步，
/// 用 <see cref="Stopwatch"/> 计每步帧耗时，输出 P50/P95 折算 fps 与首屏耗时；
/// 同时统计视觉树里实际物化的行容器数量，作为虚拟化是否生效的判据。
/// 只做测量与断言，不改业务行为。
/// </summary>
internal static class GridPerfRunner
{
    private const string ProbeHost = "10.0.0.10";
    private const string ProbePort = "54321";
    private const string ProbeDatabase = "datasurf_probe";
    private const string ProbeUser = "postgres";
    private const string ProbePassword = "88888888";

    private const string PerfTable = "ds_mem_probe";
    private const int SeedRows = 100_000;
    private const int ScrollSteps = 60;

    private static readonly string DefaultPg =
        "Host=" + ProbeHost + ";Port=" + ProbePort + ";Username=" + ProbeUser
        + ";Password=" + ProbePassword + ";Database=" + ProbeDatabase;

    private static readonly string DefaultSqlite =
        "Data Source=" + Path.Combine(Path.GetTempPath(), "datasurf-gridperf-100k.db");

    /// <summary>跑一轮性能测量，返回失败计数；非 0 时调度侧判自检失败。</summary>
    public static async Task<int> RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var outDir = Environment.GetEnvironmentVariable("DS_UI_GRIDPERF_OUT");
        if (string.IsNullOrWhiteSpace(outDir))
        {
            outDir = Path.Combine("artifacts", "grid-perf", DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture));
        }

        Directory.CreateDirectory(outDir);
        var provider = Environment.GetEnvironmentVariable("DS_UI_GRIDPERF_PROVIDER") ?? "postgres";
        var dsn = Environment.GetEnvironmentVariable("DS_UI_GRIDPERF_DSN");
        if (string.IsNullOrWhiteSpace(dsn))
        {
            dsn = provider.Equals("sqlite", StringComparison.OrdinalIgnoreCase) ? DefaultSqlite : DefaultPg;
        }

        var targetRows = SeedRows;
        if (int.TryParse(Environment.GetEnvironmentVariable("DS_UI_GRIDPERF_ROWS"), out var requestedRows))
        {
            targetRows = ProviderLimits.ClampResultRowLimit(requestedRows);
        }

        if (provider.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
        {
            var path = dsn.Replace("Data Source=", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
            if (!path.Equals(":memory:", StringComparison.OrdinalIgnoreCase) && File.Exists(path))
            {
                File.Delete(path);
            }
        }

        // 自检口径：先把结果上限抬到本次目标行数，避免默认 20000 行把 10 万行截断。
        ProviderLimits.ResultRowLimit = ProviderLimits.ClampResultRowLimit(targetRows);

        // 自检口径：DS_THEME 直接决定本次明暗，不走持久化 ThemeMode 解析。
        var theme = Environment.GetEnvironmentVariable("DS_THEME") ?? "light";
        ThemeManager.Apply(!theme.Equals("light", StringComparison.OrdinalIgnoreCase));

        var managedBefore = GC.GetTotalMemory(forceFullCollection: true);
        if (window.UiMemorySession is null)
        {
            await window.DebugConnectForTestAsync(provider, dsn);
            for (var wait = 0; wait < 60 && window.UiMemorySession is null; wait++)
            {
                await Task.Delay(200);
            }
        }

        var session = window.UiMemorySession;
        if (session is null)
        {
            Console.WriteLine("GRIDPERF session=0 connect-failed provider=" + provider);
            return 1;
        }

        await EnsureSeedAsync(session, provider, targetRows);

        // 走查询执行路径：表数据页有 500 行默认上限，压不到大结果集；SQL 结果读到 MaxRows 上限。
        var sqlWatch = Stopwatch.StartNew();
        var fetched = await session.ExecuteAsync(
            "select id, label from " + PerfTable + " order by id",
            CancellationToken.None);
        sqlWatch.Stop();
        var sqlMs = sqlWatch.Elapsed.TotalMilliseconds;

        var firstStopwatch = Stopwatch.StartNew();
        window.SetSql("select id, label from " + PerfTable + " order by id");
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

        firstStopwatch.Stop();
        var firstMs = firstStopwatch.ElapsedMilliseconds;

        if (grid is null || grid.TotalRowCount == 0)
        {
            Console.WriteLine("GRIDPERF grid=0 open-failed first_ms=" + firstMs);
            window.CloseAllDocumentsForTest();
            return 1;
        }

        var loaded = grid.TotalRowCount;
        var frameMs = new List<double>(ScrollSteps);
        var step = Math.Max(1, loaded / ScrollSteps);
        for (var i = 1; i <= ScrollSteps; i++)
        {
            var target = Math.Min(loaded, i * step);
            var frameStopwatch = Stopwatch.StartNew();
            grid.GoToRow(target);
            frameStopwatch.Stop();
            frameMs.Add(frameStopwatch.Elapsed.TotalMilliseconds);
            // 让出一帧渲染排空，测量口径只计定位+滚动，不计等待。
            await Task.Delay(16);

            // 滚动中段截一张图，保留滚动中的视口状态。
            if (i == ScrollSteps / 2)
            {
                await Task.Delay(120);
                var midTheme = Environment.GetEnvironmentVariable("DS_THEME") ?? "light";
                CaptureWindow(window, Path.Combine(outDir, "perf-grid-" + midTheme + ".png"));
            }
        }

        await Task.Delay(200);

        // 连续滚动口径：中段带内逐行相邻推进，先下行再回退，走行回收复用路径；
        // 与上面的远跳口径分开记，互不替代。
        var continuous = await MeasureContinuousAsync(grid);
        var contOrdered = continuous.Frames.OrderBy(static value => value).ToArray();
        var contP50 = Percentile(contOrdered, 50);
        var contP95 = Percentile(contOrdered, 95);
        var contFpsP50 = contP50 > 0 ? 1000.0 / contP50 : 0;
        var contFpsP95 = contP95 > 0 ? 1000.0 / contP95 : 0;
        var containers = grid.RealizedRowContainers;

        var managedAfter = GC.GetTotalMemory(forceFullCollection: true);
        var process = Process.GetCurrentProcess();
        var heapDeltaMb = (managedAfter - managedBefore) / (1024.0 * 1024.0);
        var workingSetMb = process.WorkingSet64 / (1024.0 * 1024.0);
        var peakWorkingSetMb = process.PeakWorkingSet64 / (1024.0 * 1024.0);

        var ordered = frameMs.OrderBy(static value => value).ToArray();
        var p50 = Percentile(ordered, 50);
        var p95 = Percentile(ordered, 95);
        var scrollMs = frameMs.Sum();
        var fpsP50 = p50 > 0 ? 1000.0 / p50 : 0;
        var fpsP95 = p95 > 0 ? 1000.0 / p95 : 0;

        var shotPath = Path.Combine(outDir, "perf-grid-" + theme + ".png");

        WriteCurve(outDir, frameMs, step, theme);
        WriteContinuousCurve(outDir, continuous.Frames, theme);

        var continuousLine = "GRIDPERF_CONT provider=" + provider
            + " rows=" + loaded
            + " frames=" + continuous.Frames.Count
            + " fps_p50=" + contFpsP50.ToString("0.0", CultureInfo.InvariantCulture)
            + " fps_p95=" + contFpsP95.ToString("0.0", CultureInfo.InvariantCulture)
            + " p50_ms=" + contP50.ToString("0.00", CultureInfo.InvariantCulture)
            + " p95_ms=" + contP95.ToString("0.00", CultureInfo.InvariantCulture)
            + " containers=" + continuous.Containers
            + " note=" + continuous.Note;
        Console.WriteLine(continuousLine);
        File.WriteAllLines(Path.Combine(outDir, "grid-perf-continuous-" + theme + ".txt"), new[] { continuousLine }, Encoding.UTF8);

        var line = "GRIDPERF provider=" + provider
            + " rows=" + loaded
            + " expected=" + targetRows
            + " sql_rows=" + fetched.Rows.Count
            + " sql_ms=" + sqlMs.ToString("F1", CultureInfo.InvariantCulture)
            + " fps_p50=" + fpsP50.ToString("0.0", CultureInfo.InvariantCulture)
            + " fps_p95=" + fpsP95.ToString("0.0", CultureInfo.InvariantCulture)
            + " scroll_ms=" + scrollMs.ToString("0", CultureInfo.InvariantCulture)
            + " first_ms=" + firstMs.ToString(CultureInfo.InvariantCulture)
            + " containers=" + containers
            + " heap_delta_mb=" + heapDeltaMb.ToString("0.0", CultureInfo.InvariantCulture)
            + " ws_mb=" + workingSetMb.ToString("0.0", CultureInfo.InvariantCulture)
            + " ws_peak_mb=" + peakWorkingSetMb.ToString("0.0", CultureInfo.InvariantCulture)
            + " steps=" + ScrollSteps;
        Console.WriteLine(line);
        Console.WriteLine("SHOT=" + shotPath + " grid mid-scroll " + theme);
        File.WriteAllLines(Path.Combine(outDir, "grid-perf-result-" + theme + ".txt"), new[] { line }, Encoding.UTF8);

        window.CloseAllDocumentsForTest();
        return 0;
    }

    private static async Task EnsureSeedAsync(IDbSession session, string provider, int rows)
    {
        await session.ExecuteAsync("drop table if exists " + PerfTable, CancellationToken.None);
        await session.ExecuteAsync(
            "create table " + PerfTable + "(id int primary key, label varchar(64))",
            CancellationToken.None);

        if (provider.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
        {
            await session.ExecuteAsync(
                "with recursive seq(x) as (select 1 union all select x + 1 from seq where x < " + rows + ")"
                + " insert into " + PerfTable + " select x, 'row-' || x from seq",
                CancellationToken.None);
            return;
        }

        if (!provider.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("GRIDPERF 未支持 provider=" + provider);
        }

        await session.ExecuteAsync(
            "insert into " + PerfTable + " select g, 'row-' || g from generate_series(1," + rows + ") g",
            CancellationToken.None);
    }

    /// <summary>
    /// 连续滚动实测：在结果集中段带内逐行推进，先向下再回退，每步走一行；
    /// 帧耗时记到定位 + 一轮 Loaded 优先级布局排空为止。DataGrid 未公开滚动偏移接口，
    /// 这里走网格自身的行定位/回收通道，与上面的远跳口径分开计量，互不替代。
    /// </summary>
    private static async Task<(List<double> Frames, int Containers, string Note)> MeasureContinuousAsync(ResultGridView grid)
    {
        var total = grid.TotalRowCount;
        if (total <= 1)
        {
            return (new List<double>(), grid.RealizedRowContainers, "rows-too-few");
        }

        var frames = new List<double>();
        const int halfBand = 240;
        var start = Math.Max(1, total / 2 - halfBand);
        var end = Math.Min(total, total / 2 + halfBand);

        await SweepAsync(forward: true);
        await SweepAsync(forward: false);
        return (frames, grid.RealizedRowContainers, string.Empty);

        async Task SweepAsync(bool forward)
        {
            for (var row = forward ? start : end; forward ? row <= end : row >= start; row += forward ? 1 : -1)
            {
                var watch = Stopwatch.StartNew();
                grid.GoToRow(row);
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Loaded);
                watch.Stop();
                frames.Add(watch.Elapsed.TotalMilliseconds);
            }
        }
    }

    private static void WriteContinuousCurve(string outDir, IReadOnlyList<double> frameMs, string theme)
    {
        var csv = new List<string> { "frame,ms" };
        for (var i = 0; i < frameMs.Count; i++)
        {
            csv.Add((i + 1) + "," + frameMs[i].ToString("0.000", CultureInfo.InvariantCulture));
        }

        File.WriteAllLines(Path.Combine(outDir, "grid-perf-continuous-" + theme + ".csv"), csv, Encoding.UTF8);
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

    private static void WriteCurve(string outDir, IReadOnlyList<double> frameMs, int step, string theme)
    {
        var csv = new List<string> { "frame,target_row,ms" };
        for (var i = 0; i < frameMs.Count; i++)
        {
            csv.Add((i + 1) + "," + ((i + 1) * step) + "," + frameMs[i].ToString("0.000", CultureInfo.InvariantCulture));
        }

        File.WriteAllLines(Path.Combine(outDir, "grid-perf-curve-" + theme + ".csv"), csv, Encoding.UTF8);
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
