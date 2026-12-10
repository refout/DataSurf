using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Connections;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Settings;

/// <summary>
/// 设置窗：DataGrip 式左树右页布局，顶部搜索过滤节点；改动先进入草稿，
/// Apply / OK 落盘并回调宿主刷新，Cancel 丢弃草稿并还原主题。
/// 外壳、导航与 Footer 留在本类型；页面装配、条目登记与当前页状态走 <see cref="SettingsWindowHost"/>。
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
    private readonly SettingsWindowHost _host;

    private readonly ListBox _nav = new();
    private readonly TextBox _navSearch = new();
    private readonly TextBlock _pageTitle = new();
    private readonly TextBlock _pageDescription = new();
    private readonly ContentControl _pageHost = new();
    private string _searchQuery = string.Empty;
    private bool _dirty;
    private Button _applyButton = null!;
    private Button _resetButton = null!;
    private Button _globalResetButton = null!;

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

        _host = new SettingsWindowHost(this, _draft, _policy, _dataFolder, BuildLegacyPage);
        _host.DirtyChanged += MarkDirty;

        BuildNavigation();
        _host.BuildAll();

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

        ShowPage(_host.CurrentKey);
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

        _globalResetButton = new Button { Content = Ui.T("Reset All Settings"), MinWidth = 116, Height = 32 };
        _globalResetButton.Click += OnGlobalResetClick;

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
            Children = { _resetButton, _globalResetButton },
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
        ProviderLimits.ResultRowLimit = ProviderLimits.ClampResultRowLimit(_settings.ResultRowLimit);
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

    private void ClearMarkers()
    {
        _dirty = false;
        _applyButton.IsEnabled = false;
        _host.ClearMarkers();
    }

    /// <summary>旧路径页面构建回调：已迁移页面由宿主直接装配，这里只接尚未迁出的页。</summary>
    private Control BuildLegacyPage(string key) => key switch
    {
        EditorPageKey => BuildEditorPage(),
        DataSourcesPageKey => BuildDataSourcesPage(),
        SqlExecutionPageKey => BuildSqlExecutionPage(),
        GridExportPageKey => BuildGridExportPage(),
        KeymapPageKey => BuildKeymapPage(),
        _ => new Panel(),
    };

    private void ShowPage(string name)
    {
        if (!_host.TryGetPage(name, out var page))
        {
            return;
        }

        _host.SetCurrentKey(name);
        var catalog = Pages.FirstOrDefault(item => item.Key == name);
        _pageTitle.Text = catalog is null ? name : Ui.T(catalog.Title);
        _pageDescription.Text = catalog is null ? string.Empty : Ui.T(catalog.Description);
        _pageHost.Content = page;
        HighlightMatches();
    }

    private async void OnResetClick(object? sender, RoutedEventArgs e)
    {
        try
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
        catch (Exception ex)
        {
            // 事件处理器不能让异常落到同步上下文；当前页标题随日志事件带上，便于定位是哪一页恢复失败
            DataSurf.Core.Diagnostics.Log.Error("settings", "reset-page " + _host.CurrentKey, ex);
        }
    }

    /// <summary>当前页恢复默认：草稿对应字段回到出厂值，重建该页控件并标记未保存。</summary>
    private void ResetCurrentPage()
    {
        RestorePageDefaults(_host.CurrentKey);
        _host.Rebuild(_host.CurrentKey);
        ShowPage(_host.CurrentKey);
        MarkDirty();
    }

    /// <summary>全局恢复默认：弹既有确认框，确认后所有设置项回出厂值并落盘。</summary>
    private async void OnGlobalResetClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            var confirmed = await ConfirmWindow.ShowAsync(
                this,
                Ui.T("Reset to Default"),
                Ui.T("Reset All Question"),
                Ui.T("Reset All Note"),
                null,
                Ui.T("Reset to Default"));
            if (confirmed)
            {
                ResetAllSettings();
            }
        }
        catch (Exception ex)
        {
            // 事件处理器不能让异常落到同步上下文；global 级别无当前页，日志只带操作名
            DataSurf.Core.Diagnostics.Log.Error("settings", "reset-all", ex);
        }
    }

    /// <summary>全局恢复默认：草稿全部字段回出厂值，落盘后重建所有页控件；不触碰连接、凭据与业务数据。</summary>
    private void ResetAllSettings()
    {
        foreach (var page in Pages)
        {
            RestorePageDefaults(_draft, page.Key);
        }

        CommitDraft();
        _host.RebuildAll();
        ShowPage(_host.CurrentKey);
        ClearMarkers();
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
                draft.ZoomPercent = defaults.ZoomPercent;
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
                draft.ResultRowLimit = defaults.ResultRowLimit;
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
        draft.EditorTabWidth = defaults.EditorTabWidth;
        draft.EditorSoftWrap = defaults.EditorSoftWrap;
        draft.EditorShowWhitespace = defaults.EditorShowWhitespace;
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
        draft.PagingControlPosition = defaults.PagingControlPosition;
        draft.DefaultPageSize = defaults.DefaultPageSize;
        draft.SortViaOrderBy = defaults.SortViaOrderBy;
        draft.NumericPrimaryKeySort = defaults.NumericPrimaryKeySort;
        draft.SortAppendModifier = defaults.SortAppendModifier;
        draft.SubmitChangesImmediately = defaults.SubmitChangesImmediately;
        draft.AllowEditJoinQueries = defaults.AllowEditJoinQueries;
        draft.ShowDmlPreviewBeforeJoinCommit = defaults.ShowDmlPreviewBeforeJoinCommit;
        draft.OpenSecureLinks = defaults.OpenSecureLinks;
        draft.OpenHttpLinks = defaults.OpenHttpLinks;
        draft.OpenLocalFileLinks = defaults.OpenLocalFileLinks;
        draft.AssumeHttpWhenProtocolMissing = defaults.AssumeHttpWhenProtocolMissing;
        draft.DateTimeFormat = defaults.DateTimeFormat;
        draft.DateTimeWithZoneFormat = defaults.DateTimeWithZoneFormat;
        draft.TimeFormat = defaults.TimeFormat;
        draft.TimeWithZoneFormat = defaults.TimeWithZoneFormat;
        draft.DateFormat = defaults.DateFormat;
        draft.TimeZoneFormat = defaults.TimeZoneFormat;
        draft.ExportFormat = defaults.ExportFormat;
        draft.ExportEncoding = defaults.ExportEncoding;
        draft.FilterHistorySize = defaults.FilterHistorySize;
    }

    /// <summary>开窗前的主题口径，Cancel 时还原用。</summary>
    private readonly record struct ThemeBackup(bool Dark)
    {
        public static ThemeBackup Capture(UiSettings settings) => new(ThemeManager.ResolveDark(settings));
    }
}
