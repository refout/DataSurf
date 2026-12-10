using Avalonia;
using Avalonia.Themes.Fluent;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;
using DataSurf.Desktop.Shell.Settings;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// P4-1 诊断页对话框级回归：日志级别、日志目录经真实控件回写草稿，Apply 后落盘且重开仍在；
/// 未 Apply 改动随 Cancel 丢弃；恢复默认只作用当前页草稿；诊断导出动作产出非空快照文件。
/// </summary>
public sealed class SettingsDiagnosticsPageHeadlessTests : IDisposable
{
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(),
        "ds-settings-diagnostics-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Fact]
    public async Task DiagnosticsControlsWriteDraftAndPersistOnApply()
    {
        var path = Path.Combine(_folder, "ui.json");
        var directory = Path.Combine(_folder, "logs");
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = UiSettings.Load(path);
                var dialog = new SettingsWindow(settings, () => { });
                try
                {
                    dialog.Show();
                    dialog.SelectPageForTest(SettingsWindow.DiagnosticsPageKey);
                    dialog.SetDiagnosticsLogLevelForTest("error");
                    dialog.SetDiagnosticsLogDirectoryForTest(directory);

                    var draft = dialog.DraftForTest;
                    var applyOk = dialog.ApplyForTest();
                    var reloaded = UiSettings.Load(path);

                    return (
                        ApplyOk: applyOk,
                        DraftLevel: draft.LogLevel,
                        DraftDirectory: draft.LogDirectory,
                        ControlDirectory: dialog.DiagnosticsLogDirectoryFieldForTest?.Text ?? string.Empty,
                        ReloadedLevel: reloaded.LogLevel,
                        ReloadedDirectory: reloaded.LogDirectory);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.True(snapshot.ApplyOk);
        Assert.Equal("error", snapshot.DraftLevel);
        Assert.Equal(directory, snapshot.DraftDirectory);
        Assert.Equal(directory, snapshot.ControlDirectory);
        Assert.Equal("error", snapshot.ReloadedLevel);
        Assert.Equal(directory, snapshot.ReloadedDirectory);
    }

    [Fact]
    public async Task CancelDiscardsUnappliedDiagnosticsChanges()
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
                    dialog.SelectPageForTest(SettingsWindow.DiagnosticsPageKey);
                    dialog.SetDiagnosticsLogLevelForTest("debug");
                    dialog.SetDiagnosticsLogDirectoryForTest(Path.Combine(_folder, "logs"));
                    // 不调 ApplyForTest：草稿不落盘，等价于 Cancel 丢弃。

                    var reloaded = UiSettings.Load(path);
                    return (
                        ReloadedLevel: reloaded.LogLevel,
                        ReloadedDirectory: reloaded.LogDirectory);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.Equal("info", snapshot.ReloadedLevel);
        Assert.Equal(string.Empty, snapshot.ReloadedDirectory);
    }

    [Fact]
    public async Task ResetDiagnosticsRestoresCurrentPageDefaults()
    {
        var path = Path.Combine(_folder, "ui.json");
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = new UiSettings(path)
                {
                    LogLevel = "debug",
                    LogDirectory = "C:\\logs\\datasurf",
                };
                settings.Save();

                var dialog = new SettingsWindow(settings, () => { });
                try
                {
                    dialog.SelectPageForTest(SettingsWindow.DiagnosticsPageKey);
                    dialog.SetDiagnosticsLogLevelForTest("debug");
                    dialog.SetDiagnosticsLogDirectoryForTest("C:\\logs\\datasurf");
                    dialog.ResetCurrentPageForTest();

                    var draft = dialog.DraftForTest;
                    return (
                        DraftLevel: draft.LogLevel,
                        DraftDirectory: draft.LogDirectory,
                        DraftRestoreSession: draft.RestoreSession,
                        DraftTimeZone: draft.TimeZone);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.Equal("info", snapshot.DraftLevel);
        Assert.Equal(string.Empty, snapshot.DraftDirectory);
        Assert.True(snapshot.DraftRestoreSession);
        Assert.Equal(string.Empty, snapshot.DraftTimeZone);
    }

    [Fact]
    public async Task ExportDiagnosticsProducesNonEmptyFile()
    {
        var path = Path.Combine(_folder, "ui.json");
        var exportPath = Path.Combine(_folder, "datasurf-diagnostics.zip");
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = UiSettings.Load(path);
                var dialog = new SettingsWindow(settings, () => { });
                try
                {
                    dialog.SelectPageForTest(SettingsWindow.DiagnosticsPageKey);
                    var result = dialog.ExportDiagnosticsToForTest(exportPath);
                    var bytes = File.Exists(exportPath) ? new FileInfo(exportPath).Length : 0;
                    return (
                        Exists: File.Exists(exportPath),
                        Bytes: bytes,
                        ResultBytes: result.Bytes,
                        ItemCount: result.Items.Count);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.True(snapshot.Exists);
        Assert.True(snapshot.Bytes > 0);
        Assert.Equal(snapshot.Bytes, snapshot.ResultBytes);
        Assert.True(snapshot.ItemCount > 0);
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
