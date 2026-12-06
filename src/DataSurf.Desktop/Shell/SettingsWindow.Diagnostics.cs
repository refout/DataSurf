using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Shell;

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
        var logLevel = Choice(new[] { "错误", "警告", "信息", "调试" }, LogLevelIndex(_draft.LogLevel));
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

        var restoreSession = Check("启动时提示恢复上次会话", _draft.RestoreSession);
        restoreSession.IsCheckedChanged += (_, _) =>
        {
            _draft.RestoreSession = restoreSession.IsChecked == true;
            MarkDirty();
        };
        if (SettingLocks.IsLocked(_policy, "restoreSession"))
        {
            restoreSession.IsEnabled = false;
            ToolTip.SetTip(restoreSession, "已被策略锁定：" + _policy.Value("restoreSession"));
        }

        var restoreSessionRow = RegisterCheck(DiagnosticsPageKey, restoreSession, new[] { "恢复", "会话", "restore" });

        var timeZone = Choice(TimeZoneCatalog.Names, TimeZoneCatalog.Index(_draft.TimeZone));
        timeZone.SelectionChanged += (_, _) =>
        {
            _draft.TimeZone = TimeZoneCatalog.Value(timeZone.SelectedIndex);
            MarkDirty();
        };

        return Card("运行",
            RegisterRow(DiagnosticsPageKey, "日志级别", logLevel, "logLevel",
                new[] { "日志", "级别", "log", "level" }),
            restoreSessionRow,
            RegisterRow(DiagnosticsPageKey, "默认时区", timeZone, "timeZone",
                new[] { "时区", "timezone" }));
    }

    private Control BuildDiagnosticsLogCard()
    {
        var logDirectory = TextBoxInput(_draft.LogDirectory);
        logDirectory.TextChanged += (_, _) =>
        {
            _draft.LogDirectory = logDirectory.Text?.Trim() ?? string.Empty;
            MarkDirty();
        };

        var exportDiagnostics = Check("允许导出诊断信息包", _draft.ExportDiagnostics);
        exportDiagnostics.IsCheckedChanged += (_, _) =>
        {
            _draft.ExportDiagnostics = exportDiagnostics.IsChecked == true;
            MarkDirty();
        };
        var exportDiagnosticsRow = RegisterCheck(DiagnosticsPageKey, exportDiagnostics, new[] { "诊断", "导出", "diagnostics" });

        return Card("日志与诊断",
            RegisterRow(DiagnosticsPageKey, "日志目录", logDirectory, null,
                new[] { "日志", "目录", "log directory" }, "留空使用默认 logs 目录。"),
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

        return Card("配置文件", pathRow, ConfigPackButton());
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

        return Card("锁定来源", _lockSummary);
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
/// 没有数据时汇总文案写“无锁定来源数据”，不臆造来源。
/// </summary>
internal static class SettingLocks
{
    private static readonly Dictionary<string, string> Labels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["theme"] = "主题",
        ["defaultRowLimit"] = "默认行数上限",
        ["connectTimeout"] = "连接超时",
        ["commandTimeout"] = "命令超时",
        ["logLevel"] = "日志级别",
        ["language"] = "界面语言",
        ["timeZone"] = "默认时区",
        ["restoreSession"] = "启动恢复会话",
        ["keymap"] = "键位映射",
        ["gridRowHeight"] = "网格行高",
        ["gridFontSize"] = "网格字号",
        ["exportFormat"] = "导出格式",
        ["exportEncoding"] = "导出编码",
    };

    public static bool IsLocked(PolicySettings policy, string key) => policy.IsLocked(key);

    public static string? Source(PolicySettings policy, string key) =>
        policy.IsLocked(key) ? "策略" : null;

    public static IReadOnlyDictionary<string, string> Sources(PolicySettings policy)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in Labels.Keys)
        {
            if (policy.IsLocked(key))
            {
                result[key] = "策略";
            }
        }

        return result;
    }

    public static string Describe(PolicySettings policy)
    {
        var locked = Sources(policy);
        if (locked.Count == 0)
        {
            return "无锁定来源数据";
        }

        var names = locked.Keys.Select(key => Labels.TryGetValue(key, out var label) ? label : key);
        return "策略锁定：" + string.Join("、", names);
    }
}
