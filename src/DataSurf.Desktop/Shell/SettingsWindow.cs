using System.Diagnostics;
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
/// 设置窗：DataGrip 式左树右页布局，顶部搜索过滤节点；改动先进入草稿，
/// Apply / OK 落盘并回调宿主刷新，Cancel 丢弃草稿并还原主题。
/// </summary>
internal sealed partial class SettingsWindow : Window
{
    private readonly UiSettings _settings;
    private readonly Action _apply;
    private readonly IReadOnlyList<SavedConnection> _connections;
    private readonly Action<SavedConnection>? _editConnection;
    private readonly Action? _addConnection;
    private readonly PolicySettings _policy;
    private readonly string _dataFolder;
    private readonly Draft _draft;
    private readonly ThemeBackup _themeBackup;

    private readonly ListBox _nav = new();
    private readonly TextBox _navSearch = new();
    private readonly TextBlock _pageTitle = new();
    private readonly TextBlock _pageDescription = new();
    private readonly ContentControl _pageHost = new();
    private readonly Dictionary<string, Control> _pages = new(StringComparer.Ordinal);
    private readonly List<SettingEntry> _entries = new();
    private string _currentPage = AppearancePageKey;
    private string _searchQuery = string.Empty;
    private bool _dirty;
    private Button _applyButton = null!;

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
        _dataFolder = ConnectionStore.DefaultDirectory();
        _policy = PolicySettings.Load(_dataFolder);
        _draft = Draft.Capture(settings);
        _themeBackup = ThemeBackup.Capture(settings);

        BuildNavigation();
        BuildPages();

        Title = "设置";
        Width = 920;
        Height = 660;
        MinWidth = 760;
        MinHeight = 520;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var footer = BuildFooter();
        var right = new DockPanel { Margin = new Thickness(24, 18, 20, 12) };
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
        _navSearch.PlaceholderText = "搜索设置";
        _navSearch.FontSize = 12;
        _navSearch.Height = 28;
        _navSearch.Margin = new Thickness(12, 0, 12, 8);
        _navSearch.TextChanged += (_, _) => ApplySearch(_navSearch.Text);

        var left = new DockPanel
        {
            Background = Palette.SurfaceAlt,
            Children = { leftTitle, _navSearch, _nav },
        };
        DockPanel.SetDock(leftTitle, Dock.Top);
        DockPanel.SetDock(_navSearch, Dock.Top);

        _pageTitle.FontSize = 18;
        _pageTitle.FontWeight = FontWeight.SemiBold;
        _pageTitle.Foreground = Palette.TextStrong;
        _pageDescription.FontSize = 12;
        _pageDescription.Foreground = Palette.Muted;
        _pageDescription.TextWrapping = TextWrapping.Wrap;
        _pageHost.Margin = new Thickness(0, 16, 0, 0);

        var root = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("208,*"),
            Children = { left, right },
        };
        Avalonia.Controls.Grid.SetColumn(right, 1);
        Content = root;

        ShowPage(_currentPage);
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

    private Control BuildFooter()
    {
        var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 88 };
        _applyButton = new Button { Content = "Apply", MinWidth = 88, IsEnabled = false };
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 88 };
        ok.Click += (_, _) =>
        {
            CommitDraft();
            Close();
        };
        _applyButton.Click += (_, _) => CommitDraft();
        cancel.Click += (_, _) =>
        {
            RevertTheme();
            Close();
        };

        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 14, 0, 0),
            Children = { cancel, _applyButton, ok },
        };
    }

    /// <summary>把草稿写回既有偏好存储；策略锁定项由策略再盖一次。</summary>
    private void CommitDraft()
    {
        Draft.ApplyTo(_settings, _draft);
        PolicySettings.Load(_dataFolder).Apply(_settings);
        DataSurf.Core.Diagnostics.Log.SetLevel(_settings.LogLevel);
        _settings.Save();
        ThemeManager.Apply(_settings);
        _apply();
        _dirty = false;
        _applyButton.IsEnabled = false;
    }

    /// <summary>Cancel 时把即时预览过的主题还原到开窗前的口径。</summary>
    private void RevertTheme() => ThemeManager.Apply(_themeBackup.Dark);

    private void MarkDirty()
    {
        _dirty = true;
        _applyButton.IsEnabled = true;
    }

    private void BuildPages()
    {
        _pages[AppearancePageKey] = BuildAppearancePage();
        _pages[EditorPageKey] = BuildEditorPage();
        _pages[DataSourcesPageKey] = BuildDataSourcesPage();
        _pages[SqlExecutionPageKey] = BuildSqlExecutionPage();
        _pages[GridExportPageKey] = BuildGridExportPage();
        _pages[KeymapPageKey] = BuildKeymapPage();
        _pages[DiagnosticsPageKey] = BuildDiagnosticsPage();
    }

    private void ShowPage(string name)
    {
        if (!_pages.TryGetValue(name, out var page))
        {
            return;
        }

        _currentPage = name;
        var catalog = Pages.FirstOrDefault(item => item.Key == name);
        _pageTitle.Text = catalog?.Title ?? name;
        _pageDescription.Text = catalog?.Description ?? string.Empty;
        _pageHost.Content = page;
        HighlightMatches();
    }

    private static ComboBox Choice(string[] items, int selected) => new()
    {
        ItemsSource = items,
        SelectedIndex = Math.Clamp(selected, 0, Math.Max(0, items.Length - 1)),
        Width = 190,
        HorizontalAlignment = HorizontalAlignment.Left,
    };

    private static CheckBox Check(string label, bool isChecked) => new()
    {
        Content = label,
        IsChecked = isChecked,
        HorizontalAlignment = HorizontalAlignment.Left,
    };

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

    private static Control Page(params Control[] cards)
    {
        var panel = new StackPanel { Spacing = 14 };
        foreach (var card in cards)
        {
            panel.Children.Add(card);
        }

        return panel;
    }

    private Border RegisterRow(
        string pageKey,
        string label,
        Control field,
        string? lockKey,
        string[] keywords,
        string? hint = null)
    {
        var left = new StackPanel { Spacing = 3, Width = 170, VerticalAlignment = VerticalAlignment.Top };
        left.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = Palette.Muted });
        if (hint is not null)
        {
            left.Children.Add(new TextBlock
            {
                Text = hint,
                FontSize = 11,
                Foreground = Palette.Faint,
                TextWrapping = TextWrapping.Wrap,
            });
        }

        var fieldHost = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        fieldHost.Children.Add(field);

        if (lockKey is not null && SettingLocks.IsLocked(_policy, lockKey))
        {
            field.IsEnabled = false;
            var source = SettingLocks.Source(_policy, lockKey)!;
            fieldHost.Children.Add(LockBadge(source, _policy.Value(lockKey)));
            ToolTip.SetTip(field, "已被" + source + "锁定：" + _policy.Value(lockKey));
        }

        var grid = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("180,*"),
            Children = { left, fieldHost },
        };
        Avalonia.Controls.Grid.SetColumn(fieldHost, 1);
        var container = new Border { Padding = new Thickness(0, 2), Child = grid };
        _entries.Add(new SettingEntry(pageKey, label, keywords, container, field));
        return container;
    }

    /// <summary>复选框自身带文案，搜索注册时用它的 Content 作为标签。</summary>
    private void RegisterCheck(string pageKey, CheckBox box, string[] keywords)
    {
        _entries.Add(new SettingEntry(pageKey, box.Content?.ToString() ?? string.Empty, keywords, box, box));
    }

    private static Border LockBadge(string source, string? value)
    {
        var badge = new Border
        {
            Padding = new Thickness(6, 1),
            CornerRadius = new CornerRadius(3),
            Background = Palette.AccentSoft,
            Child = new TextBlock
            {
                Text = source,
                FontSize = 10,
                Foreground = Palette.Accent,
            },
        };
        ToolTip.SetTip(badge, value);
        return badge;
    }

    /// <summary>配置目录占位按钮：沿用既有数据目录，不新开第二套存储。</summary>
    private Button OpenFolderButton()
    {
        var button = new Button { Content = "打开目录", VerticalAlignment = VerticalAlignment.Center };
        button.Click += (_, _) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = _dataFolder, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Console.WriteLine("OPEN_FOLDER=" + ex.Message);
            }
        };
        return button;
    }

    private Button ConfigPackButton()
    {
        var button = new Button { Content = "团队配置包…", HorizontalAlignment = HorizontalAlignment.Left };
        button.Click += (_, _) => new ConfigPackWindow(ConnectionStore.Default, CustomActionStore.Default, _dataFolder).Show(this);
        return button;
    }

    // 自检回读钩子

    internal int NodeCountForTest => _nav.ItemsSource is IReadOnlyList<SettingPage> pages ? pages.Count : 0;

    internal int LockedCountForTest => SettingLocks.Sources(_policy).Count;

    internal int SearchResultCountForTest => SettingsSearch.Matches(_entries, _searchQuery).Count;

    internal bool HasPendingChangesForTest => _dirty;

    internal string ThemeModeForTest => _draft.ThemeMode;

    internal void SelectPageForTest(string name)
    {
        var page = Pages.FirstOrDefault(item => item.Key == name);
        if (page is not null)
        {
            ShowPage(page.Key);
        }
    }

    internal void SetSearchQueryForTest(string query)
    {
        _navSearch.Text = query;
    }

    internal bool ApplyForTest()
    {
        CommitDraft();
        return _settings.LastError is null;
    }

    internal string LockSummaryForTest => SettingLocks.Describe(_policy);

    internal void SetThemeModeForTest(string mode)
    {
        _theme.SelectedIndex = mode.ToLowerInvariant() switch
        {
            "light" => 2,
            "system" => 0,
            _ => 1,
        };
    }

    internal bool IsDarkForTest => Palette.IsDark;

    /// <summary>开窗前的主题口径，Cancel 时还原用。</summary>
    private readonly record struct ThemeBackup(bool Dark)
    {
        public static ThemeBackup Capture(UiSettings settings) => new(ThemeManager.ResolveDark(settings));
    }
}
