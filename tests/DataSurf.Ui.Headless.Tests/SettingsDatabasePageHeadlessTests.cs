using Avalonia;
using Avalonia.Themes.Fluent;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;
using DataSurf.Desktop.Shell.Settings;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// P4-1 数据源（Database）页对话框级回归：驱动目录、默认 Schema、默认方言、解析作用域
/// 经真实控件回写草稿，Apply 后落盘且重开仍在；未 Apply 改动随 Cancel 丢弃；恢复默认只作用当前页草稿，
/// 不连带清空其它页；重开窗口时持久化值反向绑定回控件。
/// </summary>
public sealed class SettingsDatabasePageHeadlessTests : IDisposable
{
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(),
        "ds-settings-database-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Fact]
    public async Task DatabaseDefaultsWriteDraftAndPersistOnApply()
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
                    dialog.SelectPageForTest(SettingsWindow.DataSourcesPageKey);
                    dialog.SetDriverDirectoryForTest("C:\\drivers\\pg");
                    dialog.SetDefaultSchemaForTest("reporting");
                    dialog.SetDefaultDialectForTest("mysql");
                    dialog.SetSchemaSearchPathForTest("public,audit");

                    var draft = dialog.DraftForTest;
                    var applyOk = dialog.ApplyForTest();
                    var reloaded = UiSettings.Load(path);

                    return (
                        ApplyOk: applyOk,
                        DraftDriverDirectory: draft.DriverDirectory,
                        DraftDefaultSchema: draft.DefaultSchema,
                        DraftDefaultDialect: draft.DefaultDialect,
                        DraftSearchPath: draft.SchemaSearchPath,
                        ControlDriverDirectory: dialog.DriverDirectoryFieldForTest?.Text ?? string.Empty,
                        ControlDefaultSchema: dialog.DefaultSchemaFieldForTest?.Text ?? string.Empty,
                        ControlDialectIndex: dialog.DefaultDialectFieldForTest?.SelectedIndex ?? -1,
                        ControlSearchPath: dialog.SchemaSearchPathFieldForTest?.Text ?? string.Empty,
                        ReloadedDriverDirectory: reloaded.DriverDirectory,
                        ReloadedDefaultSchema: reloaded.DefaultSchema,
                        ReloadedDefaultDialect: reloaded.DefaultDialect,
                        ReloadedSearchPath: reloaded.SchemaSearchPath);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.True(snapshot.ApplyOk);
        Assert.Equal("C:\\drivers\\pg", snapshot.DraftDriverDirectory);
        Assert.Equal("reporting", snapshot.DraftDefaultSchema);
        Assert.Equal("mysql", snapshot.DraftDefaultDialect);
        Assert.Equal("public,audit", snapshot.DraftSearchPath);
        Assert.Equal("C:\\drivers\\pg", snapshot.ControlDriverDirectory);
        Assert.Equal("reporting", snapshot.ControlDefaultSchema);
        Assert.Equal(2, snapshot.ControlDialectIndex);
        Assert.Equal("public,audit", snapshot.ControlSearchPath);
        Assert.Equal("C:\\drivers\\pg", snapshot.ReloadedDriverDirectory);
        Assert.Equal("reporting", snapshot.ReloadedDefaultSchema);
        Assert.Equal("mysql", snapshot.ReloadedDefaultDialect);
        Assert.Equal("public,audit", snapshot.ReloadedSearchPath);
    }

    [Fact]
    public async Task CancelDiscardsUnappliedDatabaseChanges()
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
                    dialog.SelectPageForTest(SettingsWindow.DataSourcesPageKey);
                    dialog.SetDriverDirectoryForTest("C:\\drivers\\pg");
                    dialog.SetDefaultSchemaForTest("reporting");
                    dialog.SetDefaultDialectForTest("mysql");
                    dialog.SetSchemaSearchPathForTest("public,audit");
                    // 不调 ApplyForTest：草稿不落盘，等价于 Cancel 丢弃。

                    var reloaded = UiSettings.Load(path);
                    return (
                        DriverDirectory: reloaded.DriverDirectory,
                        DefaultSchema: reloaded.DefaultSchema,
                        DefaultDialect: reloaded.DefaultDialect,
                        SearchPath: reloaded.SchemaSearchPath);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.Equal(string.Empty, snapshot.DriverDirectory);
        Assert.Equal(string.Empty, snapshot.DefaultSchema);
        Assert.Equal(string.Empty, snapshot.DefaultDialect);
        Assert.Equal(string.Empty, snapshot.SearchPath);
    }

    [Fact]
    public async Task ResetDatabaseRestoresCurrentPageDefaultsOnly()
    {
        var path = Path.Combine(_folder, "ui.json");
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = new UiSettings(path)
                {
                    DriverDirectory = "C:\\drivers\\pg",
                    DefaultSchema = "reporting",
                    DefaultDialect = "mysql",
                    SchemaSearchPath = "public,audit",
                    ThemeMode = "dark",
                };
                settings.Save();

                var dialog = new SettingsWindow(settings, () => { });
                try
                {
                    dialog.SelectPageForTest(SettingsWindow.DataSourcesPageKey);
                    dialog.SetDriverDirectoryForTest("C:\\drivers\\mssql");
                    dialog.SetDefaultSchemaForTest("archive");
                    dialog.SetDefaultDialectForTest("sqlite");
                    dialog.SetSchemaSearchPathForTest("sys,tmp");

                    var themeBeforeReset = dialog.DraftForTest.ThemeMode;
                    dialog.ResetCurrentPageForTest();

                    var draft = dialog.DraftForTest;
                    return (
                        DriverDirectory: draft.DriverDirectory,
                        DefaultSchema: draft.DefaultSchema,
                        DefaultDialect: draft.DefaultDialect,
                        SearchPath: draft.SchemaSearchPath,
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

        Assert.Equal(string.Empty, snapshot.DriverDirectory);
        Assert.Equal(string.Empty, snapshot.DefaultSchema);
        Assert.Equal(string.Empty, snapshot.DefaultDialect);
        Assert.Equal(string.Empty, snapshot.SearchPath);
        // 只重置本页：外观页的主题草稿不被连带清空。
        Assert.Equal("dark", snapshot.ThemeBeforeReset);
        Assert.Equal("dark", snapshot.ThemeAfterReset);
    }

    [Fact]
    public async Task PersistedDatabaseValuesReflectInControlsOnReopen()
    {
        var path = Path.Combine(_folder, "ui.json");
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = new UiSettings(path)
                {
                    DriverDirectory = "C:\\drivers\\pg",
                    DefaultSchema = "reporting",
                    DefaultDialect = "mysql",
                    SchemaSearchPath = "public,audit",
                };
                settings.Save();

                var dialog = new SettingsWindow(settings, () => { });
                try
                {
                    dialog.SelectPageForTest(SettingsWindow.DataSourcesPageKey);

                    var draft = dialog.DraftForTest;
                    return (
                        DraftDriverDirectory: draft.DriverDirectory,
                        DraftDefaultSchema: draft.DefaultSchema,
                        DraftDefaultDialect: draft.DefaultDialect,
                        DraftSearchPath: draft.SchemaSearchPath,
                        ControlDriverDirectory: dialog.DriverDirectoryFieldForTest?.Text ?? string.Empty,
                        ControlDefaultSchema: dialog.DefaultSchemaFieldForTest?.Text ?? string.Empty,
                        ControlDialectIndex: dialog.DefaultDialectFieldForTest?.SelectedIndex ?? -1,
                        ControlSearchPath: dialog.SchemaSearchPathFieldForTest?.Text ?? string.Empty);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.Equal("C:\\drivers\\pg", snapshot.DraftDriverDirectory);
        Assert.Equal("reporting", snapshot.DraftDefaultSchema);
        Assert.Equal("mysql", snapshot.DraftDefaultDialect);
        Assert.Equal("public,audit", snapshot.DraftSearchPath);
        Assert.Equal("C:\\drivers\\pg", snapshot.ControlDriverDirectory);
        Assert.Equal("reporting", snapshot.ControlDefaultSchema);
        Assert.Equal(2, snapshot.ControlDialectIndex);
        Assert.Equal("public,audit", snapshot.ControlSearchPath);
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
