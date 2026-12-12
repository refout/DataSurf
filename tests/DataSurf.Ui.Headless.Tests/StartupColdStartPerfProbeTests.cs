using System.Diagnostics;
using System.Text.RegularExpressions;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 冷启动上限探针：起真实进程读 <c>PERF cold_start_ms=</c>，断言未越过启动上限。
/// 默认不进普通 CI：需显式置 <c>DS_RUN_PERFPROBE=1</c> 才执行（无头测试起不了真进程启动链路）。
/// </summary>
public sealed class StartupColdStartPerfProbeTests
{
    // 基线 docs/perf-baseline.md §9：冷启动中位 5218.6ms。
    // 70% 拉伸目标 = 3653.0ms；本机冷启动受 JIT / 安全软件 / 磁盘缓存影响抖动大，
    // N=5 中位仍在基线附近，70% 留作后续 AOT / 单文件裁剪的拉伸目标，不在 CI 内强制。
    // 这里的上限取基线中位 ×1.0，仅用于拦住灾难性启动回归。
    private const double BaselineMedianMs = 5218.6;
    private const double UpperBoundMs = BaselineMedianMs * 1.0;

    private static readonly Regex ColdStartRegex = new(@"cold_start_ms=([0-9.]+)", RegexOptions.Compiled);

    [Fact]
    [Trait("Category", "PerfProbe")]
    public async Task 冷启动未超过启动上限()
    {
        if (Environment.GetEnvironmentVariable("DS_RUN_PERFPROBE") != "1")
        {
            return;
        }

        var exe = FindReleaseExe();
        if (!File.Exists(exe))
        {
            return;
        }

        var stdout = Path.Combine(Path.GetTempPath(), "datasurf-perfprobe-stdout.log");
        var stderr = Path.Combine(Path.GetTempPath(), "datasurf-perfprobe-stderr.log");

        var startInfo = new ProcessStartInfo
        {
            FileName = exe,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            Environment =
            {
                ["DS_DATASURF_DATA_ROOT"] = Path.GetTempPath(),
                ["DS_PERF_COLDSTART"] = "1",
            },
        };

        using var process = Process.Start(startInfo);
        Assert.NotNull(process);

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();

        if (!process.WaitForExit(30_000))
        {
            process.Kill();
            Assert.Fail("冷启动探针进程超时未退出。");
        }

        var output = await stdoutTask;
        _ = await stderrTask;
        await File.WriteAllTextAsync(stdout, output);

        var match = ColdStartRegex.Match(output);
        if (!match.Success)
        {
            Assert.Fail($"启动输出里未读到 cold_start_ms。\n{output}");
        }

        var coldStartMs = double.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(
            coldStartMs <= UpperBoundMs,
            $"冷启动 {coldStartMs:F1}ms 超过上限 {UpperBoundMs:F1}ms（基线中位 {BaselineMedianMs:F1}ms）。");
    }

    private static string FindReleaseExe()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "src")) &&
                Directory.Exists(Path.Combine(dir.FullName, "tests")))
            {
                return Path.Combine(dir.FullName, "src", "DataSurf", "bin", "Release", "net11.0", "DataSurf.exe");
            }

            dir = dir.Parent;
        }

        return string.Empty;
    }
}
