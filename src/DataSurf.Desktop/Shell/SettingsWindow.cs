using System.Diagnostics;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Actions;
using DataSurf.Core.Connections;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Shell;
/// <summary>
/// 设置页按 DataGrip 的组织方式分两栏：左侧是分类，右侧是当前分类的选项。
/// 只保留能立即生效的项，保存后写回 ui.json，不要求重启。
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
    private readonly TextBlock _pageTitle = new();
    private readonly TextBlock _pageDescription = new();
    private readonly ContentControl _pageHost = new();
    private readonly ListBox _nav = new();
    private readonly TextBox _navSearch = new();
    private readonly IReadOnlyList<SavedConnection> _connections;
    private readonly Action<SavedConnection>? _editConnection;
    private readonly Action? _addConnection;
    private readonly string[] _pageNames = { "外观", "编辑器", "数据", "数据源", "网格与导出", "快捷键", "关于" };
    private readonly Dictionary<string, Control> _pages = new(StringComparer.Ordinal);

    public SettingsWindow(
        UiSettings settings,
        Action apply,
        IReadOnlyList<SavedConnection>? connections = null,
        Action<SavedConnection>? editConnection = null,
        Action? addConnection = null)
    {
        _settings = settings;
        _apply = apply;
        _connections = connections ?? Array.Empty<SavedConnection>();
        _editConnection = editConnection;
        _addConnection = addConnection;

        Title = "设置";
        Width = 860;
        Height = 640;
        MinWidth = 720;
        MinHeight = 480;
        Background = Palette.Background;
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
        _timeZone = Choice(TimeZoneCatalog.Names, TimeZoneCatalog.Index(settings.TimeZone));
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
        _exportFormat = Choice(new[] { "CSV", "XLSX", "JSON", "INSERT" }, settings.ExportFormat switch
        {
            "xlsx" => 1,
            "json" => 2,
            "insert" => 3,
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
        _lineNumbers = new CheckBox
        {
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

        BuildPages(folder, policy, openFolder, pack);

        _nav.ItemsSource = _pageNames;
        _nav.SelectedIndex = 0;
        _nav.Width = 188;
        _nav.Background = Palette.SurfaceAlt;
        _nav.BorderThickness = new Thickness(0);
        _nav.Padding = new Thickness(8, 10);
        _nav.SelectionChanged += (_, _) => ShowPage(_nav.SelectedItem as string ?? "外观");
        ShowPage("外观");

        _navSearch.PlaceholderText = "搜索设置";
        _navSearch.FontSize = 12;
        _navSearch.Height = 28;
        _navSearch.Margin = new Thickness(12, 0, 12, 8);
        _navSearch.TextChanged += (_, _) => FilterNavigation(_navSearch.Text);

        _pageTitle.FontSize = 18;
        _pageTitle.FontWeight = FontWeight.SemiBold;
        _pageTitle.Foreground = Palette.TextStrong;
        _pageDescription.FontSize = 12;
        _pageDescription.Foreground = Palette.Muted;
        _pageDescription.TextWrapping = TextWrapping.Wrap;
        _pageHost.Margin = new Thickness(0, 16, 0, 0);

        var right = new DockPanel { Margin = new Thickness(24, 18, 20, 16) };
        var footer = BuildFooter();
        DockPanel.SetDock(footer, Dock.Bottom);
        right.Children.Add(footer);
        right.Children.Add(new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new StackPanel
            {
                Children = { _pageTitle, _pageDescription, _pageHost },
            },
        });

        var leftTitle = new TextBlock
        {
            Text = "设置",
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
            Margin = new Thickness(18, 18, 12, 12),
        };

        var left = new DockPanel
        {
            Background = Palette.SurfaceAlt,
            Children = { leftTitle, _navSearch, _nav },
        };
        DockPanel.SetDock(leftTitle, Dock.Top);
        DockPanel.SetDock(_navSearch, Dock.Top);

        var root = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("196,*"),
            Children = { left, right },
        };
        Avalonia.Controls.Grid.SetColumn(right, 1);
        Content = root;
    }

    /// <summary>设置窗只需要一个入口，别处不关心它怎么建。</summary>
    public static Task ShowAsync(
        Window owner,
        UiSettings settings,
        Action apply,
        IReadOnlyList<SavedConnection>? connections = null,
        Action<SavedConnection>? editConnection = null,
        Action? addConnection = null) =>
        new SettingsWindow(settings, apply, connections, editConnection, addConnection).ShowDialog(owner);

    private void BuildPages(
        string folder,
        PolicySettings policy,
        Button openFolder,
        Button pack)
    {
        var themeHint = new TextBlock
        {
            Text = policy.IsLocked("theme") ? "已被策略锁定，界面不可改" : "深色和浅色都使用同一套 DataGrip 层级色。",
            FontSize = 11,
            Foreground = Palette.Faint,
            TextWrapping = TextWrapping.Wrap,
        };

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

        _pages["外观"] = Page(
            "界面外观",
            "主题、语言和时区；切换后立即应用到当前窗口。",
            Card("配色",
                Row("主题", _theme, themeHint),
                Row("界面语言", _language)),
            Card("区域",
                Row("默认时区", _timeZone),
                _restoreSession));

        _pages["编辑器"] = Page(
            "SQL 编辑器",
            "编辑器的字号、行号和输入检查。检查只做结构提示，不会替代服务器执行。",
            Card("显示",
                Row("字号", _fontSize),
                _lineNumbers),
            Card("输入检查",
                _checkErrors,
                _checkWarnings),
            Card("按键",
                Row("键位映射", _keymap)));

        _pages["数据"] = Page(
            "数据与连接",
            "查询行数、连接与命令超时，以及配置和凭据的落盘位置。",
            Card("查询",
                Row("默认行数上限", _rowLimit),
                Row("连接超时", _connectTimeout),
                Row("命令超时", _commandTimeout)),
            Card("诊断",
                Row("日志级别", _logLevel)),
            Card("配置文件",
                pathRow,
                pack));

        var sourceRows = new List<Control>();
        foreach (var connection in _connections)
        {
            var edit = new Button { Content = "编辑", MinWidth = 56, FontSize = 11 };
            edit.Click += (_, _) =>
            {
                Close();
                _editConnection?.Invoke(connection);
            };
            var providerLabel = connection.ProviderId.ToLowerInvariant() switch
            {
                "postgres" or "postgresql" => "PostgreSQL",
                "sqlite" => "SQLite",
                "mysql" => "MySQL",
                "mariadb" => "MariaDB",
                "sqlserver" or "mssql" => "SQL Server",
                "oracle" => "Oracle",
                "redis" => "Redis",
                _ => connection.ProviderId,
            };
            var source = new Avalonia.Controls.Grid
            {
                ColumnDefinitions = new ColumnDefinitions("22,*,Auto,Auto"),
            };
            source.Children.Add(Icons.View("database", 14, Palette.Muted));
            source.Children.Add(new StackPanel
            {
                Spacing = 1,
                Children =
                {
                    new TextBlock { Text = connection.Name, FontSize = 12, Foreground = Palette.Text },
                    new TextBlock
                    {
                        Text = providerLabel + (connection.ReadOnly ? " · 只读" : string.Empty),
                        FontSize = 10,
                        Foreground = Palette.Faint,
                    },
                },
            });
            var environment = connection.Environment?.Trim();
            Border? environmentBadge = null;
            if (!string.IsNullOrEmpty(environment))
            {
                environmentBadge = new Border
                {
                    Padding = new Thickness(5, 1),
                    CornerRadius = new CornerRadius(3),
                    Background = connection.ReadOnly ? Palette.SurfaceAlt : Palette.AccentSoft,
                    Child = new TextBlock
                    {
                        Text = environment,
                        FontSize = 10,
                        Foreground = connection.ReadOnly ? Palette.Muted : Palette.Accent,
                    },
                };
                source.Children.Add(environmentBadge);
            }

            source.Children.Add(edit);
            Avalonia.Controls.Grid.SetColumn((Control)source.Children[1], 1);
            if (environmentBadge is not null)
            {
                Avalonia.Controls.Grid.SetColumn(environmentBadge, 2);
            }

            Avalonia.Controls.Grid.SetColumn(edit, 3);
            sourceRows.Add(source);
        }

        if (sourceRows.Count == 0)
        {
            sourceRows.Add(new TextBlock { Text = "还没有保存的数据源。", FontSize = 12, Foreground = Palette.Muted });
        }

        var addSource = new Button
        {
            Content = "新建数据源…",
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        addSource.Click += (_, _) =>
        {
            Close();
            _addConnection?.Invoke();
        };

        _pages["数据源"] = Page(
            "数据源",
            "已保存的连接。编辑会打开连接对话框，保存后回到对象树。",
            Card("连接", sourceRows.ToArray()),
            Card("新建", addSource));

        _pages["网格与导出"] = Page(
            "网格与导出",
            "结果网格的密度和默认导出格式；新开的结果页立即使用这些值。",
            Card("结果网格",
                Row("行高", _gridRowHeight),
                Row("字号", _gridFontSize)),
            Card("导出",
                Row("默认格式", _exportFormat),
                Row("编码", _exportEncoding)));

        _pages["快捷键"] = Page(
            "快捷键",
            "常用操作在编辑器里的键位。",
            Card("执行",
                Shortcut("F5 / Ctrl+Enter", "执行光标处语句"),
                Shortcut("Ctrl+Shift+Enter", "执行整个脚本"),
                Shortcut("Ctrl+Alt+L", "格式化 SQL")),
            Card("导航",
                Shortcut("Ctrl+K", "搜索对象和命令"),
                Shortcut("Ctrl+Space", "打开补全"),
                Shortcut("Ctrl+Shift+H", "本地历史"),
                Shortcut("Ctrl+G", "结果网格转到行"),
                Shortcut("Ctrl+O", "打开 SQL 文件"),
                Shortcut("Ctrl+S", "保存")),
            Card("编辑",
                Shortcut("Ctrl+D", "复制选中或当前行"),
                Shortcut("Ctrl+C", "无选中时复制当前行"),
                Shortcut("Ctrl+Shift+K", "删除当前行"),
                Shortcut("Alt+Up / Alt+Down", "上移 / 下移当前行"),
                Shortcut("Ctrl+/", "切换行注释"),
                Shortcut("Ctrl+Shift+/", "切换块注释")),
            Card("文本操作",
                Shortcut("Ctrl+Shift+U", "切换大小写"),
                Shortcut("Ctrl+Shift+J", "合并行"),
                Shortcut("Ctrl+Alt+Shift+L", "格式化选中/当前语句"),
                Shortcut("Ctrl+Shift+T", "恢复关闭的查询页"),
                Shortcut("Ctrl+Tab", "下一个页签"),
                Shortcut("Ctrl+L", "转到编辑器行")));

        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
        _pages["关于"] = Page(
            "关于 DataSurf",
            "跨平台数据库工作台。",
            Card("版本",
                InfoRow("DataSurf", version),
                InfoRow("运行时", ".NET " + Environment.Version),
                InfoRow("界面", "Avalonia + FluentAvaloniaUI")),
            Card("工作目录",
                new SelectableTextBlock
                {
                    Text = folder,
                    FontSize = 12,
                    Foreground = Palette.Muted,
                    TextWrapping = TextWrapping.Wrap,
                }));
    }

    private Control BuildFooter()
    {
        var save = new Button { Content = "保存", IsDefault = true, MinWidth = 88 };
        var apply = new Button { Content = "应用", MinWidth = 88 };
        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 88 };
        apply.Click += (_, _) => Save();
        save.Click += (_, _) =>
        {
            Save();
            Close();
        };
        cancel.Click += (_, _) => Close();

        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 14, 0, 0),
            Children = { cancel, apply, save },
        };
    }

    private void FilterNavigation(string? text)
    {
        var query = (text ?? string.Empty).Trim();
        var names = query.Length == 0
            ? _pageNames
            : _pageNames.Where(name => name.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        _nav.ItemsSource = names;
        if (names.Length > 0)
        {
            _nav.SelectedIndex = 0;
        }
    }

    internal void SelectPageForTest(string name)
    {
        var index = Array.IndexOf(_pageNames, name);
        if (index >= 0)
        {
            _nav.SelectedIndex = index;
        }
    }

    private void ShowPage(string name)
    {
        if (!_pages.TryGetValue(name, out var page))
        {
            return;
        }

        var (title, description) = name switch
        {
            "外观" => ("界面外观", "主题、语言和时区；切换后立即应用到当前窗口。"),
            "编辑器" => ("SQL 编辑器", "编辑器的字号、行号和输入检查。检查只做结构提示，不会替代服务器执行。"),
            "数据" => ("数据与连接", "查询行数、连接与命令超时，以及配置和凭据的落盘位置。"),
            "数据源" => ("数据源", "已保存的连接。编辑会打开连接对话框，保存后回到对象树。"),
            "网格与导出" => ("网格与导出", "结果网格的密度和默认导出格式；新开的结果页立即使用这些值。"),
            "快捷键" => ("快捷键", "常用操作在编辑器里的键位。"),
            _ => ("关于 DataSurf", "跨平台数据库工作台。"),
        };
        _pageTitle.Text = title;
        _pageDescription.Text = description;
        _pageHost.Content = page;
    }

    private static Control Page(string title, string description, params Control[] cards)
    {
        var panel = new StackPanel { Spacing = 14 };
        foreach (var card in cards)
        {
            panel.Children.Add(card);
        }

        return panel;
    }

    private static Border Card(string title, params Control[] rows)
    {
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
        });
        foreach (var row in rows)
        {
            panel.Children.Add(row);
        }

        return new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(14, 12),
            Child = panel,
        };
    }

    private static Control Row(string label, Control field, Control? hint = null)
    {
        var left = new StackPanel
        {
            Spacing = 3,
            Width = 170,
            VerticalAlignment = VerticalAlignment.Top,
            Children =
            {
                new TextBlock { Text = label, FontSize = 12, Foreground = Palette.Muted },
            },
        };
        if (hint is not null)
        {
            left.Children.Add(hint);
        }

        var grid = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("180,*"),
            Children = { left, field },
        };
        Avalonia.Controls.Grid.SetColumn(field, 1);
        return grid;
    }

    private static Control Shortcut(string keys, string action)
    {
        var grid = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("190,*"),
            Children =
            {
                new SelectableTextBlock
                {
                    Text = keys,
                    FontFamily = FontFamily.Parse(Palette.MonoFont),
                    FontSize = 12,
                    Foreground = Palette.Text,
                },
                new TextBlock
                {
                    Text = action,
                    FontSize = 12,
                    Foreground = Palette.Muted,
                },
            },
        };
        Avalonia.Controls.Grid.SetColumn((Control)grid.Children[1], 1);
        return grid;
    }

    private static Control InfoRow(string label, string value)
    {
        var grid = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("180,*"),
            Children =
            {
                new TextBlock { Text = label, FontSize = 12, Foreground = Palette.Muted },
                new SelectableTextBlock { Text = value, FontSize = 12, Foreground = Palette.Text },
            },
        };
        Avalonia.Controls.Grid.SetColumn((Control)grid.Children[1], 1);
        return grid;
    }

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
        _settings.TimeZone = TimeZoneCatalog.Value(_timeZone.SelectedIndex);
        _settings.Keymap = _keymap.SelectedIndex switch { 1 => "idea", 2 => "vscode", _ => "default" };
        _settings.GridRowHeight = _gridRowHeight.SelectedIndex switch { 0 => 24, 2 => 32, 3 => 36, _ => 28 };
        _settings.GridFontSize = 11 + Math.Clamp(_gridFontSize.SelectedIndex, 0, 3);
        _settings.ExportFormat = _exportFormat.SelectedIndex switch
        {
            1 => "xlsx",
            2 => "json",
            3 => "insert",
            _ => "csv",
        };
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
        Width = 190,
        HorizontalAlignment = HorizontalAlignment.Left,
    };
}
