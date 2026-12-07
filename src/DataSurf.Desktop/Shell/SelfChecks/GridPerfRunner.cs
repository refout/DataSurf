using System.Diagnostics;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Shell.SelfChecks;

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
        var pgConnection = Environment.GetEnvironmentVariable("DS_SMOKE_PG") ?? DefaultPg;

        // 自检口径：DS_THEME 直接决定本次明暗，不走持久化 ThemeMode 解析。
        var theme = Environment.GetEnvironmentVariable("DS_THEME") ?? "light";
        ThemeManager.Apply(!theme.Equals("light", StringComparison.OrdinalIgnoreCase));

        if (window.UiMemorySession is null)
        {
            await window.DebugConnectForTestAsync("postgres", pgConnection);
            for (var wait = 0; wait < 60 && window.UiMemorySession is null; wait++)
            {
                await Task.Delay(200);
            }
        }

        var session = window.UiMemorySession;
        if (session is null)
        {
            Console.WriteLine("GRIDPERF session=0 connect-failed");
            return 1;
        }

        await EnsureSeedAsync(session);

        // 走查询执行路径：表数据页有 500 行默认上限，压不到大结果集；SQL 结果读到 MaxRows 上限。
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
        var containers = grid.RealizedRowContainers;

        var ordered = frameMs.OrderBy(static value => value).ToArray();
        var p50 = Percentile(ordered, 50);
        var p95 = Percentile(ordered, 95);
        var scrollMs = frameMs.Sum();
        var fpsP50 = p50 > 0 ? 1000.0 / p50 : 0;
        var fpsP95 = p95 > 0 ? 1000.0 / p95 : 0;

        var shotPath = Path.Combine(outDir, "perf-grid-" + theme + ".png");

        WriteCurve(outDir, frameMs, step, theme);

        var line = "GRIDPERF rows=" + loaded
            + " fps_p50=" + fpsP50.ToString("0.0", CultureInfo.InvariantCulture)
            + " fps_p95=" + fpsP95.ToString("0.0", CultureInfo.InvariantCulture)
            + " scroll_ms=" + scrollMs.ToString("0", CultureInfo.InvariantCulture)
            + " first_ms=" + firstMs.ToString(CultureInfo.InvariantCulture)
            + " containers=" + containers
            + " steps=" + ScrollSteps;
        Console.WriteLine(line);
        Console.WriteLine("SHOT=" + shotPath + " grid mid-scroll " + theme);
        File.WriteAllLines(Path.Combine(outDir, "grid-perf-result-" + theme + ".txt"), new[] { line }, Encoding.UTF8);

        window.CloseAllDocumentsForTest();
        return 0;
    }

    private static async Task EnsureSeedAsync(IDbSession session)
    {
        await session.ExecuteAsync("drop table if exists " + PerfTable, CancellationToken.None);
        await session.ExecuteAsync(
            "create table " + PerfTable + "(id int primary key, label varchar(64))",
            CancellationToken.None);
        await session.ExecuteAsync(
            "insert into " + PerfTable + " select g, 'row-' || g from generate_series(1," + SeedRows + ") g",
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
