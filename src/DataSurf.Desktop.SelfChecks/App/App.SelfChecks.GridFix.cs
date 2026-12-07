using Avalonia.Controls.ApplicationLifetimes;

namespace DataSurf.Desktop.SelfChecks.App;

internal sealed partial class SelfCheckRunner
{
    /// <summary>P3 网格缺陷：四库真实 NULL 排序验证 + 网格/浮层截图。</summary>
    private static async Task<(bool Stop, int Failed)> RunGridFixChecksAsync(
        ShellWindow window,
        string path,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        var failed = await GridFixSelfCheck.RunAsync(window);
        return (false, failed);
    }
}
