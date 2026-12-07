using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Actions;
using DataSurf.Core.Connections;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Settings;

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
    private bool _buildingPage;
    private Button _applyButton = null!;
    private Button _resetButton = null!;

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

        Title = Ui.T("Settings");
        Width = 920;
        Height = 660;
        MinWidth = 760;
        MinHeight = 520;
        Background = Palette.Background;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.None };
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var footer = BuildFooter();
        var right = new DockPanel { Margin = new Thickness(24, 16, 24, 16) };
        DockPanel.SetDock(footer, Dock.Bottom);
        right.Children.Add(footer);
        right.Children.Add(new ScrollViewer
        {
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Content = new StackPanel
            {
                Spacing = 8,
                Children = { _pageTitle, _pageDescription, _pageHost },
            },
        });

        var leftTitle = new TextBlock
        {
            Text = Ui.T("Settings"),
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
            Margin = new Thickness(16, 16, 16, 8),
        };
        _navSearch.PlaceholderText = Ui.T("Search Settings");
        _navSearch.FontSize = 12;
        _navSearch.Height = 28;
        _navSearch.Margin = new Thickness(16, 0, 16, 8);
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
            ColumnDefinitions = new ColumnDefinitions("240,*"),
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
        _resetButton = new Button { Content = Ui.T("Reset to Default"), MinWidth = 104, Height = 32 };
        _resetButton.Click += OnResetClick;

        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 88, Height = 32 };
        _applyButton = new Button { Content = "Apply", MinWidth = 88, Height = 32, IsEnabled = false };
        var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 88, Height = 32 };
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

        var leftBar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Left,
            Children = { _resetButton },
        };
        var rightBar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { cancel, _applyButton, ok },
        };

        return new Avalonia.Controls.Grid
        {
            Margin = new Thickness(0, 16, 0, 0),
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Children = { leftBar, rightBar },
        };
    }

    /// <summary>把草稿写回既有偏好存储；策略锁定项由策略再盖一次。</summary>
    private void CommitDraft()
    {
        Draft.ApplyTo(_settings, _draft);
        PolicySettings.Load(_dataFolder).Apply(_settings);
        DataSurf.Core.Diagnostics.Log.SetLevel(_settings.LogLevel);
        LocalizationService.Instance.Apply(_settings.Language);
        _settings.Save();
        ThemeManager.Apply(_settings);
        _apply();
        ClearMarkers();
    }

    /// <summary>Cancel 时把即时预览过的主题还原到开窗前的口径。</summary>
    private void RevertTheme() => ThemeManager.Apply(_themeBackup.Dark);

    private void MarkDirty()
    {
        _dirty = true;
        _applyButton.IsEnabled = true;
    }

    private void MarkEntryChanged(SettingEntry entry)
    {
        if (_buildingPage)
        {
            return;
        }

        entry.Changed = true;
        if (entry.MarkerBar is not null)
        {
            entry.MarkerBar.IsVisible = true;
        }

        MarkDirty();
    }

    private void ClearMarkers()
    {
        _dirty = false;
        _applyButton.IsEnabled = false;
        foreach (var entry in _entries)
        {
            entry.Changed = false;
            if (entry.MarkerBar is not null)
            {
                entry.MarkerBar.IsVisible = false;
            }
        }
    }

    private void BuildPages()
    {
        foreach (var page in Pages)
        {
            _pages[page.Key] = BuildPage(page.Key);
        }
    }

    private Control BuildPage(string key)
    {
        _buildingPage = true;
        try
        {
            return key switch
            {
                EditorPageKey => BuildEditorPage(),
                DataSourcesPageKey => BuildDataSourcesPage(),
                SqlExecutionPageKey => BuildSqlExecutionPage(),
                GridExportPageKey => BuildGridExportPage(),
                KeymapPageKey => BuildKeymapPage(),
                DiagnosticsPageKey => BuildDiagnosticsPage(),
                _ => BuildAppearancePage(),
            };
        }
        finally
        {
            _buildingPage = false;
        }
    }

    private void ShowPage(string name)
    {
        if (!_pages.TryGetValue(name, out var page))
        {
            return;
        }

        _currentPage = name;
        var catalog = Pages.FirstOrDefault(item => item.Key == name);
        _pageTitle.Text = catalog is null ? name : Ui.T(catalog.Title);
        _pageDescription.Text = catalog is null ? string.Empty : Ui.T(catalog.Description);
        _pageHost.Content = page;
        HighlightMatches();
    }

    private async void OnResetClick(object? sender, RoutedEventArgs e)
    {
        var confirmed = await ConfirmWindow.ShowAsync(
            this,
            Ui.T("Reset to Default"),
            Ui.T("Reset Default Question"),
            _pageTitle.Text ?? string.Empty,
            Ui.T("Reset Default Note"),
            Ui.T("Reset to Default"));
        if (confirmed)
        {
            ResetCurrentPage();
        }
    }

    /// <summary>当前页恢复默认：草稿对应字段回到出厂值，重建该页控件并标记未保存。</summary>
    private void ResetCurrentPage()
    {
        RestorePageDefaults(_currentPage);
        _entries.RemoveAll(entry => entry.PageKey == _currentPage);
        _pages[_currentPage] = BuildPage(_currentPage);
        ShowPage(_currentPage);
        MarkDirty();
    }

    private void RestorePageDefaults(string pageKey) => RestorePageDefaults(_draft, pageKey);

    /// <summary>把指定页草稿字段恢复为出厂默认；纯数据映射，不触碰界面控件，便于离屏单测。</summary>
    internal static void RestorePageDefaults(Draft draft, string pageKey)
    {
        var defaults = new Draft();
        switch (pageKey)
        {
            case AppearancePageKey:
                draft.ThemeMode = defaults.ThemeMode;
                draft.WindowMaterial = defaults.WindowMaterial;
                draft.UiFontSize = defaults.UiFontSize;
                draft.ToolWindowFont = defaults.ToolWindowFont;
                draft.GridRowHeight = defaults.GridRowHeight;
                draft.Language = defaults.Language;
                break;
            case EditorPageKey:
                CopyEditorDefaults(draft, defaults);
                break;
            case DataSourcesPageKey:
                draft.DriverDirectory = defaults.DriverDirectory;
                draft.DefaultSchema = defaults.DefaultSchema;
                draft.DefaultDialect = defaults.DefaultDialect;
                draft.SchemaSearchPath = defaults.SchemaSearchPath;
                break;
            case SqlExecutionPageKey:
                draft.DefaultRowLimit = defaults.DefaultRowLimit;
                draft.ConnectTimeoutSeconds = defaults.ConnectTimeoutSeconds;
                draft.CommandTimeoutSeconds = defaults.CommandTimeoutSeconds;
                draft.TransactionMode = defaults.TransactionMode;
                draft.ConfirmBeforeExecute = defaults.ConfirmBeforeExecute;
                break;
            case GridExportPageKey:
                CopyGridDefaults(draft, defaults);
                break;
            case KeymapPageKey:
                draft.Keymap = defaults.Keymap;
                draft.ShortcutOverrides.Clear();
                break;
            case DiagnosticsPageKey:
                draft.LogLevel = defaults.LogLevel;
                draft.RestoreSession = defaults.RestoreSession;
                draft.TimeZone = defaults.TimeZone;
                draft.LogDirectory = defaults.LogDirectory;
                draft.ExportDiagnostics = defaults.ExportDiagnostics;
                break;
        }
    }

    private static void CopyEditorDefaults(Draft draft, Draft defaults)
    {
        draft.EditorFontSize = defaults.EditorFontSize;
        draft.EditorFontFamily = defaults.EditorFontFamily;
        draft.EditorLineHeight = defaults.EditorLineHeight;
        draft.EditorLigatures = defaults.EditorLigatures;
        draft.CursorStyle = defaults.CursorStyle;
        draft.CursorBlink = defaults.CursorBlink;
        draft.FoldingEnabled = defaults.FoldingEnabled;
        draft.SmartCompletion = defaults.SmartCompletion;
        draft.SmartBrackets = defaults.SmartBrackets;
        draft.SmartQuotes = defaults.SmartQuotes;
        draft.ShowLineNumbers = defaults.ShowLineNumbers;
        draft.CheckErrors = defaults.CheckErrors;
        draft.CheckWarnings = defaults.CheckWarnings;
    }

    private static void CopyGridDefaults(Draft draft, Draft defaults)
    {
        draft.GridRowHeight = defaults.GridRowHeight;
        draft.GridFontSize = defaults.GridFontSize;
        draft.ValueEditorWrap = defaults.ValueEditorWrap;
        draft.ValueEditorMaxLines = defaults.ValueEditorMaxLines;
        draft.NullDisplay = defaults.NullDisplay;
        draft.BinaryDisplay = defaults.BinaryDisplay;
        draft.ExportFormat = defaults.ExportFormat;
        draft.ExportEncoding = defaults.ExportEncoding;
    }

    /// <summary>配置目录占位按钮：沿用既有数据目录，不新开第二套存储。</summary>
    private Button OpenFolderButton()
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
        var button = new Button
        {
            Content = Ui.T("Config Pack…"),
            MinWidth = 120,
            Height = 32,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        button.Click += (_, _) => new ConfigPackWindow(ConnectionStore.Default, CustomActionStore.Default, _dataFolder).Show(this);
        return button;
    }

    // 自检回读钩子

    internal int NodeCountForTest => _nav.ItemsSource is IReadOnlyList<SettingPage> pages ? pages.Count : 0;

    internal int LockedCountForTest => SettingLocks.Sources(_policy).Count;

    internal int SearchResultCountForTest => SettingsSearch.Matches(_entries, _searchQuery).Count;

    internal bool HasPendingChangesForTest => _dirty;

    internal string ThemeModeForTest => _draft.ThemeMode;

    internal Draft DraftForTest => _draft;

    internal UiSettings SettingsForTest => _settings;

    internal IReadOnlyList<SettingEntry> EntriesForTest => _entries;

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

    internal void ResetCurrentPageForTest() => ResetCurrentPage();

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
