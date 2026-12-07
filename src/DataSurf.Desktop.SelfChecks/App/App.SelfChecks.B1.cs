using Avalonia.Controls.ApplicationLifetimes;

namespace DataSurf.Desktop.SelfChecks.App;

internal sealed partial class SelfCheckRunner
{
    /// <summary>B1 批次：提交/撤销改动、历史缺失还原、表数据页网格第四批动作接线复核。</summary>
    private static async Task<(bool Stop, int Failed)> RunB1ChecksAsync(
        ShellWindow window,
        string path,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        var failed = await B1SelfCheck.RunAsync(window);
        return (false, failed);
    }
}
