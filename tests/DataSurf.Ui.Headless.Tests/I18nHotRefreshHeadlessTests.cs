using Avalonia;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// P2-10 语言热刷新回归：切语言后空态文案、现存查询页签标题与工具窗标题即时重刷，
/// 不走截图，直接回读控件当前文案。外壳构造会改写进程级静态口径，挂进不并行的
/// <see cref="ShellWindowStaticStateCollection"/>，避免与网格/树用例互相踩状态。
/// </summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class I18nHotRefreshHeadlessTests
{
    [Fact]
    public async Task EmptyState_RefreshesOnLanguageSwitch()
    {
        await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = UiSettings.CreateDefault();
                var host = new SessionHost(Array.Empty<IProviderFactory>());
                var window = new ShellWindow(host, settings);
                try
                {
                    window.Show();
                    window.Measure(new Size(1280, 800));
                    window.Arrange(new Rect(0, 0, 1280, 800));
                    window.CloseAllDocumentsForTest();
                    Dispatcher.UIThread.RunJobs();

                    var titleZh = window.EmptyStateTitleForTest;
                    var hintZh = window.EmptyStateHintForTest;
                    var newQueryZh = window.EmptyStateNewForTest;

                    LocalizationService.Instance.Apply(Languages.EnUs);
                    Dispatcher.UIThread.RunJobs();

                    // 闭包内单例仍为 en-US，这里取期望资源值，避免 finally 恢复语言后取串错位。
                    Assert.NotEqual(titleZh, window.EmptyStateTitleForTest);
                    Assert.NotEqual(hintZh, window.EmptyStateHintForTest);
                    Assert.NotEqual(newQueryZh, window.EmptyStateNewForTest);
                    Assert.Equal(LocalizationService.Instance.Get("Empty State Title"), window.EmptyStateTitleForTest);
                    Assert.Equal(LocalizationService.Instance.Get("Empty State Hint"), window.EmptyStateHintForTest);
                    Assert.Equal(LocalizationService.Instance.Get("New Query"), window.EmptyStateNewForTest);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    window.Close();
                }
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task QueryTabTitle_RefreshesOnLanguageSwitch()
    {
        await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = UiSettings.CreateDefault();
                var host = new SessionHost(Array.Empty<IProviderFactory>());
                var window = new ShellWindow(host, settings);
                try
                {
                    window.Show();
                    window.Measure(new Size(1280, 800));
                    window.Arrange(new Rect(0, 0, 1280, 800));
                    Dispatcher.UIThread.RunJobs();

                    var titleZh = window.ActiveQueryTitleForTest;

                    LocalizationService.Instance.Apply(Languages.EnUs);
                    Dispatcher.UIThread.RunJobs();

                    Assert.NotEqual(titleZh, window.ActiveQueryTitleForTest);
                    Assert.StartsWith(LocalizationService.Instance.Get("Query"), window.ActiveQueryTitleForTest);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    window.Close();
                }
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task PanelTitles_RefreshOnLanguageSwitch()
    {
        await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = UiSettings.CreateDefault();
                var host = new SessionHost(Array.Empty<IProviderFactory>());
                var window = new ShellWindow(host, settings);
                try
                {
                    window.Show();
                    window.Measure(new Size(1280, 800));
                    window.Arrange(new Rect(0, 0, 1280, 800));
                    Dispatcher.UIThread.RunJobs();

                    var historyZh = window.HistoryPanelTitleForTest;
                    var auditZh = window.AuditPanelTitleForTest;
                    var outlineZh = window.OutlineTitleForTest;

                    LocalizationService.Instance.Apply(Languages.EnUs);
                    Dispatcher.UIThread.RunJobs();

                    Assert.NotEqual(historyZh, window.HistoryPanelTitleForTest);
                    Assert.NotEqual(auditZh, window.AuditPanelTitleForTest);
                    Assert.NotEqual(outlineZh, window.OutlineTitleForTest);
                    Assert.Equal(LocalizationService.Instance.Get("Execution History"), window.HistoryPanelTitleForTest);
                    Assert.Equal(LocalizationService.Instance.Get("Audit"), window.AuditPanelTitleForTest);
                    Assert.Equal(LocalizationService.Instance.Get("Outline"), window.OutlineTitleForTest);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    window.Close();
                }
            },
            CancellationToken.None);
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }

        MenuStyles.Register(Application.Current);
    }
}
