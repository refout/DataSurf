using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace DataSurf.Desktop.Diagnostics;

/// <summary>
/// 冷启动分段打点记录器：仅在 <c>DS_PERF_STARTUP=1</c> 下采集，
/// 把各段相对进程启动的累计毫秒写入 <c>DS_PERF_STARTUP_OUT</c> 指定文件；
/// 正常启动路径不产生任何 IO 与分配。
/// </summary>
internal static class StartupTrace
{
    private static readonly Stopwatch Watch = Stopwatch.StartNew();
    private static readonly List<(string Segment, double Ms)> Marks = new();

    private static bool Enabled =>
        Environment.GetEnvironmentVariable("DS_PERF_STARTUP") == "1";

    /// <summary>记录一个分段点（累计耗时，非段内增量）。</summary>
    public static void Mark(string segment)
    {
        if (Enabled)
        {
            Marks.Add((segment, Watch.Elapsed.TotalMilliseconds));
        }
    }

    /// <summary>把分段点落盘；未开启时直接返回。</summary>
    public static void Flush()
    {
        if (!Enabled)
        {
            return;
        }

        var outPath = Environment.GetEnvironmentVariable("DS_PERF_STARTUP_OUT");
        if (string.IsNullOrWhiteSpace(outPath))
        {
            return;
        }

        var builder = new StringBuilder();
        var previous = 0.0;
        foreach (var (segment, ms) in Marks)
        {
            builder.Append(CultureInfo.InvariantCulture, $"{segment},{ms:F1},{ms - previous:F1}\n");
            previous = ms;
        }

        File.WriteAllText(outPath, builder.ToString(), Encoding.UTF8);
    }
}
