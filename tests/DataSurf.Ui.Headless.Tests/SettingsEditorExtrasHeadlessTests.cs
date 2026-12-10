using Avalonia;
using Avalonia.Themes.Fluent;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;
using DataSurf.Desktop.Shell.Settings;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// P4-1 编辑器补项对话框级回归：Tab 宽度、软换行、空白字符显示经真实控件回写草稿，
/// Apply 后落盘且重开仍在；未 Apply 改动随 Cancel 丢弃；恢复默认只作用当前页草稿；
/// 并校验偏好经 <c>ApplySettings</c> 落到运行期编辑器属性。
/// </summary>
public sealed class SettingsEditorExtrasHeadlessTests : IDisposable
{
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(),
        "ds-settings-editor-extras-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Fact]
    public async Task EditorExtrasWriteDraftAndPersistOnApply()
    {
        var path = Path.Combine(_folder, "ui.json");
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = UiSettings.Load(path);
                var dialog = new SettingsWindow(settings, () => { });
                try
                {
                    dialog.Show();
                    dialog.SelectPageForTest(SettingsWindow.EditorPageKey);
                    dialog.SetEditorTabWidthForTest(8);
                    dialog.SetEditorSoftWrapForTest(true);
                    dialog.SetEditorShowWhitespaceForTest(true);

                    var draft = dialog.DraftForTest;
                    var applyOk = dialog.ApplyForTest();
                    var reloaded = UiSettings.Load(path);

                    return (
                        ApplyOk: applyOk,
                        DraftTabWidth: draft.EditorTabWidth,
                        DraftSoftWrap: draft.EditorSoftWrap,
                        DraftWhitespace: draft.EditorShowWhitespace,
                        ReloadedTabWidth: reloaded.EditorTabWidth,
                        ReloadedSoftWrap: reloaded.EditorSoftWrap,
                        ReloadedWhitespace: reloaded.EditorShowWhitespace);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.True(snapshot.ApplyOk);
        Assert.Equal(8, snapshot.DraftTabWidth);
        Assert.True(snapshot.DraftSoftWrap);
        Assert.True(snapshot.DraftWhitespace);

        Assert.Equal(8, snapshot.ReloadedTabWidth);
        Assert.True(snapshot.ReloadedSoftWrap);
        Assert.True(snapshot.ReloadedWhitespace);
    }

    [Fact]
    public async Task CancelDiscardsUnappliedEditorExtras()
    {
        var path = Path.Combine(_folder, "ui.json");
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = UiSettings.Load(path);
                var dialog = new SettingsWindow(settings, () => { });
                try
                {
                    dialog.SelectPageForTest(SettingsWindow.EditorPageKey);
                    dialog.SetEditorTabWidthForTest(8);
                    dialog.SetEditorSoftWrapForTest(true);
                    dialog.SetEditorShowWhitespaceForTest(true);
                    // 不调 ApplyForTest：草稿不落盘，等价于 Cancel 丢弃。

                    var reloaded = UiSettings.Load(path);
                    return (
                        ReloadedTabWidth: reloaded.EditorTabWidth,
                        ReloadedSoftWrap: reloaded.EditorSoftWrap,
                        ReloadedWhitespace: reloaded.EditorShowWhitespace);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.Equal(4, snapshot.ReloadedTabWidth);
        Assert.False(snapshot.ReloadedSoftWrap);
        Assert.False(snapshot.ReloadedWhitespace);
    }

    [Fact]
    public async Task ResetEditorExtrasRestoresCurrentPageDefaults()
    {
        var path = Path.Combine(_folder, "ui.json");
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = new UiSettings(path)
                {
                    EditorTabWidth = 8,
                    EditorSoftWrap = true,
                    EditorShowWhitespace = true,
                };
                settings.Save();

                var dialog = new SettingsWindow(settings, () => { });
                try
                {
                    dialog.SelectPageForTest(SettingsWindow.EditorPageKey);
                    dialog.SetEditorTabWidthForTest(8);
                    dialog.SetEditorShowWhitespaceForTest(true);
                    dialog.ResetCurrentPageForTest();

                    var draft = dialog.DraftForTest;
                    return (
                        DraftTabWidth: draft.EditorTabWidth,
                        DraftSoftWrap: draft.EditorSoftWrap,
                        DraftWhitespace: draft.EditorShowWhitespace);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.Equal(4, snapshot.DraftTabWidth);
        Assert.False(snapshot.DraftSoftWrap);
        Assert.False(snapshot.DraftWhitespace);
    }

    [Fact]
    public async Task EditorExtrasPropagateToRunningEditor()
    {
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                if (Application.Current!.Styles.Count == 0)
                {
                    Application.Current.Styles.Add(new FluentTheme());
                }

                var settings = UiSettings.CreateDefault();
                settings.EditorTabWidth = 8;
                settings.EditorSoftWrap = true;
                settings.EditorShowWhitespace = true;
                var host = new SessionHost(Array.Empty<IProviderFactory>());
                var window = new ShellWindow(host, settings);
                try
                {
                    window.ApplySettingsForTest();
                    var on = (window.EditorTabWidthForTest, window.EditorWordWrapForTest, window.EditorShowWhitespaceForTest);

                    settings.EditorTabWidth = 2;
                    settings.EditorSoftWrap = false;
                    settings.EditorShowWhitespace = false;
                    window.ApplySettingsForTest();
                    var off = (window.EditorTabWidthForTest, window.EditorWordWrapForTest, window.EditorShowWhitespaceForTest);

                    return (on, off);
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.Equal(8, snapshot.on.Item1);
        Assert.True(snapshot.on.Item2);
        Assert.True(snapshot.on.Item3);

        Assert.Equal(2, snapshot.off.Item1);
        Assert.False(snapshot.off.Item2);
        Assert.False(snapshot.off.Item3);
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }

    /// <summary>
    /// 还原 Apply 过程改动的全局语言与主题，避免无头共享会话状态串到后续用例。
    /// </summary>
    private static void RestoreGlobalState()
    {
        LocalizationService.Instance.Apply(Languages.ZhCn);
        ThemeManager.Apply(true);
    }
}
