using Avalonia;
using Avalonia.Controls;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Schema.Editor.Table;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// P2-10 遗留硬编码债回归：Object/QuickDoc 副标题与按钮、表文档按钮文案接 resx 并随语言热刷新。
/// 断言直接回读控件当前文案，不数 count；挂进不并行的静态状态集合，避免与网格/树用例互踩。
/// </summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class I18nDebtHeadlessTests
{
    [Fact]
    public async Task ObjectPanelSubtitle_RefreshesOnLanguageSwitch()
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
                    var subtitleZh = window.ObjectPanelSubtitleForTest;

                    LocalizationService.Instance.Apply(Languages.EnUs);
                    Dispatcher.UIThread.RunJobs();

                    var expected = "public · " + T("Object Kind Table") + " · " + T("Object Columns Count", 3);
                    Assert.NotEqual(subtitleZh, window.ObjectPanelSubtitleForTest);
                    Assert.Equal(expected, window.ObjectPanelSubtitleForTest);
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
    public async Task QuickDocButtonsAndSubtitle_RefreshOnLanguageSwitch()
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

                    window.SeedQuickDocForTest("public", "users", "table", null);
                    var subtitleZh = window.QuickDocSubtitleForTest;
                    var definitionZh = window.QuickDocDefinitionButtonForTest;
                    var copyZh = window.QuickDocCopyQualifiedButtonForTest;

                    LocalizationService.Instance.Apply(Languages.EnUs);
                    Dispatcher.UIThread.RunJobs();

                    var expectedSubtitle = T("Object Kind Table") + " · public";
                    Assert.NotEqual(subtitleZh, window.QuickDocSubtitleForTest);
                    Assert.NotEqual(definitionZh, window.QuickDocDefinitionButtonForTest);
                    Assert.NotEqual(copyZh, window.QuickDocCopyQualifiedButtonForTest);
                    Assert.Equal(expectedSubtitle, window.QuickDocSubtitleForTest);
                    Assert.Equal(T("QuickDoc Definition"), window.QuickDocDefinitionButtonForTest);
                    Assert.Equal(T("QuickDoc Copy Qualified"), window.QuickDocCopyQualifiedButtonForTest);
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
    public async Task TableDocumentButtons_RefreshOnLanguageSwitch()
    {
        await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var session = new ProbeSession();
                var document = new TableDocument(session, "public", "users", 500, null);
                try
                {
                    var window = new Window { Content = document };
                    window.Show();
                    window.Measure(new Size(1200, 800));
                    window.Arrange(new Rect(0, 0, 1200, 800));
                    Dispatcher.UIThread.RunJobs();

                    var showSqlZh = document.ViewSqlButtonForTest;
                    var commitZh = document.CommitButtonForTest;
                    var discardZh = document.DiscardButtonForTest;
                    var commitTxZh = document.CommitTxButtonForTest;
                    var rollbackTxZh = document.RollbackTxButtonForTest;

                    LocalizationService.Instance.Apply(Languages.EnUs);
                    document.RefreshLanguage();

                    Assert.NotEqual(showSqlZh, document.ViewSqlButtonForTest);
                    Assert.NotEqual(commitZh, document.CommitButtonForTest);
                    Assert.NotEqual(discardZh, document.DiscardButtonForTest);
                    Assert.NotEqual(commitTxZh, document.CommitTxButtonForTest);
                    Assert.NotEqual(rollbackTxZh, document.RollbackTxButtonForTest);
                    Assert.Equal(T("View SQL"), document.ViewSqlButtonForTest);
                    Assert.Equal(T("Commit"), document.CommitButtonForTest);
                    Assert.Equal(T("Discard"), document.DiscardButtonForTest);
                    Assert.Equal(T("Commit Transaction"), document.CommitTxButtonForTest);
                    Assert.Equal(T("Rollback Transaction"), document.RollbackTxButtonForTest);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    session.DisposeAsync();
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
                try
                {
                    window.Show();
                    window.Measure(new Size(1280, 800));
                    window.Arrange(new Rect(0, 0, 1280, 800));
                    Dispatcher.UIThread.RunJobs();

                    window.SeedObjectDetailForTest("public", "users", "view", 5);
                    window.SeedQuickDocForTest("public", "users", "table", null);

                    LocalizationService.Instance.Apply(Languages.EnUs);
                    Dispatcher.UIThread.RunJobs();
                    var enObjectSubtitle = window.ObjectPanelSubtitleForTest;
                    var enQuickSubtitle = window.QuickDocSubtitleForTest;

                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    Dispatcher.UIThread.RunJobs();

                    Assert.NotEqual(enObjectSubtitle, window.ObjectPanelSubtitleForTest);
                    Assert.NotEqual(enQuickSubtitle, window.QuickDocSubtitleForTest);
                    var expectedObject = "public · " + T("Object Kind View") + " · " + T("Object Columns Count", 5);
                    var expectedQuick = T("Object Kind Table") + " · public";
                    Assert.Equal(expectedObject, window.ObjectPanelSubtitleForTest);
                    Assert.Equal(expectedQuick, window.QuickDocSubtitleForTest);
                }
                finally
                {
                    LocalizationService.Instance.Apply(Languages.ZhCn);
                    window.Close();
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
