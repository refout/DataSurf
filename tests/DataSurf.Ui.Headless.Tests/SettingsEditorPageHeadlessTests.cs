using Avalonia;
using Avalonia.Themes.Fluent;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;
using DataSurf.Desktop.Shell.Settings;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// P4-1 编辑器页对话框级回归：字体族/字号/行高、连字、光标样式与闪烁、代码折叠、智能键
/// 经真实控件回写草稿，Apply 后落盘且重开仍在；未 Apply 改动随 Cancel 丢弃；恢复默认只作用当前页草稿。
/// </summary>
public sealed class SettingsEditorPageHeadlessTests : IDisposable
{
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(),
        "ds-settings-editor-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Fact]
    public async Task EditorControlsWriteDraftAndPersistOnApply()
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
                    dialog.SetEditorFontFamilyForTest("Consolas");
                    dialog.SetEditorFontSizeForTest(14);
                    dialog.SetEditorLineHeightForTest(1.8);
                    dialog.SetEditorLigaturesForTest(true);
                    dialog.SetEditorCursorStyleForTest("block");
                    dialog.SetEditorCursorBlinkForTest(false);
                    dialog.SetEditorFoldingForTest(false);
                    dialog.SetEditorSmartCompletionForTest(false);
                    dialog.SetEditorSmartBracketsForTest(false);
                    dialog.SetEditorSmartQuotesForTest(false);

                    var draft = dialog.DraftForTest;
                    var applyOk = dialog.ApplyForTest();
                    var reloaded = UiSettings.Load(path);

                    return (
                        ApplyOk: applyOk,
                        DraftFamily: draft.EditorFontFamily,
                        DraftFontSize: draft.EditorFontSize,
                        DraftLineHeight: draft.EditorLineHeight,
                        DraftLigatures: draft.EditorLigatures,
                        DraftCursorStyle: draft.CursorStyle,
                        DraftCursorBlink: draft.CursorBlink,
                        DraftFolding: draft.FoldingEnabled,
                        DraftCompletion: draft.SmartCompletion,
                        DraftBrackets: draft.SmartBrackets,
                        DraftQuotes: draft.SmartQuotes,
                        ReloadedFamily: reloaded.EditorFontFamily,
                        ReloadedFontSize: reloaded.EditorFontSize,
                        ReloadedLineHeight: reloaded.EditorLineHeight,
                        ReloadedLigatures: reloaded.EditorLigatures,
                        ReloadedCursorStyle: reloaded.CursorStyle,
                        ReloadedCursorBlink: reloaded.CursorBlink,
                        ReloadedFolding: reloaded.FoldingEnabled,
                        ReloadedCompletion: reloaded.SmartCompletion,
                        ReloadedBrackets: reloaded.SmartBrackets,
                        ReloadedQuotes: reloaded.SmartQuotes);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.True(snapshot.ApplyOk);
        Assert.Equal("Consolas", snapshot.DraftFamily);
        Assert.Equal(14, snapshot.DraftFontSize, 3);
        Assert.Equal(1.8, snapshot.DraftLineHeight, 3);
        Assert.True(snapshot.DraftLigatures);
        Assert.Equal("block", snapshot.DraftCursorStyle);
        Assert.False(snapshot.DraftCursorBlink);
        Assert.False(snapshot.DraftFolding);
        Assert.False(snapshot.DraftCompletion);
        Assert.False(snapshot.DraftBrackets);
        Assert.False(snapshot.DraftQuotes);

        Assert.Equal("Consolas", snapshot.ReloadedFamily);
        Assert.Equal(14, snapshot.ReloadedFontSize, 3);
        Assert.Equal(1.8, snapshot.ReloadedLineHeight, 3);
        Assert.True(snapshot.ReloadedLigatures);
        Assert.Equal("block", snapshot.ReloadedCursorStyle);
        Assert.False(snapshot.ReloadedCursorBlink);
        Assert.False(snapshot.ReloadedFolding);
        Assert.False(snapshot.ReloadedCompletion);
        Assert.False(snapshot.ReloadedBrackets);
        Assert.False(snapshot.ReloadedQuotes);
    }

    [Fact]
    public async Task CancelDiscardsUnappliedEditorChanges()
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
                    dialog.SetEditorFontFamilyForTest("Consolas");
                    dialog.SetEditorFontSizeForTest(15);
                    dialog.SetEditorLineHeightForTest(2.0);
                    dialog.SetEditorLigaturesForTest(true);
                    dialog.SetEditorFoldingForTest(false);
                    dialog.SetEditorSmartCompletionForTest(false);
                    dialog.SetEditorSmartBracketsForTest(false);
                    dialog.SetEditorSmartQuotesForTest(false);
                    // 不调 ApplyForTest：草稿不落盘，等价于 Cancel 丢弃。

                    var reloaded = UiSettings.Load(path);
                    return (
                        ReloadedFamily: reloaded.EditorFontFamily,
                        ReloadedFontSize: reloaded.EditorFontSize,
                        ReloadedLineHeight: reloaded.EditorLineHeight,
                        ReloadedLigatures: reloaded.EditorLigatures,
                        ReloadedFolding: reloaded.FoldingEnabled,
                        ReloadedCompletion: reloaded.SmartCompletion,
                        ReloadedBrackets: reloaded.SmartBrackets,
                        ReloadedQuotes: reloaded.SmartQuotes);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.Equal("Cascadia Code, Consolas, Menlo, monospace", snapshot.ReloadedFamily);
        Assert.Equal(13, snapshot.ReloadedFontSize, 3);
        Assert.Equal(1.5, snapshot.ReloadedLineHeight, 3);
        Assert.False(snapshot.ReloadedLigatures);
        Assert.True(snapshot.ReloadedFolding);
        Assert.True(snapshot.ReloadedCompletion);
        Assert.True(snapshot.ReloadedBrackets);
        Assert.True(snapshot.ReloadedQuotes);
    }

    [Fact]
    public async Task ResetEditorRestoresCurrentPageDefaults()
    {
        var path = Path.Combine(_folder, "ui.json");
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = new UiSettings(path)
                {
                    EditorFontFamily = "Consolas",
                    EditorFontSize = 15,
                    EditorLineHeight = 2.0,
                    EditorLigatures = true,
                    CursorStyle = "block",
                    CursorBlink = false,
                    FoldingEnabled = false,
                    SmartCompletion = false,
                    SmartBrackets = false,
                    SmartQuotes = false,
                };
                settings.Save();

                var dialog = new SettingsWindow(settings, () => { });
                try
                {
                    dialog.SelectPageForTest(SettingsWindow.EditorPageKey);
                    dialog.SetEditorFontFamilyForTest("Consolas");
                    dialog.SetEditorFoldingForTest(false);
                    dialog.ResetCurrentPageForTest();

                    var draft = dialog.DraftForTest;
                    return (
                        DraftFamily: draft.EditorFontFamily,
                        DraftFontSize: draft.EditorFontSize,
                        DraftLineHeight: draft.EditorLineHeight,
                        DraftLigatures: draft.EditorLigatures,
                        DraftCursorStyle: draft.CursorStyle,
                        DraftCursorBlink: draft.CursorBlink,
                        DraftFolding: draft.FoldingEnabled,
                        DraftCompletion: draft.SmartCompletion,
                        DraftBrackets: draft.SmartBrackets,
                        DraftQuotes: draft.SmartQuotes);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.Equal("Cascadia Code, Consolas, Menlo, monospace", snapshot.DraftFamily);
        Assert.Equal(13, snapshot.DraftFontSize, 3);
        Assert.Equal(1.5, snapshot.DraftLineHeight, 3);
        Assert.False(snapshot.DraftLigatures);
        Assert.Equal("line", snapshot.DraftCursorStyle);
        Assert.True(snapshot.DraftCursorBlink);
        Assert.True(snapshot.DraftFolding);
        Assert.True(snapshot.DraftCompletion);
        Assert.True(snapshot.DraftBrackets);
        Assert.True(snapshot.DraftQuotes);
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
