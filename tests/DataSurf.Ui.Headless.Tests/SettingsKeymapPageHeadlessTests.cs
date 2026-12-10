using Avalonia;
using Avalonia.Themes.Fluent;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;
using DataSurf.Desktop.Shell.Settings;
using DataSurf.Desktop.Shell.Settings.Models;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// P4-1 键位页对话框级回归：动作快捷键经真实控件回写草稿，Apply 后落盘且重开仍在；
/// 同一组合键被两个动作占用时冲突被检出并点亮徽标；未 Apply 改动随 Cancel 丢弃；恢复默认回到内置方案。
/// </summary>
public sealed class SettingsKeymapPageHeadlessTests : IDisposable
{
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(),
        "ds-settings-keymap-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Fact]
    public async Task ShortcutOverridePersistsOnApply()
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
                    dialog.SelectPageForTest(SettingsWindow.KeymapPageKey);
                    dialog.SetShortcutForTest("file.save", "Ctrl+Alt+S");
                    dialog.SetShortcutForTest("execute.statement", "Ctrl+E");

                    var draft = dialog.DraftForTest;
                    var applyOk = dialog.ApplyForTest();
                    var reloaded = UiSettings.Load(path);

                    return (
                        ApplyOk: applyOk,
                        DraftSave: draft.ShortcutOverrides["file.save"],
                        DraftExecute: draft.ShortcutOverrides["execute.statement"],
                        ReloadedSave: reloaded.ShortcutOverrides.TryGetValue("file.save", out var save) ? save : null,
                        ReloadedExecute: reloaded.ShortcutOverrides.TryGetValue("execute.statement", out var execute) ? execute : null);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.True(snapshot.ApplyOk);
        Assert.Equal("Ctrl+Alt+S", snapshot.DraftSave);
        Assert.Equal("Ctrl+E", snapshot.DraftExecute);
        Assert.Equal("Ctrl+Alt+S", snapshot.ReloadedSave);
        Assert.Equal("Ctrl+E", snapshot.ReloadedExecute);
    }

    [Fact]
    public async Task ConflictsAreDetectedWhenTwoActionsShareShortcut()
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
                    dialog.SelectPageForTest(SettingsWindow.KeymapPageKey);
                    dialog.SetShortcutForTest("file.open", "Ctrl+E");
                    dialog.SetShortcutForTest("file.save", "Ctrl+E");

                    var conflict = dialog.ConflictsForTest.FirstOrDefault(c => c.Shortcut == "Ctrl+E");
                    return (
                        HasCtrlEConflict: conflict is not null,
                        OpenInConflict: conflict?.ActionIds.Contains("file.open") ?? false,
                        SaveInConflict: conflict?.ActionIds.Contains("file.save") ?? false,
                        OpenBadgeVisible: dialog.IsConflictBadgeVisibleForTest("file.open"),
                        SaveBadgeVisible: dialog.IsConflictBadgeVisibleForTest("file.save"),
                        OpenShortcut: dialog.ShortcutForTest("file.open"),
                        SaveShortcut: dialog.ShortcutForTest("file.save"));
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.True(snapshot.HasCtrlEConflict);
        Assert.True(snapshot.OpenInConflict);
        Assert.True(snapshot.SaveInConflict);
        Assert.True(snapshot.OpenBadgeVisible);
        Assert.True(snapshot.SaveBadgeVisible);
        Assert.Equal("Ctrl+E", snapshot.OpenShortcut);
        Assert.Equal("Ctrl+E", snapshot.SaveShortcut);
    }

    [Fact]
    public async Task CancelDiscardsUnappliedShortcuts()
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
                    dialog.SelectPageForTest(SettingsWindow.KeymapPageKey);
                    dialog.SetShortcutForTest("file.save", "Ctrl+Alt+S");
                    dialog.SetShortcutForTest("execute.statement", "Ctrl+E");
                    // 不调 ApplyForTest：草稿不落盘，等价于 Cancel 丢弃。

                    var reloaded = UiSettings.Load(path);
                    return reloaded.ShortcutOverrides.Count;
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.Equal(0, snapshot);
    }

    [Fact]
    public async Task ResetKeymapRestoresBuiltInDefaults()
    {
        var path = Path.Combine(_folder, "ui.json");
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = new UiSettings(path) { Keymap = "idea" };
                settings.ShortcutOverrides["file.save"] = "Ctrl+Alt+S";
                settings.ShortcutOverrides["execute.statement"] = "Ctrl+E";
                settings.Save();

                var dialog = new SettingsWindow(settings, () => { });
                try
                {
                    dialog.SelectPageForTest(SettingsWindow.KeymapPageKey);
                    dialog.SetShortcutForTest("file.save", "Ctrl+Alt+S");
                    dialog.ResetCurrentPageForTest();

                    var draft = dialog.DraftForTest;
                    return (
                        DraftScheme: draft.Keymap,
                        OverrideCount: draft.ShortcutOverrides.Count,
                        SaveShortcut: draft.ShortcutOverrides.TryGetValue("file.save", out var save) ? save : null,
                        ResolvedSave: KeymapCatalog.Resolve(draft.Keymap, "file.save", draft.ShortcutOverrides));
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.Equal("default", snapshot.DraftScheme);
        Assert.Equal(0, snapshot.OverrideCount);
        Assert.Null(snapshot.SaveShortcut);
        Assert.Equal("Ctrl+S", snapshot.ResolvedSave);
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
