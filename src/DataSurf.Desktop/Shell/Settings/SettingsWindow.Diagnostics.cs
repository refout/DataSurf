using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Settings;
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

/// <summary>
/// 锁定来源解析：策略文件是当前唯一既有来源；配置包与用户锁定暂未落地，
/// 没有数据时汇总文案写“无锁定来源数据”，不臆造来源。Labels 存资源键，渲染时经 <c>Ui.T</c> 取串。
/// </summary>
internal static class SettingLocks
{
    private static readonly Dictionary<string, string> Labels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["theme"] = "Theme",
        ["defaultRowLimit"] = "Default Row Limit",
        ["connectTimeout"] = "Connect Timeout",
        ["commandTimeout"] = "Command Timeout",
        ["logLevel"] = "Log Level",
        ["language"] = "Interface Language",
        ["timeZone"] = "Default Time Zone",
        ["restoreSession"] = "Restore Session Check",
        ["keymap"] = "Mapping Scheme",
        ["gridRowHeight"] = "Row Height",
        ["gridFontSize"] = "Grid Font Size",
        ["exportFormat"] = "Default Format",
        ["exportEncoding"] = "Encoding",
    };

    public static bool IsLocked(PolicySettings policy, string key) => policy.IsLocked(key);

    public static string? Source(PolicySettings policy, string key) =>
        policy.IsLocked(key) ? Ui.T("Lock Source Policy") : null;

    public static IReadOnlyDictionary<string, string> Sources(PolicySettings policy)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in Labels.Keys)
        {
            if (policy.IsLocked(key))
            {
                result[key] = Ui.T("Lock Source Policy");
            }
        }

        return result;
    }

    public static string Describe(PolicySettings policy)
    {
        var locked = Sources(policy);
        if (locked.Count == 0)
        {
            return Ui.T("No Lock Source Data");
        }

        var names = locked.Keys.Select(key => Labels.TryGetValue(key, out var label) ? Ui.T(label) : key);
        return Ui.T("Locked By Prefix") + string.Join("、", names);
    }
}
