using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DataSurf.Core.Actions;
using DataSurf.Core.Connections;
using DataSurf.Core.Diagnostics;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Settings.Pages;

/// <summary>
/// 诊断页：日志级别、日志目录、诊断信息导出，以及会话恢复、时区、配置包与锁定来源汇总；
/// 策略锁定项禁用并挂来源提示，配置目录沿用既有数据目录。
/// </summary>
internal sealed class DiagnosticsPage : ISettingsPage
{
    private ComboBox _logLevel = null!;
    private TextBox _logDirectory = null!;
    private Button _exportButton = null!;
    private TextBlock _exportResult = null!;
    private Draft _draft = null!;
    private SettingsPageContext _context = null!;

    public string Key => SettingsWindow.DiagnosticsPageKey;

    public string Title => "Diagnostics";

    public string Icon => "activity";

    public string[] Keywords =>
        ["log", "level", "log directory", "diagnostics export", "timezone", "restore", "lock", "policy", "config pack"];

    public string Description => "Diagnostics Page Description";

    public Control BuildContent(SettingsPageContext context)
    {
        _draft = context.Draft;
        _context = context;
        return context.Page(
            BuildRuntimeCard(context),
            BuildLogCard(context),
            BuildConfigCard(context),
            BuildLockCard(context));
    }

    private Control BuildRuntimeCard(SettingsPageContext context)
    {
        var draft = context.Draft;
        _logLevel = context.Choice(
            new[] { Ui.T("Log Level Info"), Ui.T("Warning"), Ui.T("Error"), Ui.T("Log Level Debug") },
            LogLevelIndex(draft.LogLevel));
        _logLevel.SelectionChanged += (_, _) =>
        {
            draft.LogLevel = LogLevelValue(_logLevel.SelectedIndex);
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

        // 未设置时留空：空串表示跟随系统，不预选目录里的某个时区名；输入框不挂占位提示。
        var timeZone = context.TextBoxInput(draft.TimeZone);
        timeZone.TextChanged += (_, _) =>
        {
            draft.TimeZone = timeZone.Text?.Trim() ?? string.Empty;
            context.MarkDirty();
        };

        return context.Card(Ui.T("Runtime Card"),
            context.RegisterRow(SettingsWindow.DiagnosticsPageKey, Ui.T("Log Level"), _logLevel, "logLevel",
                new[] { "log", "level" }),
            restoreSessionRow,
            context.RegisterRow(SettingsWindow.DiagnosticsPageKey, Ui.T("Default Time Zone"), timeZone, "timeZone",
                new[] { "timezone" }));
    }

    private Control BuildLogCard(SettingsPageContext context)
    {
        var draft = context.Draft;
        _logDirectory = context.TextBoxInput(draft.LogDirectory);
        _logDirectory.TextChanged += (_, _) =>
        {
            SyncLogDirectoryForTest();
            context.MarkDirty();
        };

        var resetDirectory = new Button
        {
            Content = Ui.T("Reset Directory"),
            MinWidth = 88,
            Height = 32,
            VerticalAlignment = VerticalAlignment.Center,
        };
        resetDirectory.Click += (_, _) =>
        {
            _logDirectory.Text = string.Empty;
            SyncLogDirectoryForTest();
            context.MarkDirty();
        };

        var directoryHost = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _logDirectory, resetDirectory },
        };

        _exportButton = new Button
        {
            Content = Ui.T("Export Diagnostics…"),
            MinWidth = 120,
            Height = 32,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        _exportButton.Click += async (_, _) => await OnExportClickAsync();

        _exportResult = new TextBlock
        {
            FontSize = 11,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 0),
        };

        var exportHost = new StackPanel
        {
            Orientation = Orientation.Vertical,
            HorizontalAlignment = HorizontalAlignment.Left,
            Children = { _exportButton, _exportResult },
        };

        return context.Card(Ui.T("Log and Diagnostics Card"),
            context.RegisterRow(SettingsWindow.DiagnosticsPageKey, Ui.T("Log Directory"), directoryHost, null,
                new[] { "log", "directory" }, Ui.T("Log Directory Hint")),
            context.RegisterRow(SettingsWindow.DiagnosticsPageKey, Ui.T("Diagnostics Export"), exportHost, null,
                new[] { "diagnostics", "export" }));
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
        var lockSummary = new TextBlock
        {
            Text = SettingLocks.Describe(context.Policy),
            FontSize = 12,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
        };

        return context.Card(Ui.T("Lock Sources Card"), lockSummary);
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

    private async Task OnExportClickAsync()
    {
        var file = await _context.Owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Ui.T("Save Diagnostics Bundle"),
            SuggestedFileName = "datasurf-diagnostics-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip",
            DefaultExtension = "zip",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("ZIP") { Patterns = new[] { "*.zip" } },
            },
        });

        if (file is null)
        {
            return;
        }

        var path = file.TryGetLocalPath() ?? Path.Combine(Path.GetTempPath(), file.Name);
        RunExport(path);
    }

    /// <summary>把当前诊断快照写到指定路径；供按钮点击与无头测试接缝复用。</summary>
    private DiagnosticsResult RunExport(string targetPath)
    {
        try
        {
            var parent = Path.GetDirectoryName(Path.GetFullPath(targetPath));
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            var options = new DiagnosticsOptions(IncludeLogs: true, IncludeConnections: true, IncludeSettings: true, IncludeLocalStore: true);
            var result = DiagnosticsPackage.Export(targetPath, options, "desktop");
            _exportResult.Text = Ui.T("Exported Result", result.Path, result.Bytes);
            _exportResult.Foreground = Palette.Success;
            return result;
        }
        catch (Exception ex)
        {
            _exportResult.Text = Ui.T("Export Failed", ex.Message);
            _exportResult.Foreground = Palette.Error;
            throw;
        }
    }

    private static int LogLevelIndex(string level) => level.ToLowerInvariant() switch
    {
        "error" => 2,
        "warn" or "warning" => 1,
        "debug" => 3,
        _ => 0,
    };

    private static string LogLevelValue(int index) => index switch
    {
        1 => "warn",
        2 => "error",
        3 => "debug",
        _ => "info",
    };

    /// <summary>自检钩子：按口径选中日志级别档，走下拉事件回写草稿；产品代码不得调用。</summary>
    internal void SetLogLevelForTest(string level) => _logLevel.SelectedIndex = LogLevelIndex(level);

    /// <summary>自检钩子：写入日志目录文本框并按同一口径同步进草稿；产品代码不得调用。</summary>
    internal void SetLogDirectoryForTest(string directory)
    {
        _logDirectory.Text = directory;
        SyncLogDirectoryForTest();
    }

    /// <summary>自检接缝：把控件当前目录值同步进草稿；产品代码不得调用。</summary>
    internal void SyncLogDirectoryForTest() =>
        _draft.LogDirectory = _logDirectory.Text?.Trim() ?? string.Empty;

    /// <summary>自检钩子：暴露日志目录文本框，供无头回读控件文本；产品代码不得调用。</summary>
    internal TextBox LogDirectoryField => _logDirectory;

    /// <summary>自检钩子：导出诊断快照到指定路径并返回结果；产品代码不得调用。</summary>
    internal DiagnosticsResult ExportToForTest(string targetPath) => RunExport(targetPath);
}
