using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Actions;
using DataSurf.Core.Connections;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop;

/// <summary>
/// 设置页：外观、编辑器、检查开关。只改这些能立刻看到效果的项，
/// 保存后写回 ui.json 并当场生效，不需要重启。
/// </summary>
internal sealed class SettingsWindow : Window
{
    private readonly UiSettings _settings;
    private readonly Action _apply;
    private readonly ComboBox _theme;
    private readonly ComboBox _fontSize;
    private readonly ComboBox _rowLimit;
    private readonly ComboBox _connectTimeout;
    private readonly ComboBox _commandTimeout;
    private readonly ComboBox _logLevel;
    private readonly ComboBox _language;
    private readonly ComboBox _timeZone;
    private readonly ComboBox _keymap;
    private readonly ComboBox _gridRowHeight;
    private readonly ComboBox _gridFontSize;
    private readonly ComboBox _exportFormat;
    private readonly ComboBox _exportEncoding;
    private readonly CheckBox _restoreSession;
    private readonly CheckBox _lineNumbers;
    private readonly CheckBox _checkErrors;
    private readonly CheckBox _checkWarnings;

    public SettingsWindow(UiSettings settings, Action apply)
    {
        _settings = settings;
        _apply = apply;

        Title = "设置";
        Width = 520;
        Height = 780;
        CanResize = false;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _theme = Choice(new[] { "跟随系统", "深色", "浅色" }, settings.ThemeMode.ToLowerInvariant() switch
        {
            "system" => 0,
            "light" => 2,
            _ => 1,
        });
        _rowLimit = Choice(new[] { "100", "500", "1 000", "5 000" }, settings.DefaultRowLimit switch
        {
            >= 5000 => 3,
            >= 1000 => 2,
            <= 100 => 0,
            _ => 1,
        });
        _fontSize = Choice(new[] { "12", "13", "14", "15" }, Math.Clamp((int)settings.EditorFontSize - 12, 0, 3));
        _connectTimeout = Choice(new[] { "5 秒", "15 秒", "30 秒", "60 秒" }, settings.ConnectTimeoutSeconds switch
        {
            <= 5 => 0,
            <= 15 => 1,
            <= 30 => 2,
            _ => 3,
        });
        _commandTimeout = Choice(new[] { "不限", "30 秒", "60 秒", "300 秒" }, settings.CommandTimeoutSeconds switch
        {
            <= 0 => 0,
            <= 30 => 1,
            <= 60 => 2,
            _ => 3,
        });
        _logLevel = Choice(new[] { "错误", "警告", "信息", "调试" }, settings.LogLevel.ToLowerInvariant() switch
        {
            "error" => 0,
            "warn" => 1,
            "debug" => 3,
            _ => 2,
        });

        _language = Choice(new[] { "简体中文" }, 0);
        _timeZone = Choice(TimeZoneNames, TimeZoneIndex(settings.TimeZone));
        _keymap = Choice(new[] { "默认（F5 执行）", "IDEA（Ctrl+Enter 执行）", "VS Code（Ctrl+Shift+Enter 执行）" }, settings.Keymap switch
        {
            "idea" => 1,
            "vscode" => 2,
            _ => 0,
        });
        _gridRowHeight = Choice(new[] { "24", "28", "32", "36" }, settings.GridRowHeight switch
        {
            <= 24 => 0,
            <= 28 => 1,
            <= 32 => 2,
            _ => 3,
        });
        _gridFontSize = Choice(new[] { "11", "12", "13", "14" }, Math.Clamp((int)Math.Round(settings.GridFontSize) - 11, 0, 3));
        _exportFormat = Choice(new[] { "CSV", "JSON", "INSERT" }, settings.ExportFormat switch
        {
            "json" => 1,
            "insert" => 2,
            _ => 0,
        });
        _exportEncoding = Choice(new[] { "UTF-8", "UTF-8 带 BOM", "UTF-16 LE" }, settings.ExportEncoding switch
        {
            "utf-8-bom" => 1,
            "utf-16" => 2,
            _ => 0,
        });
        _restoreSession = new CheckBox
        {
            Content = "启动时提示恢复上次会话",
            IsChecked = settings.RestoreSession,
        };

        _lineNumbers = new CheckBox        {
            Content = "显示行号",
            IsChecked = settings.ShowLineNumbers,
        };
        _checkErrors = new CheckBox
        {
            Content = "检查错误（表名、列名、括号）",
            IsChecked = settings.CheckErrors,
        };
        _checkWarnings = new CheckBox
        {
            Content = "检查关键字拼写（警告）",
            IsChecked = settings.CheckWarnings,
        };

        var folder = ConnectionStore.DefaultDirectory();
        var policy = PolicySettings.Load(folder);
        var openFolder = new Button { Content = "打开目录", VerticalAlignment = VerticalAlignment.Center };
        openFolder.Click += (_, _) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Console.WriteLine("OPEN_FOLDER=" + ex.Message);
            }
        };

        var pack = new Button { Content = "团队配置包…", HorizontalAlignment = HorizontalAlignment.Left };
        pack.Click += (_, _) => new ConfigPackWindow(ConnectionStore.Default, CustomActionStore.Default, folder).Show(this);
        var pathRow = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(openFolder, Dock.Right);
        pathRow.Children.Add(openFolder);
        pathRow.Children.Add(new TextBlock
        {
            Text = folder,
            FontSize = 12,
            Foreground = Palette.Muted,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
        });

        if (policy.IsLocked("theme"))
        {
            _theme.IsEnabled = false;
            ToolTip.SetTip(_theme, "已被策略文件锁定：" + policy.Value("theme"));
        }

        if (policy.IsLocked("defaultRowLimit"))
        {
            _rowLimit.IsEnabled = false;
            ToolTip.SetTip(_rowLimit, "已被策略文件锁定：" + policy.Value("defaultRowLimit"));
        }

        LockIfNeeded(policy, "connectTimeout", _connectTimeout);
        LockIfNeeded(policy, "commandTimeout", _commandTimeout);
        LockIfNeeded(policy, "logLevel", _logLevel);
        LockIfNeeded(policy, "language", _language);
        LockIfNeeded(policy, "timeZone", _timeZone);
        LockIfNeeded(policy, "keymap", _keymap);
        LockIfNeeded(policy, "gridRowHeight", _gridRowHeight);
        LockIfNeeded(policy, "gridFontSize", _gridFontSize);
        LockIfNeeded(policy, "exportFormat", _exportFormat);
        LockIfNeeded(policy, "exportEncoding", _exportEncoding);
        LockIfNeeded(policy, "restoreSession", _restoreSession);

        var save = new Button { Content = "保存", IsDefault = true, MinWidth = 88 };
        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 88 };
        save.Click += (_, _) =>
        {
            Save();
            Close();
        };
        cancel.Click += (_, _) => Close();

        var body = new StackPanel
        {
            Spacing = 14,
            Children =
            {
                Section("外观", Row("主题", _theme), new TextBlock
                {
                    Text = policy.IsLocked("theme") ? "已被策略锁定，界面不可改" : string.Empty,
                    FontSize = 11,
                    Foreground = Palette.Faint,
                }),
                Section("编辑器",
                    Row("字号", _fontSize),
                    _lineNumbers,
                    _checkErrors,
                    _checkWarnings),
                Section("数据", Row("默认行数上限", _rowLimit), Row("连接超时", _connectTimeout),
                    Row("命令超时", _commandTimeout), Row("日志级别", _logLevel),
                    Row("配置与凭据目录", pathRow), pack),
                Section("区域与键位",
                    Row("界面语言", _language),
                    Row("默认时区", _timeZone),
                    Row("键位映射", _keymap),
                    _restoreSession),
                Section("网格与导出",
                    Row("网格行高", _gridRowHeight),
                    Row("网格字号", _gridFontSize),
                    Row("导出格式", _exportFormat),
                    Row("导出编码", _exportEncoding)),
            },
        };

        var footer = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0),
            Children = { cancel, save },
        };

        var root = new DockPanel { Margin = new Thickness(20, 16, 20, 16) };
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        root.Children.Add(new ScrollViewer { Content = body });
        Content = root;
    }

    /// <summary>设置窗只需要一个入口，别处不关心它怎么建。</summary>
    public static Task ShowAsync(Window owner, UiSettings settings, Action apply) =>
        new SettingsWindow(settings, apply).ShowDialog(owner);

    private void Save()
    {
        _settings.ThemeMode = _theme.SelectedIndex switch { 0 => "system", 2 => "light", _ => "dark" };
        _settings.DarkTheme = ThemeManager.ResolveDark(_settings);
        _settings.DefaultRowLimit = (_rowLimit.SelectedItem as string ?? "500").Replace(" ", string.Empty) is var text && int.TryParse(text, out var limit) ? limit : 500;
        _settings.ConnectTimeoutSeconds = _connectTimeout.SelectedIndex switch { 0 => 5, 2 => 30, 3 => 60, _ => 15 };
        _settings.CommandTimeoutSeconds = _commandTimeout.SelectedIndex switch { 0 => 0, 1 => 30, 2 => 60, _ => 300 };
        _settings.LogLevel = _logLevel.SelectedIndex switch { 0 => "error", 1 => "warn", 3 => "debug", _ => "info" };
        DataSurf.Core.Diagnostics.Log.SetLevel(_settings.LogLevel);
        _settings.Language = "zh-CN";
        _settings.TimeZone = TimeZoneValue(_timeZone.SelectedIndex);
        _settings.Keymap = _keymap.SelectedIndex switch { 1 => "idea", 2 => "vscode", _ => "default" };
        _settings.GridRowHeight = _gridRowHeight.SelectedIndex switch { 0 => 24, 2 => 32, 3 => 36, _ => 28 };
        _settings.GridFontSize = 11 + Math.Clamp(_gridFontSize.SelectedIndex, 0, 3);
        _settings.ExportFormat = _exportFormat.SelectedIndex switch { 1 => "json", 2 => "insert", _ => "csv" };
        _settings.ExportEncoding = _exportEncoding.SelectedIndex switch { 1 => "utf-8-bom", 2 => "utf-16", _ => "utf-8" };
        _settings.RestoreSession = _restoreSession.IsChecked == true;

        // 策略锁定的项保存时再盖一次，手工改界面也压不过企业配置
        PolicySettings.Load(ConnectionStore.DefaultDirectory()).Apply(_settings);
        _settings.EditorFontSize = 12 + Math.Clamp(_fontSize.SelectedIndex, 0, 3);
        _settings.ShowLineNumbers = _lineNumbers.IsChecked == true;
        _settings.CheckErrors = _checkErrors.IsChecked == true;
        _settings.CheckWarnings = _checkWarnings.IsChecked == true;
        _settings.Save();
        ThemeManager.Apply(_settings);
        _apply();
    }

    private static readonly string[] TimeZoneNames =
    {
        "跟随系统", "UTC", "Asia/Shanghai", "Asia/Tokyo", "Europe/London", "America/New_York",
    };

    private static readonly string[] TimeZoneValues =
    {
        string.Empty, "UTC", "Asia/Shanghai", "Asia/Tokyo", "Europe/London", "America/New_York",
    };

    private static int TimeZoneIndex(string timeZone)
    {
        var index = Array.FindIndex(TimeZoneValues, value => value.Equals(timeZone, StringComparison.OrdinalIgnoreCase));
        return index < 0 ? 0 : index;
    }

    private static string TimeZoneValue(int index) =>
        index >= 0 && index < TimeZoneValues.Length ? TimeZoneValues[index] : string.Empty;

    /// <summary>策略锁定的下拉框置灰，并说明来源。</summary>
    private static void LockIfNeeded(PolicySettings policy, string key, Control field)
    {
        if (!policy.IsLocked(key))
        {
            return;
        }

        field.IsEnabled = false;
        ToolTip.SetTip(field, "已被策略文件锁定：" + policy.Value(key));
    }

    private static ComboBox Choice(string[] items, int selected) => new()
    {
        ItemsSource = items,
        SelectedIndex = selected,
        Width = 160,
        HorizontalAlignment = HorizontalAlignment.Left,
    };

    private static Control Section(string title, params Control[] rows)
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.Muted,
        });

        foreach (var row in rows)
        {
            panel.Children.Add(row);
        }

        return panel;
    }

    private static Control Row(string label, Control field) => new StackPanel
    {
        Spacing = 4,
        Children =
        {
            new TextBlock { Text = label, FontSize = 12, Foreground = Palette.Muted },
            field,
        },
    };
}







