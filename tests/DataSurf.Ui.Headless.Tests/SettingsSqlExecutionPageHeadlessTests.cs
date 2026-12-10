using Avalonia;
using Avalonia.Themes.Fluent;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;
using DataSurf.Desktop.Shell.Settings;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// P4-1 SQL Execution 页对话框级回归：结果集行数上限、事务模式、执行前确认经真实控件回写草稿，
/// Apply 后落盘且重开仍在；未 Apply 改动随 Cancel 丢弃；恢复默认只重置本页，其它页草稿字段不动。
/// </summary>
public sealed class SettingsSqlExecutionPageHeadlessTests : IDisposable
{
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(),
        "ds-settings-sql-execution-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Fact]
    public async Task ResultRowLimitModeAndConfirmPersistOnApply()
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
                    dialog.SelectPageForTest(SettingsWindow.SqlExecutionPageKey);

                    // 超界取值应被夹到 100 万上限。
                    dialog.SetResultRowLimitForTest("2000000");
                    var clamped = dialog.DraftForTest.ResultRowLimit;

                    dialog.SetResultRowLimitForTest("15000");
                    dialog.SetTransactionModeForTest("manual");
                    dialog.SetConfirmBeforeExecuteForTest(true);

                    var draft = dialog.DraftForTest;
                    var applyOk = dialog.ApplyForTest();
                    var reloaded = UiSettings.Load(path);

                    return (
                        ApplyOk: applyOk,
                        Clamped: clamped,
                        DraftResultRowLimit: draft.ResultRowLimit,
                        DraftMode: draft.TransactionMode,
                        DraftConfirm: draft.ConfirmBeforeExecute,
                        ReloadedResultRowLimit: reloaded.ResultRowLimit,
                        ReloadedMode: reloaded.TransactionMode,
                        ReloadedConfirm: reloaded.ConfirmBeforeExecute);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.True(snapshot.ApplyOk);
        Assert.Equal(1_000_000, snapshot.Clamped);
        Assert.Equal(15_000, snapshot.DraftResultRowLimit);
        Assert.Equal("manual", snapshot.DraftMode);
        Assert.True(snapshot.DraftConfirm);
        Assert.Equal(15_000, snapshot.ReloadedResultRowLimit);
        Assert.Equal("manual", snapshot.ReloadedMode);
        Assert.True(snapshot.ReloadedConfirm);
    }

    [Fact]
    public async Task CancelDiscardsUnappliedChanges()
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
                    dialog.SelectPageForTest(SettingsWindow.SqlExecutionPageKey);
                    dialog.SetResultRowLimitForTest("15000");
                    dialog.SetTransactionModeForTest("manual");
                    dialog.SetConfirmBeforeExecuteForTest(true);
                    // 不调 ApplyForTest：草稿不落盘，等价于 Cancel 丢弃。

                    var reloaded = UiSettings.Load(path);
                    return (
                        ResultRowLimit: reloaded.ResultRowLimit,
                        Mode: reloaded.TransactionMode,
                        Confirm: reloaded.ConfirmBeforeExecute);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.Equal(20_000, snapshot.ResultRowLimit);
        Assert.Equal("auto", snapshot.Mode);
        Assert.False(snapshot.Confirm);
    }

    [Fact]
    public async Task ResetRestoresPageDefaultsOnly()
    {
        var path = Path.Combine(_folder, "ui.json");
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = new UiSettings(path)
                {
                    ResultRowLimit = 50_000,
                    TransactionMode = "manual",
                    ConfirmBeforeExecute = true,
                    ThemeMode = "dark",
                };
                settings.Save();

                var dialog = new SettingsWindow(settings, () => { });
                try
                {
                    dialog.SelectPageForTest(SettingsWindow.SqlExecutionPageKey);
                    dialog.SetResultRowLimitForTest("90000");

                    var themeBeforeReset = dialog.DraftForTest.ThemeMode;
                    dialog.ResetCurrentPageForTest();

                    var draft = dialog.DraftForTest;
                    return (
                        ResultRowLimit: draft.ResultRowLimit,
                        Mode: draft.TransactionMode,
                        Confirm: draft.ConfirmBeforeExecute,
                        ThemeBeforeReset: themeBeforeReset,
                        ThemeAfterReset: draft.ThemeMode);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.Equal(20_000, snapshot.ResultRowLimit);
        Assert.Equal("auto", snapshot.Mode);
        Assert.False(snapshot.Confirm);
        // 只重置本页：外观页的主题草稿不被连带清空。
        Assert.Equal("dark", snapshot.ThemeBeforeReset);
        Assert.Equal("dark", snapshot.ThemeAfterReset);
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
