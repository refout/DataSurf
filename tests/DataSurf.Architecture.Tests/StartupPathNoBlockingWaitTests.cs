using System.Text.RegularExpressions;

namespace DataSurf.Architecture.Tests;

/// <summary>
/// 启动链路守卫：桌面启动源码里不允许出现同步阻塞等待（<c>.Wait()</c>、<c>.Result</c>、
/// <c>GetAwaiter().GetResult()</c>、<c>Thread.Sleep</c>），避免把主线程卡在主窗打开之前。
/// CLI 分支与桌面生命周期退出后的清理不在本扫描范围内。
/// </summary>
public class StartupPathNoBlockingWaitTests
{
    private static readonly Regex[] BlockingPatterns =
    {
        new(@"\.Wait\(\)"),
        new(@"\.Result\b"),
        new(@"GetAwaiter\(\)\.GetResult\(\)"),
        new(@"Thread\.Sleep"),
    };

    private static readonly string[] StartupFiles =
    {
        @"src/DataSurf.Desktop/Shell/Chrome/DesktopShell.cs",
        @"src/DataSurf.Desktop/App.Startup.cs",
        @"src/DataSurf.Desktop/Shell/Chrome/ShellWindow.cs",
        @"src/DataSurf.Desktop/Shell/Chrome/ShellWindow.Layout.cs",
        @"src/DataSurf.Desktop/Diagnostics/StartupTrace.cs",
    };

    [Fact]
    public void 启动路径不得存在同步阻塞等待()
    {
        var violations = new List<string>();

        foreach (var relative in StartupFiles)
        {
            var file = Path.Combine(RepositoryModel.RepoRoot, relative);
            if (!File.Exists(file))
            {
                violations.Add($"{relative}：文件不存在");
                continue;
            }

            var lineNo = 0;
            foreach (var line in File.ReadAllLines(file))
            {
                lineNo++;
                foreach (var pattern in BlockingPatterns)
                {
                    if (pattern.IsMatch(line))
                    {
                        violations.Add($"{relative}:{lineNo}：{line.Trim()}");
                    }
                }
            }
        }

        if (violations.Count > 0)
        {
            Assert.Fail("启动路径出现同步阻塞调用。\n" + string.Join("\n", violations));
        }
    }
}
