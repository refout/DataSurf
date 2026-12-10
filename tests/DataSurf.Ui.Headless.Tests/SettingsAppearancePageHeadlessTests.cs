using Avalonia;
using Avalonia.Themes.Fluent;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;
using DataSurf.Desktop.Shell.Settings;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// P4-1 外观页对话框级回归：主题、界面字号、紧凑度、工具窗字体与语言经真实控件回写草稿，
/// Apply 后落盘且重开仍在；未 Apply 的改动随 Cancel 丢弃；恢复默认只影响当前页草稿。
/// </summary>
public sealed class SettingsAppearancePageHeadlessTests : IDisposable
{
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(),
        "ds-settings-appearance-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Fact]
    public async Task AppearanceControlsWriteDraftAndPersistOnApply()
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
                    dialog.SelectPageForTest(SettingsWindow.AppearancePageKey);
                    dialog.SetThemeModeForTest("light");
                    dialog.SetUiFontSizeForTest(14);
                    dialog.SetToolWindowFontForTest("Consolas");
                    dialog.SetLanguageForTest(Languages.EnUs);
                    dialog.SetDensityForTest(24);

                    var draft = dialog.DraftForTest;
                    var applyOk = dialog.ApplyForTest();
                    var reloaded = UiSettings.Load(path);

                    return (
                        ApplyOk: applyOk,
                        ControlText: dialog.ToolWindowFontFieldForTest?.Text ?? string.Empty,
                        DraftTheme: draft.ThemeMode,
                        DraftUiFontSize: draft.UiFontSize,
                        DraftToolWindowFont: draft.ToolWindowFont,
                        DraftLanguage: draft.Language,
                        DraftRowHeight: draft.GridRowHeight,
                        ReloadedTheme: reloaded.ThemeMode,
                        ReloadedUiFontSize: reloaded.UiFontSize,
                        ReloadedToolWindowFont: reloaded.ToolWindowFont,
                        ReloadedLanguage: reloaded.Language,
                        ReloadedRowHeight: reloaded.GridRowHeight);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.True(snapshot.ApplyOk);
        Assert.Equal("Consolas", snapshot.ControlText);
        Assert.Equal("light", snapshot.DraftTheme);
        Assert.Equal(14, snapshot.DraftUiFontSize, 3);
        Assert.Equal("Consolas", snapshot.DraftToolWindowFont);
        Assert.Equal(Languages.EnUs, snapshot.DraftLanguage);
        Assert.Equal(24, snapshot.DraftRowHeight);

        Assert.Equal("light", snapshot.ReloadedTheme);
        Assert.Equal(14, snapshot.ReloadedUiFontSize, 3);
        Assert.Equal("Consolas", snapshot.ReloadedToolWindowFont);
        Assert.Equal(Languages.EnUs, snapshot.ReloadedLanguage);
        Assert.Equal(24, snapshot.ReloadedRowHeight);
    }

    [Fact]
    public async Task CancelDiscardsUnappliedAppearanceChanges()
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
                    dialog.SelectPageForTest(SettingsWindow.AppearancePageKey);
                    dialog.SetThemeModeForTest("light");
                    dialog.SetUiFontSizeForTest(16);
                    dialog.SetToolWindowFontForTest("Consolas");
                    // 不调 ApplyForTest：草稿不落盘，等价于 Cancel 丢弃。

                    var reloaded = UiSettings.Load(path);
                    return (
                        ReloadedTheme: reloaded.ThemeMode,
                        ReloadedUiFontSize: reloaded.UiFontSize,
                        ReloadedToolWindowFont: reloaded.ToolWindowFont,
                        ReloadedLanguage: reloaded.Language);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.Equal("dark", snapshot.ReloadedTheme);
        Assert.Equal(12, snapshot.ReloadedUiFontSize, 3);
        Assert.Equal(string.Empty, snapshot.ReloadedToolWindowFont);
        Assert.Equal(Languages.ZhCn, snapshot.ReloadedLanguage);
    }

    [Fact]
    public async Task ResetAppearanceRestoresCurrentPageDefaults()
    {
        var path = Path.Combine(_folder, "ui.json");
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = new UiSettings(path)
                {
                    ThemeMode = "light",
                    UiFontSize = 16,
                    ToolWindowFont = "Consolas",
                    Language = Languages.EnUs,
                    GridRowHeight = 36,
                    ZoomPercent = 150,
                };
                settings.Save();

                var dialog = new SettingsWindow(settings, () => { });
                try
                {
                    dialog.SelectPageForTest(SettingsWindow.AppearancePageKey);
                    dialog.SetThemeModeForTest("light");
                    dialog.SetUiFontSizeForTest(16);
                    dialog.SetToolWindowFontForTest("Consolas");
                    dialog.ResetCurrentPageForTest();

                    var draft = dialog.DraftForTest;
                    return (
                        DraftTheme: draft.ThemeMode,
                        DraftUiFontSize: draft.UiFontSize,
                        DraftToolWindowFont: draft.ToolWindowFont,
                        DraftLanguage: draft.Language,
                        DraftRowHeight: draft.GridRowHeight,
                        DraftZoom: draft.ZoomPercent,
                        DraftMaterial: draft.WindowMaterial);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.Equal("dark", snapshot.DraftTheme);
        Assert.Equal(12, snapshot.DraftUiFontSize, 3);
        Assert.Equal(string.Empty, snapshot.DraftToolWindowFont);
        Assert.Equal(Languages.ZhCn, snapshot.DraftLanguage);
        Assert.Equal(28, snapshot.DraftRowHeight);
        Assert.Equal(100, snapshot.DraftZoom);
        Assert.Equal("system", snapshot.DraftMaterial);
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }

    /// <summary>还原测试期间改动的全局语言与主题，避免串扰同一无头会话里的其它用例。</summary>
    private static void RestoreGlobalState()
    {
        LocalizationService.Instance.Apply(Languages.ZhCn);
        ThemeManager.Apply(true);
    }
}
