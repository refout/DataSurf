using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Settings;

internal sealed partial class SettingsWindow
{
    private TextBlock _lockSummary = null!;

    private Control BuildDiagnosticsPage() => Page(
        BuildDiagnosticsRuntimeCard(),
        BuildDiagnosticsLogCard(),
        BuildDiagnosticsConfigCard(),
        BuildDiagnosticsLockCard());

    private Control BuildDiagnosticsRuntimeCard()
    {
        var logLevel = Choice(new[] { Ui.T("Error"), Ui.T("Warning"), Ui.T("Log Level Info"), Ui.T("Log Level Debug") }, LogLevelIndex(_draft.LogLevel));
        logLevel.SelectionChanged += (_, _) =>
        {
            _draft.LogLevel = logLevel.SelectedIndex switch
            {
                0 => "error",
                1 => "warn",
                3 => "debug",
                _ => "info",
            };
            MarkDirty();
        };

        var restoreSession = Check(Ui.T("Restore Session Check"), _draft.RestoreSession);
        restoreSession.IsCheckedChanged += (_, _) =>
        {
            _draft.RestoreSession = restoreSession.IsChecked == true;
            MarkDirty();
        };
        if (SettingLocks.IsLocked(_policy, "restoreSession"))
        {
            restoreSession.IsEnabled = false;
            ToolTip.SetTip(restoreSession, Ui.T("Locked By Prefix") + _policy.Value("restoreSession"));
        }

        var restoreSessionRow = RegisterCheck(DiagnosticsPageKey, restoreSession, new[] { "restore", "session" });

        var timeZone = Choice(TimeZoneCatalog.Names, TimeZoneCatalog.Index(_draft.TimeZone));
        timeZone.SelectionChanged += (_, _) =>
        {
            _draft.TimeZone = TimeZoneCatalog.Value(timeZone.SelectedIndex);
            MarkDirty();
        };

        return Card(Ui.T("Runtime Card"),
            RegisterRow(DiagnosticsPageKey, Ui.T("Log Level"), logLevel, "logLevel",
                new[] { "log", "level" }),
            restoreSessionRow,
            RegisterRow(DiagnosticsPageKey, Ui.T("Default Time Zone"), timeZone, "timeZone",
                new[] { "timezone" }));
    }

    private Control BuildDiagnosticsLogCard()
    {
        var logDirectory = TextBoxInput(_draft.LogDirectory);
        logDirectory.TextChanged += (_, _) =>
        {
            _draft.LogDirectory = logDirectory.Text?.Trim() ?? string.Empty;
            MarkDirty();
        };

        var exportDiagnostics = Check(Ui.T("Export Diagnostics Check"), _draft.ExportDiagnostics);
        exportDiagnostics.IsCheckedChanged += (_, _) =>
        {
            _draft.ExportDiagnostics = exportDiagnostics.IsChecked == true;
            MarkDirty();
        };
        var exportDiagnosticsRow = RegisterCheck(DiagnosticsPageKey, exportDiagnostics, new[] { "diagnostics", "export" });

        return Card(Ui.T("Log and Diagnostics Card"),
            RegisterRow(DiagnosticsPageKey, Ui.T("Log Directory"), logDirectory, null,
                new[] { "log", "directory" }, Ui.T("Log Directory Hint")),
            exportDiagnosticsRow);
    }

    private Control BuildDiagnosticsConfigCard()
    {
        var pathRow = new DockPanel { LastChildFill = true };
        var folderButton = OpenFolderButton();
        DockPanel.SetDock(folderButton, Dock.Right);
        pathRow.Children.Add(folderButton);
        pathRow.Children.Add(new TextBlock
        {
            Text = _dataFolder,
            FontSize = 12,
            Foreground = Palette.Muted,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0),
        });

        return Card(Ui.T("Configuration File Card"), pathRow, ConfigPackButton());
    }

    private Control BuildDiagnosticsLockCard()
    {
        _lockSummary = new TextBlock
        {
            Text = SettingLocks.Describe(_policy),
            FontSize = 12,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
        };

        return Card(Ui.T("Lock Sources Card"), _lockSummary);
    }

    private static int LogLevelIndex(string level) => level.ToLowerInvariant() switch
    {
        "error" => 0,
        "warn" => 1,
        "debug" => 3,
        _ => 2,
    };
}
