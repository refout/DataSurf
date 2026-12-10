using Avalonia;
using Avalonia.Themes.Fluent;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;
using DataSurf.Desktop.Shell.Settings;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// P4-1 全局恢复默认回归：确认后所有设置项回出厂值并落盘；确认框取消时草稿与设置保持不变；
/// 既有「页脚 Reset 只重置当前页」的隔离行为不被破坏。
/// </summary>
public sealed class SettingsResetDefaultsHeadlessTests : IDisposable
{
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(),
        "ds-settings-reset-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Fact]
    public async Task ResetAllRestoresEveryPageToDefaultsAndPersists()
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
                    EditorFontSize = 16,
                    EditorTabWidth = 8,
                    ResultRowLimit = 50_000,
                    LogLevel = "warning",
                    GridRowHeight = 36,
                    NullDisplay = "NULL?",
                };
                settings.Save();

                var dialog = new SettingsWindow(settings, () => { });
                try
                {
                    dialog.Show();
                    dialog.ApplyForTest();
                    dialog.ResetAllSettingsForTest(true);

                    var draft = dialog.DraftForTest;
                    var reloaded = UiSettings.Load(path);

                    return (
                        DraftTheme: draft.ThemeMode,
                        DraftUiFontSize: draft.UiFontSize,
                        DraftToolWindowFont: draft.ToolWindowFont,
                        DraftEditorFontSize: draft.EditorFontSize,
                        DraftEditorTabWidth: draft.EditorTabWidth,
                        DraftResultRowLimit: draft.ResultRowLimit,
                        DraftLogLevel: draft.LogLevel,
                        DraftGridRowHeight: draft.GridRowHeight,
                        DraftNullDisplay: draft.NullDisplay,
                        ReloadedTheme: reloaded.ThemeMode,
                        ReloadedUiFontSize: reloaded.UiFontSize,
                        ReloadedToolWindowFont: reloaded.ToolWindowFont,
                        ReloadedEditorFontSize: reloaded.EditorFontSize,
                        ReloadedEditorTabWidth: reloaded.EditorTabWidth,
                        ReloadedResultRowLimit: reloaded.ResultRowLimit,
                        ReloadedLogLevel: reloaded.LogLevel,
                        ReloadedGridRowHeight: reloaded.GridRowHeight,
                        ReloadedNullDisplay: reloaded.NullDisplay,
                        ReloadedGridFontSize: reloaded.GridFontSize,
                        ReloadedValueEditorMaxLines: reloaded.ValueEditorMaxLines,
                        ReloadedBinaryDisplay: reloaded.BinaryDisplay,
                        ReloadedFilterHistorySize: reloaded.FilterHistorySize,
                        ReloadedTransactionMode: reloaded.TransactionMode,
                        ReloadedRestoreSession: reloaded.RestoreSession,
                        ReloadedDefaultRowLimit: reloaded.DefaultRowLimit,
                        ReloadedConnectTimeout: reloaded.ConnectTimeoutSeconds,
                        ReloadedZoomPercent: reloaded.ZoomPercent);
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
        Assert.Equal(13, snapshot.DraftEditorFontSize);
        Assert.Equal(4, snapshot.DraftEditorTabWidth);
        Assert.Equal(20_000, snapshot.DraftResultRowLimit);
        Assert.Equal("info", snapshot.DraftLogLevel);
        Assert.Equal(28, snapshot.DraftGridRowHeight);
        Assert.Equal("NULL", snapshot.DraftNullDisplay);

        Assert.Equal("dark", snapshot.ReloadedTheme);
        Assert.Equal(12, snapshot.ReloadedUiFontSize, 3);
        Assert.Equal(string.Empty, snapshot.ReloadedToolWindowFont);
        Assert.Equal(13, snapshot.ReloadedEditorFontSize);
        Assert.Equal(4, snapshot.ReloadedEditorTabWidth);
        Assert.Equal(20_000, snapshot.ReloadedResultRowLimit);
        Assert.Equal("info", snapshot.ReloadedLogLevel);
        Assert.Equal(28, snapshot.ReloadedGridRowHeight);
        Assert.Equal("NULL", snapshot.ReloadedNullDisplay);
        Assert.Equal(12, snapshot.ReloadedGridFontSize);
        Assert.Equal(20, snapshot.ReloadedValueEditorMaxLines);
        Assert.Equal("hex", snapshot.ReloadedBinaryDisplay);
        Assert.Equal(10, snapshot.ReloadedFilterHistorySize);
        Assert.Equal("auto", snapshot.ReloadedTransactionMode);
        Assert.True(snapshot.ReloadedRestoreSession);
        Assert.Equal(500, snapshot.ReloadedDefaultRowLimit);
        Assert.Equal(15, snapshot.ReloadedConnectTimeout);
        Assert.Equal(100, snapshot.ReloadedZoomPercent);
    }

    [Fact]
    public async Task ResetAllCancelKeepsDraftAndSettings()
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
                    ResultRowLimit = 50_000,
                    LogLevel = "warning",
                    GridRowHeight = 36,
                };
                settings.Save();

                var dialog = new SettingsWindow(settings, () => { });
                try
                {
                    dialog.SelectPageForTest(SettingsWindow.AppearancePageKey);
                    dialog.SetThemeModeForTest("light");
                    dialog.SetUiFontSizeForTest(16);

                    // confirmed=false：模拟确认框取消，草稿与设置都不应变化。
                    dialog.ResetAllSettingsForTest(false);

                    var draft = dialog.DraftForTest;
                    var reloaded = UiSettings.Load(path);
                    return (
                        DraftTheme: draft.ThemeMode,
                        DraftUiFontSize: draft.UiFontSize,
                        DraftResultRowLimit: draft.ResultRowLimit,
                        ReloadedTheme: reloaded.ThemeMode,
                        ReloadedUiFontSize: reloaded.UiFontSize,
                        ReloadedResultRowLimit: reloaded.ResultRowLimit,
                        ReloadedLogLevel: reloaded.LogLevel,
                        ReloadedGridRowHeight: reloaded.GridRowHeight);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.Equal("light", snapshot.DraftTheme);
        Assert.Equal(16, snapshot.DraftUiFontSize, 3);
        Assert.Equal(50_000, snapshot.DraftResultRowLimit);

        Assert.Equal("light", snapshot.ReloadedTheme);
        Assert.Equal(16, snapshot.ReloadedUiFontSize, 3);
        Assert.Equal(50_000, snapshot.ReloadedResultRowLimit);
        Assert.Equal("warning", snapshot.ReloadedLogLevel);
        Assert.Equal(36, snapshot.ReloadedGridRowHeight);
    }

    [Fact]
    public async Task PageResetOnlyRestoresCurrentPageAndKeepsOtherPages()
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
                    EditorTabWidth = 8,
                    EditorSoftWrap = true,
                };
                settings.Save();

                var dialog = new SettingsWindow(settings, () => { });
                try
                {
                    dialog.SelectPageForTest(SettingsWindow.AppearancePageKey);
                    dialog.SetThemeModeForTest("light");
                    dialog.SetUiFontSizeForTest(16);

                    dialog.SelectPageForTest(SettingsWindow.EditorPageKey);
                    dialog.SetEditorTabWidthForTest(8);
                    dialog.SetEditorSoftWrapForTest(true);

                    // 回到外观页，只重置当前页；编辑器页改动应保留。
                    dialog.SelectPageForTest(SettingsWindow.AppearancePageKey);
                    dialog.ResetCurrentPageForTest();

                    var draft = dialog.DraftForTest;
                    return (
                        DraftTheme: draft.ThemeMode,
                        DraftUiFontSize: draft.UiFontSize,
                        DraftEditorTabWidth: draft.EditorTabWidth,
                        DraftEditorSoftWrap: draft.EditorSoftWrap);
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
        Assert.Equal(8, snapshot.DraftEditorTabWidth);
        Assert.True(snapshot.DraftEditorSoftWrap);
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
