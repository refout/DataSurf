using Avalonia;
using Avalonia.Controls;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Schema.Editor.Panels;
using DataSurf.Desktop.Schema.Editor.Table;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// i18n 硬编码第二批回归：ObjectPanel 页签/DDL 按钮、QuickDoc 分区标题、TableDocument 工具条
/// 按钮与 ToolTip 接 resx 并随语言热刷新。断言直接回读控件当前文案，不数 count；挂进不并行的
/// 静态状态集合，避免与网格/树用例互踩。
/// </summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class I18nDebt2HeadlessTests
{
    [Fact]
    public async Task ObjectPanelTabsAndButtons_RefreshOnLanguageSwitch()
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

                    window.SeedObjectDetailForTest("public", "users", "table", 3);
                    var tabZh = window.ObjectPanelColumnTabForTest;
                    var newTabZh = window.ObjectPanelNewTabButtonForTest;

                    LocalizationService.Instance.Apply(Languages.EnUs);
                    Dispatcher.UIThread.RunJobs();

                    Assert.NotEqual(tabZh, window.ObjectPanelColumnTabForTest);
                    Assert.NotEqual(newTabZh, window.ObjectPanelNewTabButtonForTest);
                    Assert.Equal(T("Columns"), window.ObjectPanelColumnTabForTest);
                    Assert.Equal(T("New Tab"), window.ObjectPanelNewTabButtonForTest);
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
    public async Task QuickDocSectionTitles_RefreshOnLanguageSwitch()
    {
        await HeadlessFixture.Session.Dispatch(
            async () =>
            {
                EnsureTheme();
                var panel = new QuickDocPanel();
                var probe = new ProbeSession();
                try
                {
                    panel.IsVisible = true;
                    await panel.ShowAsync(probe, "public", "users", "table");
                    var zhTexts = panel.BodyTextsForTest.ToArray();

                    LocalizationService.Instance.Apply(Languages.EnUs);
                    Dispatcher.UIThread.RunJobs();

                    var enTexts = panel.BodyTextsForTest.ToArray();
                    Assert.Contains(T("Comment"), enTexts);
                    Assert.Contains(T("Columns Count", 0), enTexts);
                    Assert.Contains(T("References"), enTexts);
                    Assert.DoesNotContain(zhTexts.FirstOrDefault(), enTexts);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                }
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task TableDocumentControls_RefreshOnLanguageSwitch()
    {
        await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var probe = new ProbeSession();
                var document = new TableDocument(probe, "public", "users", 500, null);
                try
                {
                    var window = new Window { Content = document };
                    window.Show();
                    window.Measure(new Size(1200, 800));
                    window.Arrange(new Rect(0, 0, 1200, 800));
                    Dispatcher.UIThread.RunJobs();

                    var tooltipZh = document.ReloadToolTipForTest;
                    var compareZh = document.CompareButtonForTest;
                    var txZh = document.TxLabelForTest;

                    LocalizationService.Instance.Apply(Languages.EnUs);
                    document.RefreshLanguage();

                    Assert.NotEqual(tooltipZh, document.ReloadToolTipForTest);
                    Assert.NotEqual(compareZh, document.CompareButtonForTest);
                    Assert.NotEqual(txZh, document.TxLabelForTest);
                    Assert.Equal(T("Reload Data"), document.ReloadToolTipForTest);
                    Assert.Equal(T("Compare…"), document.CompareButtonForTest);
                    Assert.Equal(T("Tx Auto"), document.TxLabelForTest);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    probe.DisposeAsync();
                }
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task RestoredToChinese_AfterSwitchBack()
    {
        await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = UiSettings.CreateDefault();
                var host = new SessionHost(Array.Empty<IProviderFactory>());
                var window = new ShellWindow(host, settings);
                var probe = new ProbeSession();
                try
                {
                    window.Show();
                    window.Measure(new Size(1280, 800));
                    window.Arrange(new Rect(0, 0, 1280, 800));
                    Dispatcher.UIThread.RunJobs();
                    window.SeedObjectDetailForTest("public", "users", "table", 3);

                    LocalizationService.Instance.Apply(Languages.EnUs);
                    Dispatcher.UIThread.RunJobs();
                    var enTab = window.ObjectPanelColumnTabForTest;
                    var enNewTab = window.ObjectPanelNewTabButtonForTest;

                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    Dispatcher.UIThread.RunJobs();

                    Assert.NotEqual(enTab, window.ObjectPanelColumnTabForTest);
                    Assert.NotEqual(enNewTab, window.ObjectPanelNewTabButtonForTest);
                    Assert.Equal("列", window.ObjectPanelColumnTabForTest);
                    Assert.Equal("新标签页", window.ObjectPanelNewTabButtonForTest);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    window.Close();
                    probe.DisposeAsync();
                }
            },
            CancellationToken.None);
    }

    private static string T(string key) => LocalizationService.Instance.Get(key);

    private static string T(string key, params object[] args) =>
        string.Format(LocalizationService.Instance.Get(key), args);

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }

        MenuStyles.Register(Application.Current);
    }

    private sealed class ProbeSession : IDbSession
    {
        public ProviderDescriptor Descriptor { get; } = new("postgres", "PostgreSQL", Capabilities.SchemaBrowse);

        public bool ReadOnly => false;

        public Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken) =>
            Task.FromResult(QueryResult.Empty(TimeSpan.Zero));

        public Task<IReadOnlyList<ContainerInfo>> GetContainersAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ContainerInfo>>(Array.Empty<ContainerInfo>());

        public Task<IReadOnlyList<DbObject>> GetObjectsAsync(string container, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DbObject>>(Array.Empty<DbObject>());

        public Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(
            string container,
            string objectName,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ColumnInfo>>(Array.Empty<ColumnInfo>());

        public Task PingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
