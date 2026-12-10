using Avalonia;
using Avalonia.Themes.Fluent;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 折叠开关即时生效：设置保存走 ApplySettings 后，按 FoldingEnabled 当场装/卸折叠边栏，
/// 不再等重开文档或诊断定时器。
/// 本类构造外壳，外壳构造会改写进程级静态口径，挂进不并行的静态口径集合
/// （见 <see cref="ShellWindowStaticStateCollection"/>）。
/// </summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class EditorFoldingApplyHeadlessTests
{
    private const string FoldableSql = "select 1;\nbegin\n  select 2;\nend;\n";

    [Fact]
    public async Task TogglingFoldingSettingRebuildsImmediately()
    {
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                if (Application.Current!.Styles.Count == 0)
                {
                    Application.Current.Styles.Add(new FluentTheme());
                }

                var settings = UiSettings.CreateDefault();
                settings.FoldingEnabled = true;
                var host = new SessionHost(Array.Empty<IProviderFactory>());
                var window = new ShellWindow(host, settings);
                try
                {
                    window.SetEditorTextForTest(FoldableSql);
                    window.ApplySettingsForTest();
                    var onInstalled = window.IsFoldingInstalledForTest;
                    var onCount = window.FoldingCountForTest;

                    settings.FoldingEnabled = false;
                    window.ApplySettingsForTest();
                    var offInstalled = window.IsFoldingInstalledForTest;

                    settings.FoldingEnabled = true;
                    window.ApplySettingsForTest();
                    var backInstalled = window.IsFoldingInstalledForTest;
                    var backCount = window.FoldingCountForTest;

                    return (onInstalled, onCount, offInstalled, backInstalled, backCount);
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.True(snapshot.onInstalled, "开着折叠时应装上折叠边栏");
        Assert.True(snapshot.onCount > 0, "BEGIN/END 块应至少产生一个折叠区");
        Assert.False(snapshot.offInstalled, "关掉折叠后应立刻卸载，不等重开文档");
        Assert.True(snapshot.backInstalled, "重新打开应立即装回");
        Assert.True(snapshot.backCount > 0);
    }
}
