using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Actions;
using DataSurf.Core.Connections;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Settings.Pages;

/// <summary>
/// 诊断页：日志级别、会话恢复、时区、日志目录、诊断导出与锁定来源汇总；
/// 策略锁定项禁用并挂来源提示，配置目录沿用既有数据目录。
/// </summary>
internal sealed class DiagnosticsPage : ISettingsPage
{
    private TextBlock _lockSummary = null!;

    public string Key => SettingsWindow.DiagnosticsPageKey;

    public string Title => "Diagnostics";

    public string Icon => "activity";

    public string[] Keywords =>
        ["log", "level", "log directory", "diagnostics export", "timezone", "restore", "lock", "policy", "config pack"];

    public string Description => "Diagnostics Page Description";

    public Control BuildContent(SettingsPageContext context) => context.Page(
        BuildRuntimeCard(context),
        BuildLogCard(context),
        BuildConfigCard(context),
        BuildLockCard(context));

    private Control BuildRuntimeCard(SettingsPageContext context)
    {
        var draft = context.Draft;
        var logLevel = context.Choice(
            new[] { Ui.T("Error"), Ui.T("Warning"), Ui.T("Log Level Info"), Ui.T("Log Level Debug") },
            LogLevelIndex(draft.LogLevel));
        logLevel.SelectionChanged += (_, _) =>
        {
            draft.LogLevel = logLevel.SelectedIndex switch
            {
                0 => "error",
                1 => "warn",
                3 => "debug",
                _ => "info",
            };
            context.MarkDirty();
        };

        var restoreSession = context.Check(Ui.T("Restore Session Check"), draft.RestoreSession);
        restoreSession.IsCheckedChanged += (_, _) =>
        {
            draft.RestoreSession = restoreSession.IsChecked == true;
            context.MarkDirty();
        };
        if (SettingLocks.IsLocked(context.Policy, "restoreSession"))
        {
            restoreSession.IsEnabled = false;
            ToolTip.SetTip(restoreSession, Ui.T("Locked By Prefix") + context.Policy.Value("restoreSession"));
        }

        var restoreSessionRow = context.RegisterCheck(SettingsWindow.DiagnosticsPageKey, restoreSession, new[] { "restore", "session" });

        var timeZone = context.Choice(TimeZoneCatalog.Names, TimeZoneCatalog.Index(draft.TimeZone));
        timeZone.SelectionChanged += (_, _) =>
        {
            draft.TimeZone = TimeZoneCatalog.Value(timeZone.SelectedIndex);
            context.MarkDirty();
        };

        return context.Card(Ui.T("Runtime Card"),
            context.RegisterRow(SettingsWindow.DiagnosticsPageKey, Ui.T("Log Level"), logLevel, "logLevel",
                new[] { "log", "level" }),
            restoreSessionRow,
            context.RegisterRow(SettingsWindow.DiagnosticsPageKey, Ui.T("Default Time Zone"), timeZone, "timeZone",
                new[] { "timezone" }));
    }

    private Control BuildLogCard(SettingsPageContext context)
    {
        var draft = context.Draft;
        var logDirectory = context.TextBoxInput(draft.LogDirectory);
        logDirectory.TextChanged += (_, _) =>
        {
            draft.LogDirectory = logDirectory.Text?.Trim() ?? string.Empty;
            context.MarkDirty();
        };

        var exportDiagnostics = context.Check(Ui.T("Export Diagnostics Check"), draft.ExportDiagnostics);
        exportDiagnostics.IsCheckedChanged += (_, _) =>
        {
            draft.ExportDiagnostics = exportDiagnostics.IsChecked == true;
            context.MarkDirty();
        };
        var exportDiagnosticsRow = context.RegisterCheck(SettingsWindow.DiagnosticsPageKey, exportDiagnostics, new[] { "diagnostics", "export" });

        return context.Card(Ui.T("Log and Diagnostics Card"),
            context.RegisterRow(SettingsWindow.DiagnosticsPageKey, Ui.T("Log Directory"), logDirectory, null,
                new[] { "log", "directory" }, Ui.T("Log Directory Hint")),
            exportDiagnosticsRow);
    }

    private Control BuildConfigCard(SettingsPageContext context)
    {
        var pathRow = new DockPanel { LastChildFill = true };
        var folderButton = OpenFolderButton(context.DataFolder);
        DockPanel.SetDock(folderButton, Dock.Right);
        pathRow.Children.Add(folderButton);
        pathRow.Children.Add(new TextBlock
        {
            Text = context.DataFolder,
            FontSize = 12,
            Foreground = Palette.Muted,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0),
        });

        return context.Card(Ui.T("Configuration File Card"), pathRow, ConfigPackButton(context.Owner, context.DataFolder));
    }

    private Control BuildLockCard(SettingsPageContext context)
    {
        _lockSummary = new TextBlock
        {
            Text = SettingLocks.Describe(context.Policy),
            FontSize = 12,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
        };

        return context.Card(Ui.T("Lock Sources Card"), _lockSummary);
    }

    /// <summary>配置目录占位按钮：沿用既有数据目录，不新开第二套存储。</summary>
    private static Button OpenFolderButton(string dataFolder)
    {
        var button = new Button
        {
            Content = Ui.T("Open Folder"),
            MinWidth = 104,
            Height = 32,
            VerticalAlignment = VerticalAlignment.Center,
        };
        button.Click += (_, _) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = dataFolder, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Console.WriteLine("OPEN_FOLDER=" + ex.Message);
            }
        };
        return button;
    }

    private static Button ConfigPackButton(Window owner, string dataFolder)
    {
        var button = new Button
        {
            Content = Ui.T("Config Pack…"),
            MinWidth = 120,
            Height = 32,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        button.Click += (_, _) => new ConfigPackWindow(ConnectionStore.Default, CustomActionStore.Default, dataFolder).Show(owner);
        return button;
    }

    private static int LogLevelIndex(string level) => level.ToLowerInvariant() switch
    {
        "error" => 0,
        "warn" => 1,
        "debug" => 3,
        _ => 2,
    };
}
