using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.CodeCompletion;
using AvaloniaGrid = Avalonia.Controls.Grid;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Audit;
using DataSurf.Core.Catalog;
using DataSurf.Core.Connections;
using DataSurf.Core.Editing;
using DataSurf.Core.Export;
using DataSurf.Core.History;
using DataSurf.Core.Results;
using DataSurf.Core.Safety;
using DataSurf.Core.Settings;
using DataSurf.Core.Sql;
using DataSurf.Editor;
using DataSurf.Sql.Structure;
using DataSurf.Workspace;

namespace DataSurf.Desktop.Shell;
/// <summary>
/// 主窗口：左边结构树，中间编辑器，下边结果网格，底下状态栏。
/// 检查与补全都不设按钮——打字就自动检查，输入字母或点号就自动弹候选。
/// </summary>
internal sealed partial class ShellWindow : Window
{
    private readonly SessionHost _host;
    private readonly IReadOnlyList<ProviderDescriptor> _providers;
    private ExecutionPipeline _pipeline = new();
    private string? _environment;
    private readonly SqlLineColorizer _colorizer = new();
    private readonly BookmarkLineColorizer _bookmarkColorizer = new();
    private readonly BookmarkMargin _bookmarkMargin;
    private readonly Dictionary<QueryDocument, HashSet<int>> _bookmarks = new();
    private readonly Dictionary<QueryDocument, Dictionary<int, int>> _bookmarkSlots = new();
    private readonly List<(QueryDocument Doc, int Line, int Column)> _navPoints = new();
    private readonly List<(int Start, int Length)> _selectionPath = new();
    private int _navIndex = -1;
    private bool _navRestoring;
    private int _navGuardOffset = -1;
    private int _navGuardLine = -1;
    private (QueryDocument? Doc, int Offset)? _lastEdit;
    private readonly SqlDiagnosticOverlay _overlay;
    private readonly ResultGridView _grid = new();
    private readonly TextEditor _editor = new();
    private Border? _findBar;
    private Control? _findReplaceRow;
    private TextBox _findBox = new();
    private TextBox _replaceBox = new();
    private TextBlock _findStatus = new();
    private CheckBox _findCase = new();
    private CheckBox _findRegex = new();
    private CheckBox _findWhole = new();
    private readonly List<(int Start, int Length)> _findMatches = new();
    private int _findIndex = -1;
    private readonly TextBlock _status = new();
    private readonly TextBlock _envBadge = new();
    private readonly TextBlock _infoLabel = new();
    private readonly TextBlock _resultSummary = new();
    private readonly TextBlock _resultFlags = new();
    private string _resultBaseSummary = string.Empty;
    private int _querySortIndex = -1;
    private bool _querySortDesc;
    private readonly DockTabStrip _resultTabs = new();
    private readonly DockTabStrip _docTabs = new();

    /// <summary>当前连接名，树的隐藏模式按它分组存。</summary>
    private string _connectionName = "默认连接";

    /// <summary>本次连接的会话号与开始时间，审计摘要用。</summary>
    private string _sessionId = string.Empty;
    private DateTimeOffset _sessionStarted = DateTimeOffset.Now;

    private IReadOnlyList<string> _hiddenSchemas = Array.Empty<string>();

    /// <summary>“搜索全部模式”之后补进来的候选，换连接时清空。</summary>
    private readonly List<SearchEntry> _extraSearchEntries = new();

    /// <summary>意图通道的桌面端监听器与正在排队的草稿。</summary>
    private IntentChannel.Server? _intentServer;
    private ApprovalChannel.Server? _approvalServer;
    private readonly List<(string Title, string Sql, string Source)> _queuedDrafts = new();
    private readonly Dictionary<string, (DateTime At, int Count)> _intentThrottle = new(StringComparer.OrdinalIgnoreCase);
    private readonly Border _toast = new();
    private readonly TextBlock _toastText = new();
    private IDisposable? _toastTimer;
    private readonly Panel _docHost = new();
    private AvaloniaGrid? _workGrid;
    private readonly List<TableDocument> _tableDocs = new();

    /// <summary>页签顺序：元素是 QueryDocument 或 TableDocument。查询页共用同一个编辑器，切换时换文本。</summary>
    private readonly List<object> _docOrder = new();
    private readonly List<QueryDocument> _queryDocs = new();
    private readonly List<QueryDocument> _closedDocuments = new();
    private QueryDocument? _activeQuery;

    /// <summary>一个查询页：自己的文本与文件状态，切走时存回来。</summary>
    private sealed class QueryDocument
    {
        public string Title { get; set; } = "查询";

        /// <summary>固定页签：批量关闭时跳过。</summary>
        public bool Pinned { get; set; }

        public string Text { get; set; } = string.Empty;

        public string? FilePath { get; set; }

        public string SavedText { get; set; } = string.Empty;

        public DateTime FileStamp { get; set; }

        public TextBlock? HeaderText { get; set; }

        /// <summary>本页关掉过的提示（按“等级 + 词”记），切走再切回来仍然关着。</summary>
        public HashSet<string> DismissedHints { get; } = new(StringComparer.OrdinalIgnoreCase);
    }
    private Control? _queryDoc;
    private Control? _emptyDoc;
    private Control? _resultPanel;
    private Control? _resultBody;
    private GridSplitter? _resultSplitter;
    private bool _resultCollapsed;
    private bool _aggregateEnabled;
    private Button? _aggregateButton;
    private readonly StackPanel _resultSetStrip = new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 2,
        Margin = new Thickness(6, 0),
    };
    private Border? _resultSetStripHost;
    private readonly List<(string Label, QueryResult Result)> _scriptResults = new();
    private readonly Dictionary<int, int> _scriptSelections = new();
    private int _activeScriptResult = -1;
    private double _resultHeight = 320;
    private Button? _resultCollapseButton;
    private readonly TextBlock _breadcrumb = new();
    private readonly TextBlock _databaseLabel = new();
    private readonly Button _databaseChip;
    private readonly TextBlock _windowDatabaseLabel = new();
    private Button? _windowDatabaseChip;
    private IReadOnlyList<string> _databaseNames = Array.Empty<string>();
    private IReadOnlyList<string> _schemaNames = Array.Empty<string>();
    private bool _databaseListLoaded;
    private string _currentSchema = "public";
    private Button? _menuButton;
    private readonly TextBlock _tabTitle = new();

    /// <summary>查询页签前的数据源图标，连上哪个库就换哪个品牌标。</summary>
    private readonly ContentControl _tabBrand = new()
    {
        Content = Icons.View("database", 13),
        VerticalAlignment = VerticalAlignment.Center,
    };
    private readonly SelectableTextBlock _outputLog = new();
    private readonly PlanView _planView = new() { IsVisible = false };
    private readonly ScrollViewer _outputScroll = new()
    {
        HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        Background = Palette.Background,
    };
    // 只读开关：状态栏右侧的锁形 ToggleButton。
    private readonly ToggleButton _readOnly = new()
    {
        Classes = { "statusIcon" },
        Content = Icons.View("lock", Tokens.Icon - 1),
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(6, 0, 0, 0),
    };
    private readonly Button _txButton = new();
    private readonly Button _commitButton = new();
    private readonly Button _rollbackButton = new();
    private readonly MenuItem _beginTxItem = new();
    private readonly MenuItem _commitTxItem = new();
    private readonly MenuItem _rollbackTxItem = new();
    private readonly Avalonia.Controls.Shapes.Ellipse _statusDot = new();
    private readonly SchemaTree _tree;
    private readonly ObjectPanel _objectPanel = new();
    private readonly MenuItem _showObjectDetail = new();
    private readonly MenuItem _showHistory = new();
    private readonly MenuItem _showAudit = new();
    private readonly SearchPalette _search = new();
    private readonly QuickDocPanel _quickDoc = new();
    private readonly FileHistoryStore _fileHistory = FileHistoryStore.CreateDefault();
    private readonly UiSettings _settings;
    private string _diagramContainer = "public";
    private DiagramWindow? _diagramWindow;
    private readonly MenuItem _themeItem = new();
    private FileHistoryWindow? _historyWindow;
    private readonly OutlinePanel _outline;
    private string? _filePath;
    private string _savedText = string.Empty;

    /// <summary>空白工作区的示例语句；恢复日志只在这段示例还没被改过时才询问。</summary>
    private const string DefaultQueryText = "select id, name, status, is_active, created_at from users order by id;";

    /// <summary>大纲节流：停手 300 毫秒再重建，敲字时不做无谓的切分。</summary>
    private readonly Avalonia.Threading.DispatcherTimer _outlineTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };

    /// <summary>每 2 秒把活动查询页写进恢复日志，异常退出后还能捞回来。</summary>
    private readonly Avalonia.Threading.DispatcherTimer _recoveryTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private DateTime _fileStamp;
    private readonly MenuItem _showOutline = new();
    private readonly QueryHistoryStore _history = QueryHistoryStore.Default;
    private readonly HistoryPanel _historyPanel;
    private readonly AuditPanel _auditPanel;
    private readonly TextBlock _editSummary = new();
    private readonly Button _commitEditsButton = new();
    private readonly Button _revertEditsButton = new();
    private IReadOnlyList<ColumnInfo> _tableColumns = Array.Empty<ColumnInfo>();
    private string _targetSchema = string.Empty;
    private string _targetTable = string.Empty;
    private string _lastSql = string.Empty;
    private string _lastGridFind = string.Empty;
    private bool _pagingCanPage;
    private string? _pagingReason;
    private string _pagingOriginalSql = string.Empty;
    private string? _pagingLastPageSql;
    private bool _pagingEnded;
    private ParameterPlan? _pagingPlan;
    private QueryHistoryBrowser? _historyBrowser;
    private readonly DispatcherTimer _checkTimer;

    private IDbSession? _session;
    private ConnectionProfile? _profile;

    /// <summary>树里已经展开过的连接，各自保留自己的会话，切换时不互相折叠。</summary>
    private readonly Dictionary<string, IDbSession> _openSessions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ConnectionProfile> _openProfiles = new(StringComparer.OrdinalIgnoreCase);
    private DataSurf.Core.Tunneling.TunneledSession? _tunneled;
    private readonly Button _reconnect = new();

    /// <summary>自检取当前会话用，界面本身不读这个属性。</summary>
    internal IDbSession? SessionForDebug => _session;

    internal ResultGridView CurrentGridForTest => ActiveGrid;

    internal bool HasQueryForDebug => _activeQuery is not null;
    internal Window? DebugConnectionDialog { get; private set; }
    private SchemaSnapshot _schema = SchemaSnapshot.Empty;
    private CancellationTokenSource? _execution;
    private bool _commandTimedOut;
    private CompletionWindow? _completion;
    private bool _busy;
    private bool _suppressAutoComplete;
    private bool _showingOutput;

    public ShellWindow(SessionHost host, UiSettings? settings = null)
    {
        _host = host;
        _settings = settings ?? UiSettings.CreateDefault();
        _bookmarkMargin = new BookmarkMargin(() => ActiveBookmarkLines().ToArray());

        // 网格密度与时区在网格创建前落到静态口径，改完设置新开的结果页立即生效
        ResultGridView.RowHeight = _settings.GridRowHeight;
        ResultGridView.CellFontSize = _settings.GridFontSize;
        ResultGridView.DisplayTimeZone = ResolveTimeZone(_settings.TimeZone);
        ResultGridView.DefaultExportFormat = _settings.ExportFormat;
        _providers = host.Providers;
        _databaseChip = BuildDatabaseChip();
        _tree = new SchemaTree(
            message => SetStatus(message),
            OpenTable,
            ShowDefinition,
            GenerateSelect,
            reference => _ = ShowImportAsync(reference),
            reference => _ = ShowSchemaEditorAsync(reference),
            (action, reference) => _ = RunActionAsync(action, reference),
            ReloadTreeAsync,
            ConnectSavedAsync,
            DisconnectAsync,
            () => _profile is null ? string.Empty : DatabaseName(_profile),
            InsertTextAtCaret,
            EditConnectionAsync,
            ChooseSchemasAsync,
            RenameContainerAsync,
            DropContainerAsync,
            RenameObjectAsync,
            DropObjectAsync,
            schema => CreateTableInteractiveAsync(schema),
            CreateDatabaseInteractiveAsync,
            ModifyDatabaseInteractiveAsync,
            schema => CreateViewInteractiveAsync(schema),
            ModifyViewInteractiveAsync,
            schema => CreateSequenceInteractiveAsync(schema),
            ModifySequenceInteractiveAsync,
            CreateRoutineInteractiveAsync,
            ModifyRoutineInteractiveAsync,
            CreateSchemaInteractiveAsync,
            ModifySchemaInteractiveAsync,
            CreateTriggerInteractiveAsync,
            ModifyTriggerInteractiveAsync,
            DropTriggerInteractiveAsync,
            CreateTypeInteractiveAsync,
            ModifyTypeInteractiveAsync,
            DropTypeInteractiveAsync,
            ShowRoleManagerAsync,
            openDdlInConsole: OpenDdlInTab);
        _tree.View.SelectionChanged += (_, _) => OnTreeSelectionChanged();
        _objectPanel.Closed += () => _showObjectDetail.IsChecked = false;
        _historyPanel = new HistoryPanel(_history, OpenHistoryEntry);
        _historyPanel.Closed += () => _showHistory.IsChecked = false;
        _auditPanel = new AuditPanel(AuditStore.Default, ExportAuditAsync);
        _auditPanel.Closed += () => _showAudit.IsChecked = false;
        _search.Activated += entry => entry.Run();
        _switcher.Activated += item => item.Activate();
        _outline = new OutlinePanel(JumpToStatement);
        _outline.Closed += () => _showOutline.IsChecked = false;
        _quickDoc.DefinitionRequested += (schema, table) => _ = ShowObjectDetailAsync(schema, table);
        _objectPanel.OpenDdlRequested += OpenDdlInTab;
        _quickDoc.ReferenceRequested += (schema, table, column) => _ = OpenTableDocumentAsync(schema, table);
        _quickDoc.CopyRequested += text => _ = CopyQualifiedNameAsync(text);

        Title = "DataSurf";
        Icon = LoadAppIcon();
        Width = 1440;
        Height = 900;
        MinWidth = 1000;
        MinHeight = 620;
        Background = Palette.Background;

        _outlineTimer.Tick += (_, _) =>
        {
            _outlineTimer.Stop();
            _outline.Update(_editor.Text ?? string.Empty);
        };

        _checkTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _checkTimer.Tick += (_, _) =>
        {
            _checkTimer.Stop();
            RunDiagnostics(silent: true);
        };

        Content = BuildLayout();
        _tree.ShowSavedConnections(SavedConnections());

        BuildToast();
        _editor.LostFocus += (_, _) => FlushQueuedDrafts();
        _editor.TextArea.LostFocus += (_, _) => FlushQueuedDrafts();

        _colorizer.Refresh(string.Empty);
        _editor.TextArea.LeftMargins.Insert(0, _bookmarkMargin);
        _editor.TextArea.TextView.LineTransformers.Add(_bookmarkColorizer);
        _editor.TextArea.TextView.LineTransformers.Add(_colorizer);
        _editor.TextArea.Caret.PositionChanged += (_, _) => TrackNavigationPoint();
        _overlay = new SqlDiagnosticOverlay(_editor);
        _editor.TextArea.TextEntered += OnTextEntered;
        _editor.Text = DefaultQueryText;
        _savedText = DefaultQueryText;

        _grid.EditsChanged += UpdateEditBar;
        _grid.StatusRequested += message => SetStatus(message);
        _grid.ExportRequested += format => _ = ExportAsync(format);
        _grid.InspectRequested += (column, value) => ShowLargeObject(column, value);
        _grid.TransposeRequested += () => GridTransposeWindow.ShowFor(_grid, this);
        _grid.EditInEditorRequested += ShowTextInEditor;
        _grid.CompareCellRequested += (column, text) => _ = CompareCurrentCellAsync(column, text);
        _grid.RenameColumnRequested += (index, current) => _ = RenameGridColumnAsync(index, current);
        _grid.GoToRowRequested += () => _ = GoToRowAsync();
        _grid.FetchNextRequested += () => _ = FetchNextBatchAsync();
        _grid.ColumnConditionRequested += index => _ = PromptColumnConditionAsync(index);
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        Opened += async (_, _) =>
        {
            StartIntentServer();
            StartApprovalServer();

            // 上次崩溃留下的转储不自动上传，只提示一声，导出与否由用户决定
            if (DataSurf.Core.Diagnostics.CrashReporter.PendingDumps() is { Count: > 0 } dumps)
            {
                ShowToast("上次运行崩溃过（" + dumps.Count + " 份转储），可在菜单导出诊断包");
            }

            if (_settings.LoadFailed)
            {
                ShowToast("偏好文件损坏，已回退默认设置");
            }

            if (Environment.GetEnvironmentVariable("DS_UI_SKIP_RECOVERY") != "1")
            {
                await RestoreRecoveryAsync();
            }
            _recoveryTimer.Tick += (_, _) => SaveRecoverySnapshot();
            _recoveryTimer.Start();
            await AutoConnectAsync();
        };
        Closing += (_, _) =>
        {
            SaveRecoverySnapshot();
            _recoveryTimer.Stop();
            _execution?.Cancel();
            WriteSessionSummary();
            _intentServer?.DisposeAsync().AsTask().Wait(TimeSpan.FromMilliseconds(300));
            _approvalServer?.DisposeAsync().AsTask().Wait(TimeSpan.FromMilliseconds(300));
        };
        Activated += async (_, _) => await CheckExternalChangeAsync();
    }

    /// <summary>窗口与任务栏图标，取自 brand/datasurf-icon.svg 栅格化的 512 图。</summary>
    private static WindowIcon LoadAppIcon()
    {
        using var stream = AssetLoader.Open(new Uri("avares://DataSurf.Desktop/Assets/appicon.png"));
        return new WindowIcon(stream);
    }

    /// <summary>窗口骨架：底部状态栏、左侧结构树、右侧对象面板，中间工作区。</summary>
    private Control BuildLayout()
    {
        var root = new DockPanel();

        var statusBar = BuildStatusBar();
        DockPanel.SetDock(statusBar, Dock.Bottom);
        root.Children.Add(statusBar);

        var mainBar = BuildMainToolbar();
        DockPanel.SetDock(mainBar, Dock.Top);
        root.Children.Add(mainBar);

        var left = BuildLeftPanel();
        DockPanel.SetDock(left, Dock.Left);
        root.Children.Add(left);

        DockPanel.SetDock(_outline, Dock.Right);
        root.Children.Add(_outline);

        DockPanel.SetDock(_historyPanel, Dock.Right);
        root.Children.Add(_historyPanel);

        DockPanel.SetDock(_auditPanel, Dock.Right);
        root.Children.Add(_auditPanel);

        DockPanel.SetDock(_objectPanel, Dock.Right);
        root.Children.Add(_objectPanel);

        root.Children.Add(BuildWorkArea());

        // 搜索面板浮在工作区之上，隐藏时不占位也不吃鼠标
        return new Avalonia.Controls.Grid { Children = { root, _search, _switcher, _quickDoc, _toast } };
    }

    /// <summary>
    /// 窗口级工具条：DataGrip 把主菜单、搜索、设置和全局动作放在标题栏下面一条。
    /// 编辑器自己的执行/事务工具条仍留在编辑页签下面，两层不混。
    /// </summary>
    private Control BuildMainToolbar()
    {
        var menu = BuildMenu();
        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
        };
        left.Children.Add(new Border { Width = 1, Height = 16, Background = Palette.Border, Margin = new Thickness(4, 0) });
        left.Children.Add(BuildWindowDatabaseChip());
        left.Children.Add(new Border { Width = 1, Height = 16, Background = Palette.Border, Margin = new Thickness(4, 0) });
        left.Children.Add(IconButton("search", "搜索对象和命令（Ctrl+K）", () =>
        {
            OpenSearch();
            return Task.CompletedTask;
        }));
        left.Children.Add(IconButton("settings", "设置", () =>
        {
            ShowSettings();
            return Task.CompletedTask;
        }));

        var barPanel = new DockPanel
        {
            Height = 34,
            Background = Palette.Toolbar,
            Margin = new Thickness(0),
        };
        DockPanel.SetDock(menu, Dock.Left);
        barPanel.Children.Add(menu);
        DockPanel.SetDock(left, Dock.Left);
        barPanel.Children.Add(left);

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
        };
        right.Children.Add(IconButton("history", "执行历史", () =>
        {
            ToggleHistoryPanel();
            return Task.CompletedTask;
        }));
        right.Children.Add(IconButton("activity", "服务器状态", () =>
        {
            var live = _session;
            if (live is null)
            {
                SetStatus("尚未连接，无法查看服务器状态");
                return Task.CompletedTask;
            }

            StatusWindow.For(live, live.Descriptor).Show(this);
            return Task.CompletedTask;
        }));
        DockPanel.SetDock(right, Dock.Right);
        barPanel.Children.Add(right);

        return new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = barPanel,
        };
    }

    /// <summary>右下角的轻提示：不抢焦点、不拦鼠标，几秒后自己消失。</summary>
    private void ShowToast(string text)
    {
        _toastText.Text = text;
        _toast.IsVisible = true;
        _toastTimer?.Dispose();
        _toastTimer = DispatcherTimer.RunOnce(() => _toast.IsVisible = false, TimeSpan.FromSeconds(5));
    }

    private void BuildToast()
    {
        _toastText.FontSize = 12;
        _toastText.Foreground = Palette.TextStrong;
        _toastText.TextWrapping = TextWrapping.Wrap;
        _toast.Child = _toastText;
        _toast.Background = Palette.SurfaceAlt;
        _toast.BorderBrush = Palette.Border;
        _toast.BorderThickness = new Thickness(1);
        _toast.CornerRadius = new CornerRadius(4);
        _toast.Padding = new Thickness(12, 8);
        _toast.MaxWidth = 380;
        _toast.Margin = new Thickness(0, 0, 20, 44);
        _toast.HorizontalAlignment = HorizontalAlignment.Right;
        _toast.VerticalAlignment = VerticalAlignment.Bottom;
        _toast.IsHitTestVisible = false;
        _toast.IsVisible = false;
    }

    /// <summary>开意图通道；界面在的时候同机上的 CLI/MCP 才能把结果送到眼前。</summary>
    internal void StartIntentServer()
    {
        _intentServer ??= new IntentChannel.Server(HandleIntentAsync);
        _intentServer.Start();
    }

    /// <summary>开审批通道：智能体的写操作要人在这里点批准。</summary>
    internal void StartApprovalServer()
    {
        _approvalServer ??= new ApprovalChannel.Server(HandleApprovalAsync);
        _approvalServer.Start();
    }

    /// <summary>把审批请求变成弹窗，结论连同来源一起写审计。</summary>
    internal async Task<ApprovalDecision> HandleApprovalAsync(ApprovalRequest request)
    {
        var approved = await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            var window = new ApprovalWindow(request, ApprovalChannel.DefaultTimeout);
            window.Show(this);
            return await window.Result;
        });

        var decision = approved
            ? ApprovalDecision.Allow("用户已批准")
            : ApprovalDecision.Deny("用户拒绝或超时");

        try
        {
            AuditStore.Default.Append(new AuditEntry(
                Guid.NewGuid().ToString("N"),
                DateTimeOffset.Now,
                "approval",
                request.Connection,
                Environment.UserName,
                _sessionId,
                request.Statement,
                0,
                0,
                approved ? "approved" : "denied",
                true,
                request.Source + " · " + decision.Reason));
        }
        catch (AuditUnavailableException)
        {
            // 审批已经给出结论，审计写不进去只影响留痕，不再倒回去改判
        }

        return decision;
    }

    /// <summary>处理一条意图：草稿开新页、聚焦定位节点、提示走侧栏轻提示。绝不自动执行。</summary>
    internal Task<string> HandleIntentAsync(AgentIntent intent)
    {
        // 通道线程不能直接碰控件，统一切回界面线程再处理
        var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        Dispatcher.UIThread.Post(async () =>
        {
            try
            {
                completion.SetResult(await HandleIntentCoreAsync(intent));
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        });
        return completion.Task;
    }

    private async Task<string> HandleIntentCoreAsync(AgentIntent intent)
    {
        var source = string.IsNullOrWhiteSpace(intent.Source) ? "agent" : intent.Source;
        if (IsThrottled(source))
        {
            return "OK 已合并";
        }

        string title;
        string sql;
        try
        {
            using var payload = System.Text.Json.JsonDocument.Parse(
                string.IsNullOrWhiteSpace(intent.Payload) ? "{}" : intent.Payload);
            var root = payload.RootElement;

            title = root.TryGetProperty("title", out var titleValue) ? titleValue.GetString() ?? "智能体草稿" : "智能体草稿";
            sql = root.TryGetProperty("sql", out var sqlValue) ? sqlValue.GetString() ?? string.Empty : string.Empty;

            switch (intent.Kind)
            {
                case IntentKinds.Tip:
                    var tip = root.TryGetProperty("text", out var tipValue)
                        ? tipValue.GetString() ?? string.Empty
                        : sql;
                    ShowToast(source + "：" + tip);
                    AppendOutput("[" + source + "] " + tip);
                    SetStatus("收到来自 " + source + " 的提示");
                    return "OK tip";

                case IntentKinds.Focus:
                    var schema = root.TryGetProperty("schema", out var schemaValue) ? schemaValue.GetString() ?? "public" : "public";
                    var table = root.TryGetProperty("table", out var tableValue) ? tableValue.GetString() ?? string.Empty : string.Empty;
                    var found = await _tree.RevealAsync(schema, table);
                    return found ? "OK focus" : "ERR 结构树里没有 " + schema + "." + table;

                case IntentKinds.Draft:
                    if ((_editor.IsFocused || _editor.TextArea.IsFocused) && !string.IsNullOrWhiteSpace(_editor.Text))
                    {
                        _queuedDrafts.Add((title, sql, source));
                        ShowToast("收到 " + source + " 的草稿，正在输入，已排到第 " + _queuedDrafts.Count + " 位");
                        return "OK queued";
                    }

                    ApplyAgentDraft(title, sql, source);
                    return "OK draft";
            }

            return "ERR 未知意图类型：" + intent.Kind;
        }
        catch (System.Text.Json.JsonException ex)
        {
            return "ERR 载荷格式错误：" + ex.Message;
        }
    }

    /// <summary>同一来源 1 秒超过 3 条就合并成一条提示，避免刷屏。</summary>
    private bool IsThrottled(string source)
    {
        var now = DateTime.UtcNow;
        if (!_intentThrottle.TryGetValue(source, out var state) || (now - state.At).TotalSeconds >= 1)
        {
            _intentThrottle[source] = (now, 1);
            return false;
        }

        var count = state.Count + 1;
        _intentThrottle[source] = (state.At, count);
        if (count == 4)
        {
            ShowToast(source + " 1 秒内发了 " + count + " 条意图，后续合并处理");
        }

        return count >= 4;
    }

    /// <summary>落到界面：新标签、来源角标、整段作为一个撤销单元、光标在末尾、不执行。</summary>
    internal void ApplyAgentDraft(string title, string sql, string source)
    {
        var index = AddQueryTab();
        var doc = _queryDocs[^1];
        doc.Title = "[" + source + "] " + title;
        if (doc.HeaderText is { } label)
        {
            label.Text = doc.Title;
        }

        _editor.Document.Replace(0, _editor.Document.TextLength, sql);
        _editor.CaretOffset = _editor.Document.TextLength;
        _editor.Focus();
        ShowDocument(index);
        _editor.CaretOffset = _editor.Document.TextLength;
        SetStatus("已收到来自 " + source + " 的草稿，未执行");
    }

    /// <summary>编辑器失焦时把排队的草稿依次落成标签。</summary>
    private void FlushQueuedDrafts()
    {
        if (_queuedDrafts.Count == 0)
        {
            return;
        }

        var queued = _queuedDrafts.ToArray();
        _queuedDrafts.Clear();
        foreach (var (title, sql, source) in queued)
        {
            ApplyAgentDraft(title, sql, source);
        }

        SetStatus("已补上排队的 " + queued.Length + " 个草稿");
    }

    /// <summary>自检用：展开全局菜单。</summary>
    internal void OpenMenuForTest()
    {
        _menuButton?.Flyout?.ShowAt(_menuButton);
        var headers = (_menuButton?.Flyout as MenuFlyout)?.Items
            .OfType<MenuItem>()
            .Select(static item => item.Header?.ToString() ?? "-");
        Console.WriteLine("MENU open=" + (_menuButton?.Flyout?.IsOpen)
            + " items=" + (_menuButton?.Flyout as MenuFlyout)?.Items.Count
            + " headers=" + string.Join("|", headers ?? Array.Empty<string>()));
    }

    /// <summary>调试用：打印关键控件的实际高度，确认是谁把高度压掉了。</summary>
    internal void LogLayout()
    {
        var tab = _docTabs.FirstButton;
        Console.WriteLine(
            $"LAYOUT tabStrip={_docTabs.Bounds.Height:F1} tabBtn={tab?.Bounds.Height:F1} tabBtnDesired={tab?.DesiredSize.Height:F1} " +
            $"tx={_txButton.Bounds.Height:F1} txDesired={_txButton.DesiredSize.Height:F1} " +
            $"menu={_menuButton?.Bounds.Height:F1} menuW={_menuButton?.Bounds.Width:F1} menuDesired={_menuButton?.DesiredSize.Height:F1}");
    }

    /// <summary>编辑器页签条：页签 + 新建查询按钮。</summary>
    private Control BuildEditorTabs()
    {
        _tabTitle.Text = "DataSurf";
        _tabTitle.FontSize = 12;
        _tabTitle.Foreground = Palette.TextStrong;
        _tabTitle.VerticalAlignment = VerticalAlignment.Center;

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                _tabBrand,
                _tabTitle,
            },
        };

        var tabs = _docTabs;
        tabs.Margin = new Thickness(6, 0, 0, 0);
        _activeQuery = new QueryDocument
        {
            Title = "查询",
            HeaderText = _tabTitle,
            Text = DefaultQueryText,
            SavedText = DefaultQueryText,
        };
        _queryDocs.Add(_activeQuery);
        _docOrder.Add(_activeQuery);
        tabs.Add(header, closable: true);
        tabs.SelectedIndex = 0;
        tabs.SelectedIndexChanged += ShowDocument;
        tabs.CloseRequested += CloseDocument;

        var newQuery = IconButton("plus", "新建查询页", () =>
        {
            AddQueryTab();
            return Task.CompletedTask;
        });

        // 加号紧跟页签
        var strip = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            Children = { tabs, newQuery },
        };

        // 页签条：底色与编辑器区分，底部一条细线；选中页签用不透明底色盖住细线，看起来和内容连成一体
        var stripHost = new DockPanel { Children = { strip } };
        DockPanel.SetDock(strip, Dock.Left);
        strip.VerticalAlignment = VerticalAlignment.Bottom;
        var hairline = new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            VerticalAlignment = VerticalAlignment.Bottom,
            IsHitTestVisible = false,
        };
        return new Panel { Background = Palette.SurfaceAlt, Children = { hairline, stripHost } };
    }

    /// <summary>编辑器工具条：执行、脚本、计划 | 格式化、历史、事务；菜单放在最右。</summary>
    private Control BuildEditorToolbar()
    {
        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
        };

        // 执行组在前，编辑组在后；菜单不属于编辑器动作，挂到最右侧
        left.Children.Add(RunButton());
        left.Children.Add(IconButton("terminal", "执行脚本，遇错中断", ExecuteScriptAsync));
        left.Children.Add(IconButton("activity", "查看当前语句的执行计划", ExplainAsync));
        left.Children.Add(Separator());
        left.Children.Add(IconButton("align", "格式化 SQL（Ctrl+Alt+L）", () =>
        {
            FormatSql();
            return Task.CompletedTask;
        }));
        left.Children.Add(IconButton("history", "本地历史（Ctrl+Shift+H）", ShowFileHistoryAsync));
        left.Children.Add(BuildActionsButton());
        left.Children.Add(BuildReconnectButton());

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
        };
        right.Children.Add(_databaseChip);
        right.Children.Add(BuildTransactionBar());

        var bar = new DockPanel
        {
            Background = Palette.Background,
            Margin = new Thickness(Tokens.Space3, 0, Tokens.Space4, 0),
            LastChildFill = false,
        };
        DockPanel.SetDock(right, Dock.Right);
        bar.Children.Add(right);
        bar.Children.Add(left);
        return bar;
    }

    /// <summary>窗口级数据库入口：DataGrip 的库名一直在左上角，不跟随编辑器页签消失。</summary>
    private Button BuildWindowDatabaseChip()
    {
        _windowDatabaseLabel.Text = "未连接";
        _windowDatabaseLabel.FontSize = 12;
        _windowDatabaseLabel.Foreground = Palette.Muted;
        _windowDatabaseLabel.VerticalAlignment = VerticalAlignment.Center;
        _windowDatabaseLabel.TextTrimming = TextTrimming.CharacterEllipsis;
        _windowDatabaseLabel.MaxWidth = 150;

        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Icons.View("database", 13, Palette.Accent),
                _windowDatabaseLabel,
                Icons.View("chevron-down", 10, Palette.Faint),
            },
        };

        var button = new Button
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Height = 28,
            MinHeight = 28,
            MinWidth = 92,
            MaxWidth = 220,
            Padding = new Thickness(8, 0, 6, 0),
            Margin = new Thickness(2, 0, 2, 0),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = content,
        };
        ToolTip.SetTip(button, "当前数据源和数据库；点击切换");
        AutomationProperties.SetName(button, "当前数据库");
        button.Click += async (_, _) => await ShowDatabasePickerAsync(button);
        _windowDatabaseChip = button;
        return button;
    }

    /// <summary>
    /// 编辑器上方的数据源/数据库选择器。DataGrip 这里不是一块静态文字：
    /// 点开能换数据源、换库、编辑连接，连未连接时也能从这里直接选一条连接。
    /// </summary>
    private Button BuildDatabaseChip()
    {
        _databaseLabel.Text = "未连接";
        _databaseLabel.FontSize = 11;
        _databaseLabel.Foreground = Palette.Muted;
        _databaseLabel.VerticalAlignment = VerticalAlignment.Center;
        _databaseLabel.TextTrimming = TextTrimming.CharacterEllipsis;

        var content = new DockPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            LastChildFill = true,
        };

        var chevron = Icons.View("chevron-down", 10, Palette.Faint);
        DockPanel.SetDock(chevron, Dock.Right);
        content.Children.Add(chevron);
        content.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Icons.View("database", 12, Palette.Faint),
                _databaseLabel,
            },
        });

        var chip = new Button
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Height = 24,
            MinHeight = 24,
            MaxWidth = 228,
            Padding = new Thickness(7, 0, 6, 0),
            Margin = new Thickness(0, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = content,
        };
        ToolTip.SetTip(chip, "选择数据源和数据库");
        AutomationProperties.SetName(chip, "数据源和数据库");
        chip.Click += async (_, _) => await ShowDatabasePickerAsync();
        return chip;
    }

    /// <summary>点数据库胶囊：先列数据源，再列当前数据源里的库；所有项都能直接落下去。</summary>
    private async Task ShowDatabasePickerAsync(Button? anchor = null)
    {
        if (_session is not null && (!_databaseListLoaded || _databaseNames.Count == 0))
        {
            await RefreshDatabaseListAsync();
        }

        var flyout = new MenuFlyout();
        var saved = SavedConnections();
        flyout.Items.Add(new MenuItem
        {
            Header = "数据源",
            IsEnabled = false,
            FontSize = 11,
            Foreground = Palette.Faint,
        });

        if (saved.Count == 0)
        {
            flyout.Items.Add(new MenuItem { Header = "还没有保存的数据源", IsEnabled = false });
        }
        else
        {
            foreach (var connection in saved)
            {
                var active = _session is not null
                             && connection.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase);
                var item = new MenuItem
                {
                    Header = new TextBlock { Text = connection.Name, FontSize = 12 },
                    Icon = active
                        ? Icons.View("check", 13, Palette.Accent)
                        : Icons.View("database", 13, Palette.Muted),
                };
                AutomationProperties.SetName(item, connection.Name);
                item.Click += async (_, _) => await ActivateDataSourceAsync(connection);
                flyout.Items.Add(item);
            }
        }

        flyout.Items.Add(new Separator());
        if (_session is null)
        {
            var connect = new MenuItem
            {
                Header = "连接数据源…",
                Icon = Icons.View("plug", 13, Palette.Muted),
            };
            connect.Click += (_, _) => _ = ShowConnectAsync();
            flyout.Items.Add(connect);
        }
        else
        {
            flyout.Items.Add(new MenuItem
            {
                Header = "数据库",
                IsEnabled = false,
                FontSize = 11,
                Foreground = Palette.Faint,
            });

            var currentDatabase = _profile is null ? string.Empty : DatabaseName(_profile);
            foreach (var database in _databaseNames)
            {
                var item = new MenuItem
                {
                    Header = new TextBlock { Text = database, FontSize = 12 },
                    Icon = database.Equals(currentDatabase, StringComparison.OrdinalIgnoreCase)
                        ? Icons.View("check", 13, Palette.Accent)
                        : Icons.View("database", 13, Palette.Faint),
                };
                AutomationProperties.SetName(item, database);
                item.Click += async (_, _) => await SwitchDatabaseAsync(database);
                flyout.Items.Add(item);
            }

            if (_databaseNames.Count == 0)
            {
                flyout.Items.Add(new MenuItem { Header = "未读到数据库列表", IsEnabled = false });
            }

            if (_schemaNames.Count > 0)
            {
                flyout.Items.Add(new Separator());
                flyout.Items.Add(new MenuItem
                {
                    Header = "当前 schema",
                    IsEnabled = false,
                    FontSize = 11,
                    Foreground = Palette.Faint,
                });
                foreach (var schema in _schemaNames)
                {
                    var item = new MenuItem
                    {
                        Header = new TextBlock { Text = schema, FontSize = 12 },
                        Icon = schema.Equals(_currentSchema, StringComparison.OrdinalIgnoreCase)
                            ? Icons.View("check", 13, Palette.Accent)
                            : Icons.View("folder", 13, Palette.Faint),
                    };
                    AutomationProperties.SetName(item, schema);
                    item.Click += async (_, _) => await SwitchSchemaAsync(schema);
                    flyout.Items.Add(item);
                }
            }
        }

        flyout.Items.Add(new Separator());
        var edit = new MenuItem
        {
            Header = "编辑当前数据源…",
            Icon = Icons.View("settings", 13, Palette.Muted),
            IsEnabled = CurrentSavedConnection() is not null,
        };
        edit.Click += async (_, _) => await EditCurrentConnectionAsync();
        flyout.Items.Add(edit);

        var schemas = new MenuItem
        {
            Header = "选择显示的 schema…",
            IsEnabled = _session is not null && CurrentSavedConnection() is not null,
        };
        schemas.Click += async (_, _) => await ChooseCurrentSchemasAsync();
        flyout.Items.Add(schemas);

        var add = new MenuItem
        {
            Header = "新建数据源…",
            Icon = Icons.View("plus", 13, Palette.Muted),
        };
        add.Click += (_, _) => _ = ShowConnectAsync();
        flyout.Items.Add(add);

        if (_session is not null)
        {
            var disconnect = new MenuItem
            {
                Header = "断开连接",
                Icon = Icons.View("unplug", 13, Palette.Muted),
            };
            disconnect.Click += async (_, _) => await DisconnectAsync();
            flyout.Items.Add(disconnect);
        }

        var target = anchor ?? _databaseChip;
        target.Flyout = flyout;
        flyout.ShowAt(target);
    }

    private async Task ActivateDataSourceAsync(SavedConnection saved)
    {
        if (_session is not null && saved.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (_openSessions.TryGetValue(saved.Name, out var openSession)
            && _openProfiles.TryGetValue(saved.Name, out var openProfile))
        {
            await ActivateTreeConnectionAsync(saved.Name, openSession, openProfile);
            return;
        }

        await ConnectSavedAsync(saved, _tree.SavedNodeForTest(saved.Name));
    }

    /// <summary>数据源切换后读库名；失败只影响下拉里的库列表，不打断当前查询。</summary>
    private async Task RefreshDatabaseListAsync()
    {
        var session = _session;
        var profile = _profile;
        if (session is null || profile is null)
        {
            _databaseNames = Array.Empty<string>();
            _schemaNames = Array.Empty<string>();
            _databaseListLoaded = false;
            return;
        }

        try
        {
            var names = await LoadDatabaseNamesAsync(session, profile);
            var containers = await session.GetContainersAsync(CancellationToken.None);
            var schemas = containers
                .Where(static container => !container.Name.StartsWith("pg_toast", StringComparison.OrdinalIgnoreCase))
                .Select(static container => container.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(static name => name.Equals("public", StringComparison.OrdinalIgnoreCase))
                .ThenBy(static name => name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (ReferenceEquals(_session, session))
            {
                _databaseNames = names;
                _schemaNames = schemas;
                _databaseListLoaded = true;
                if (schemas.Length > 0
                    && !schemas.Contains(_currentSchema, StringComparer.OrdinalIgnoreCase))
                {
                    _currentSchema = schemas[0];
                }
            }
        }
        catch (ProviderException)
        {
            _databaseNames = new[] { DatabaseName(profile) };
            _databaseListLoaded = false;
        }
        catch (Exception)
        {
            _databaseNames = new[] { DatabaseName(profile) };
            _databaseListLoaded = false;
        }
    }

    private static async Task<IReadOnlyList<string>> LoadDatabaseNamesAsync(
        IDbSession session,
        ConnectionProfile profile)
    {
        var current = DatabaseName(profile);
        var sql = profile.ProviderId.ToLowerInvariant() switch
        {
            "postgres" or "postgresql" =>
                "select datname from pg_database where datistemplate = false order by datname",
            _ => string.Empty,
        };
        if (sql.Length == 0)
        {
            return new[] { current };
        }

        var result = await session.ExecuteAsync(sql, CancellationToken.None);
        var names = result.Rows
            .Select(row => row.Length == 0 ? null : Convert.ToString(row[0]))
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return names.Length == 0 ? new[] { current } : names;
    }

    private async Task SwitchDatabaseAsync(string database)
    {
        if (_profile is null)
        {
            await ShowConnectAsync();
            return;
        }

        if (database.Equals(DatabaseName(_profile), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var changed = _profile with { ConnectionString = ReplaceDatabase(_profile, database) };
        await ConnectAsync(changed, remember: false);
    }

    /// <summary>
    /// 切当前 schema。除了改标题，PostgreSQL 还真的改会话的 search_path，
    /// 这样未写 schema 的 SQL 也会落到用户刚选的 schema，而不是继续用 public。
    /// </summary>
    private async Task SwitchSchemaAsync(string schema)
    {
        if (_session is null || _profile is null)
        {
            return;
        }

        var session = _session;
        var profile = _profile;
        _currentSchema = schema;
        if (profile.ProviderId.Equals("postgres", StringComparison.OrdinalIgnoreCase)
            || profile.ProviderId.Equals("postgresql", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var quoted = "\"" + schema.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
                await session.ExecuteAsync("set search_path to " + quoted + ", public", CancellationToken.None);
            }
            catch (ProviderException ex)
            {
                SetStatus("切换 schema 失败：" + ex.Message, error: true);
                return;
            }
        }

        try
        {
            // 结构快照跟着当前 schema 走，右下角的表/列计数和补全才知道切到了哪一层。
            var snapshot = await SchemaSnapshot.LoadAsync(session, schema, 500, CancellationToken.None);
            if (ReferenceEquals(_session, session)
                && schema.Equals(_currentSchema, StringComparison.OrdinalIgnoreCase))
            {
                _schema = snapshot;
                _infoLabel.Text = snapshot.TableCount + " 表 / " + snapshot.ColumnCount + " 列";
                RunDiagnostics(silent: true);
            }
        }
        catch (ProviderException)
        {
            // schema 已切过去；元数据读取失败不回滚 search_path，也不挡住标题更新。
        }

        var database = DatabaseName(profile);
        _breadcrumb.Text = "Database > " + _connectionName + " > " + database + " > " + schema;
        _databaseLabel.Text = database;
        UpdateDatabaseChipTip();
        SetStatus("当前 schema：" + schema);
    }

    /// <summary>把连接串里的库名换掉；不重新拼整条串，密码、TLS、代理参数都原样保留。</summary>
    private static string ReplaceDatabase(ConnectionProfile profile, string database)
    {
        if (profile.ProviderId.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
        {
            return profile.ConnectionString;
        }

        var key = profile.ProviderId.Equals("redis", StringComparison.OrdinalIgnoreCase)
            ? "defaultDatabase"
            : "Database";
        var parts = profile.ConnectionString.Split(';').ToList();
        var found = false;
        for (var i = 0; i < parts.Count; i++)
        {
            var pair = parts[i].Split('=', 2);
            if (pair.Length != 2 || !pair[0].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            parts[i] = pair[0].Trim() + "=" + database;
            found = true;
            break;
        }

        if (!found && parts.Count > 0 && !string.IsNullOrWhiteSpace(parts[^1]))
        {
            parts.Add(key + "=" + database);
        }

        return string.Join(';', parts);
    }

    private Control BuildTransactionBar()
    {
        _beginTxItem.Header = "开始事务";
        _commitTxItem.Header = "提交";
        _rollbackTxItem.Header = "回滚";
        _beginTxItem.Click += async (_, _) => await RunTransactionAsync("开启事务", static (s, t) => s.BeginAsync(t));
        _commitTxItem.Click += async (_, _) => await RunTransactionAsync("已提交", static (s, t) => s.CommitAsync(t));
        _rollbackTxItem.Click += async (_, _) => await RunTransactionAsync("已回滚", static (s, t) => s.RollbackAsync(t));

        _txButton.VerticalAlignment = VerticalAlignment.Center;
        _txButton.Height = 24;
        _txButton.MinHeight = 24;
        _txButton.Padding = new Thickness(6, 0, 6, 0);
        _txButton.FontSize = 11;
        _txButton.Background = Brushes.Transparent;
        _txButton.BorderThickness = new Thickness(0);
        _txButton.HorizontalContentAlignment = HorizontalAlignment.Center;
        _txButton.VerticalContentAlignment = VerticalAlignment.Center;
        _txButton.Flyout = new MenuFlyout { Items = { _beginTxItem, _commitTxItem, _rollbackTxItem } };
        ToolTip.SetTip(_txButton, "事务：开始、提交或回滚");

        _commitButton.Content = Icons.View("check", Tokens.Icon, Palette.Success);
        _commitButton.Classes.Add("icon");
        _commitButton.VerticalAlignment = VerticalAlignment.Center;
        ToolTip.SetTip(_commitButton, "提交当前事务");
        _commitButton.Click += async (_, _) => await RunTransactionAsync("已提交", static (s, t) => s.CommitAsync(t));

        _rollbackButton.Content = Icons.View("undo", Tokens.Icon, Palette.Muted);
        _rollbackButton.Classes.Add("icon");
        _rollbackButton.VerticalAlignment = VerticalAlignment.Center;
        ToolTip.SetTip(_rollbackButton, "回滚当前事务");
        _rollbackButton.Click += async (_, _) => await RunTransactionAsync("已回滚", static (s, t) => s.RollbackAsync(t));

        UpdateTransactionBar();
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _txButton, _commitButton, _rollbackButton },
        };
    }

    private async Task RunTransactionAsync(string done, Func<IDbSession, CancellationToken, Task> action)
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        try
        {
            await action(_session, CancellationToken.None);
            SetStatus(done);
            AppendOutput(done);
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("事务失败：" + ex.Message);
        }
        finally
        {
            UpdateTransactionBar();
        }
    }

    private void UpdateTransactionBar()
    {
        var inTransaction = _session?.InTransaction == true;
        _txButton.Content = inTransaction ? "事务：进行中" : "事务：自动";
        _txButton.IsEnabled = _session is not null;

        var enabled = _session is not null;
        _beginTxItem.IsEnabled = enabled && !inTransaction;
        _commitTxItem.IsEnabled = enabled && inTransaction;
        _rollbackTxItem.IsEnabled = enabled && inTransaction;
        _commitButton.IsEnabled = enabled && inTransaction;
        _rollbackButton.IsEnabled = enabled && inTransaction;
    }

    /// <summary>隧道断了才出现；没有未提交事务时才允许点。</summary>
    private Control BuildReconnectButton()
    {
        _reconnect.Content = Icons.View("plug", Tokens.Icon, Palette.Muted);
        _reconnect.Classes.Add("icon");
        _reconnect.VerticalAlignment = VerticalAlignment.Center;
        _reconnect.IsVisible = false;
        ToolTip.SetTip(_reconnect, "隧道已断开，重连");
        _reconnect.Click += async (_, _) => await ReconnectTunnelAsync();
        return _reconnect;
    }

    /// <summary>断线后按当前连接参数重开隧道，新连接接管旧会话引用。</summary>
    private async Task ReconnectTunnelAsync()
    {
        if (_profile is null || _tunneled is null)
        {
            return;
        }

        if (_session?.InTransaction == true)
        {
            SetStatus("存在未提交事务，不能重连；请先回滚", error: true);
            return;
        }

        SetStatus("重连中：" + _profile.Name);
        try
        {
            if (await _host.OpenAsync(_profile, CancellationToken.None) is not DataSurf.Core.Tunneling.TunneledSession fresh)
            {
                throw new ProviderException(ProviderErrorKind.Unreachable, "重连未拿到隧道会话");
            }

            await _tunneled.ReattachAsync(fresh);
            _reconnect.IsVisible = false;
            SetStatus("隧道已恢复：" + _profile.Name);
            AppendOutput("隧道已恢复，可以继续查询");
            await ReloadTreeAsync();
        }
        catch (ProviderException ex)
        {
            SetStatus("重连失败：" + ex.Message, error: true);
            AppendOutput("重连失败：" + ex.Message);
        }
        catch (Exception ex)
        {
            SetStatus("重连失败：" + ex.GetType().Name + "：" + ex.Message, error: true);
        }
    }

    /// <summary>连接级异常后判断是否值得提示重连；有事务时只报错，不给入口。</summary>
    private void OfferReconnect(Exception ex)
    {
        if (_tunneled is null || _profile is null)
        {
            return;
        }

        if (!LooksLikeDisconnect(ex))
        {
            return;
        }

        if (_session?.InTransaction == true)
        {
            SetStatus("连接中断，且存在未提交事务，无法重连：" + ex.Message, error: true);
            AppendOutput("连接中断，事务已不可用，未提供重连");
            _reconnect.IsVisible = false;
            return;
        }

        _reconnect.IsVisible = true;
        AppendOutput("隧道连接中断，点工具栏插头图标可重连");
    }

    private static bool LooksLikeDisconnect(Exception ex)
    {
        var message = ex.Message ?? string.Empty;
        if (ex is ProviderException provider && provider.Kind == ProviderErrorKind.Unreachable)
        {
            return true;
        }

        return message.Contains("connection", StringComparison.OrdinalIgnoreCase)
               || message.Contains("连接", StringComparison.Ordinal)
               || message.Contains("socket", StringComparison.OrdinalIgnoreCase)
               || message.Contains("broken pipe", StringComparison.OrdinalIgnoreCase)
               || message.Contains("已关闭", StringComparison.Ordinal);
    }

    /// <summary>
    /// DataGrip 的新版主菜单：入口是左上角的导航图标，展开后按“文件 / 编辑 / 视图 /
    /// 运行 / 数据源 / 工具 / 帮助”分组，而不是把二十多条命令平铺成一张长单。
    /// </summary>
    private Control BuildMenu()
    {
        MenuItem Group(string header, params object[] children)
        {
            var group = new MenuItem { Header = header };
            foreach (var child in children)
            {
                group.Items.Add(child);
            }

            return group;
        }

        var export = Group(
            "导出结果",
            Item("CSV…", () => ExportAsync("csv")),
            Item("Excel 工作簿…", () => ExportAsync("xlsx")),
            Item("JSON…", () => ExportAsync("json")),
            Item("INSERT 语句…", () => ExportAsync("insert")));

        var file = Group(
            "文件",
            Item("新建查询页", () =>
            {
                AddQueryTab();
                return Task.CompletedTask;
            }),
            Item("打开控制台", () => { OpenConsole(); return Task.CompletedTask; }),
            Item("新建空控制台", () => { OpenConsoleNew(); return Task.CompletedTask; }),
            Item("生成查询的新控制台", () => { OpenConsoleNewGenerate(); return Task.CompletedTask; }),
            Item("从路径打开控制台…", OpenConsoleInPathPickerAsync),
            Item("打开 SQL 文件…\tCtrl+O", OpenFileAsync),
            Item("保存\tCtrl+S", () => SaveFileAsync(saveAs: false)),
            Item("另存为…", () => SaveFileAsync(saveAs: true)),
            Item("全部保存", SaveAllAsync),
            Item("从磁盘重新载入", ReloadFileFromDiskAsync),
            new Separator(),
            Item("复制文件路径", () => { _ = CopyFilePathAsync(); return Task.CompletedTask; }),
            Item("在文件管理器中显示", () => { RevealFileInExplorer(); return Task.CompletedTask; }),
            Item("复制当前查询页", () => { DuplicateCurrentDocument(); return Task.CompletedTask; }),
            Item("从剪贴板新建查询页", () => { _ = NewQueryFromClipboardAsync(); return Task.CompletedTask; }),
            new Separator(),
            Item("本地历史…\tCtrl+Shift+H", ShowFileHistoryAsync),
            export,
            new Separator(),
            Item("恢复关闭的查询页\tCtrl+Shift+T", () => { ReopenClosedDocument(); return Task.CompletedTask; }),
            Item("下一个页签\tCtrl+Tab", () => { CycleDocument(1); return Task.CompletedTask; }),
            Item("上一个页签\tCtrl+Shift+Tab", () => { CycleDocument(-1); return Task.CompletedTask; }),
            Item("重命名当前页签…", () => RenameActiveTabAsync()),
            Item("关闭右侧页签", () => { CloseDocumentsToRight(); return Task.CompletedTask; }),
            Item("关闭左侧页签", () => { CloseDocumentsToLeft(); return Task.CompletedTask; }),
            Item("关闭未修改页签", () => { CloseUnmodifiedDocuments(); return Task.CompletedTask; }),
            Item("关闭重复页签", () => { CloseDuplicateDocuments(); return Task.CompletedTask; }),
            Item("按标题排序页签", () => { SortDocumentsByTitle(); return Task.CompletedTask; }),
            Item("页签左移", () => { MoveCurrentDocument(-1); return Task.CompletedTask; }),
            Item("页签右移", () => { MoveCurrentDocument(1); return Task.CompletedTask; }),
            Item("第一个页签", () => { GoToFirstDocument(); return Task.CompletedTask; }),
            Item("最后一个页签", () => { GoToLastDocument(); return Task.CompletedTask; }),
            Item("下一个修改页", () => { CycleModifiedDocument(1); return Task.CompletedTask; }),
            Item("上一个修改页", () => { CycleModifiedDocument(-1); return Task.CompletedTask; }),
            new MenuItem
            {
                Header = "转到页签",
                Items =
                {
                    TabNumberItem(1), TabNumberItem(2), TabNumberItem(3), TabNumberItem(4), TabNumberItem(5),
                    TabNumberItem(6), TabNumberItem(7), TabNumberItem(8), TabNumberItem(9),
                },
            },
            Item("固定 / 取消固定页签", () => { TogglePinnedDocument(); return Task.CompletedTask; }),
            Item("固定全部页签", () => { PinAllDocuments(true); return Task.CompletedTask; }),
            Item("取消固定全部页签", () => { PinAllDocuments(false); return Task.CompletedTask; }),
            Item("重命名页签…", () => { _ = RenameCurrentDocumentAsync(); return Task.CompletedTask; }),
            Item("页签移到最前", () => { MoveCurrentDocumentToEdge(last: false); return Task.CompletedTask; }),
            Item("页签移到最后", () => { MoveCurrentDocumentToEdge(last: true); return Task.CompletedTask; }),
            Item("复制页签标题", () => { _ = CopyTabTitleAsync(); return Task.CompletedTask; }),
            Item("关闭其他页", () => { CloseOtherDocuments(); return Task.CompletedTask; }),
            Item("关闭全部页", () => { CloseAllDocuments(); return Task.CompletedTask; }),
            Item("关闭当前页", () =>
            {
                if (_docOrder.Count > 0)
                {
                    CloseDocument(Math.Clamp(_docTabs.SelectedIndex, 0, _docOrder.Count - 1));
                }

                return Task.CompletedTask;
            }),
            Item("退出", () =>
            {
                Close();
                return Task.CompletedTask;
            }));

        var navigate = Group(
            "导航",
            Item("后退\tAlt+Left", () => { NavigateBack(); return Task.CompletedTask; }),
            Item("前进\tAlt+Right", () => { NavigateForward(); return Task.CompletedTask; }),
            Item("导航历史…", () => { ShowNavigationHistory(); return Task.CompletedTask; }),
            Item("清除导航历史", () => { ClearNavigationHistory(); return Task.CompletedTask; }),
            Item("上次编辑位置", () => { GoToLastEdit(); return Task.CompletedTask; }),
            new Separator(),
            Item("切换书签\tF11", () => { ToggleBookmark(); return Task.CompletedTask; }),
            Item("下一个书签\tCtrl+F11", () => { GoToAdjacentBookmark(forward: true); return Task.CompletedTask; }),
            Item("上一个书签\tCtrl+Shift+F11", () => { GoToAdjacentBookmark(forward: false); return Task.CompletedTask; }),
            Item("书签列表…", () => { ShowBookmarks(); return Task.CompletedTask; }),
            Item("清除当前页书签", () => { ClearBookmarks(); return Task.CompletedTask; }),
            BuildBookmarkSlotMenu(),
            Item("助记符书签…", () => { ShowMnemonicBookmark(); return Task.CompletedTask; }),
            Item("书签槽位列表…", () => { ShowBookmarksListView(); return Task.CompletedTask; }),
            new Separator(),
            Item("切换器…", () => { OpenSwitcher(); return Task.CompletedTask; }),
            Item("切换器下一个", () => { SwitcherForward(); return Task.CompletedTask; }),
            Item("切换器上一个", () => { SwitcherBackward(); return Task.CompletedTask; }),
            Item("下一候选分组", () => { SearchMoveToGroup(true); return Task.CompletedTask; }),
            Item("上一候选分组", () => { SearchMoveToGroup(false); return Task.CompletedTask; }),
            Item("候选下一标签页", () => { SearchCycleTab(true); return Task.CompletedTask; }),
            Item("候选上一标签页", () => { SearchCycleTab(false); return Task.CompletedTask; }),
            new Separator(),
            Item("下一条语句", () => { GoToAdjacentStatement(forward: true); return Task.CompletedTask; }),
            Item("上一条语句", () => { GoToAdjacentStatement(forward: false); return Task.CompletedTask; }),
            Item("下一个空行", () => { GoToAdjacentBlankLine(forward: true); return Task.CompletedTask; }),
            Item("上一个空行", () => { GoToAdjacentBlankLine(forward: false); return Task.CompletedTask; }),
            Item("文档第一行", () => { GoToDocumentEdge(last: false); return Task.CompletedTask; }),
            Item("文档最后一行", () => { GoToDocumentEdge(last: true); return Task.CompletedTask; }),
            new Separator(),
            Item("选中当前单词", () => { SelectCurrentWord(); return Task.CompletedTask; }),
            Item("扩大选区", () => { ExpandSelection(); return Task.CompletedTask; }),
            Item("缩小选区", () => { ShrinkSelection(); return Task.CompletedTask; }),
            Item("下一个相同单词", () => { GoToAdjacentOccurrence(forward: true); return Task.CompletedTask; }),
            Item("上一个相同单词", () => { GoToAdjacentOccurrence(forward: false); return Task.CompletedTask; }));

        var edit = Group(
            "编辑",
            Item("撤销\tCtrl+Z", () =>
            {
                _editor.Undo();
                return Task.CompletedTask;
            }),
            Item("重做\tCtrl+Y", () =>
            {
                _editor.Redo();
                return Task.CompletedTask;
            }),
            new Separator(),
            Item("剪切\tCtrl+X", () =>
            {
                _editor.Cut();
                return Task.CompletedTask;
            }),
            Item("复制\tCtrl+C", () =>
            {
                _editor.Copy();
                return Task.CompletedTask;
            }),
            Item("粘贴\tCtrl+V", () =>
            {
                _editor.Paste();
                return Task.CompletedTask;
            }),
            Item("全选\tCtrl+A", () =>
            {
                _editor.SelectAll();
                return Task.CompletedTask;
            }),
            new Separator(),
            Item("查找…\tCtrl+F", () =>
            {
                ShowFind(replace: false);
                return Task.CompletedTask;
            }),
            Item("替换…\tCtrl+H", () =>
            {
                ShowFind(replace: true);
                return Task.CompletedTask;
            }),
            Item("查找下一个\tF3", () =>
            {
                FindNext(forward: true);
                return Task.CompletedTask;
            }),
            Item("查找上一个\tShift+F3", () =>
            {
                FindNext(forward: false);
                return Task.CompletedTask;
            }),
            new Separator(),
            Item("格式化 SQL\tCtrl+Alt+L", () =>
            {
                FormatSql();
                return Task.CompletedTask;
            }),
            BuildSqlTemplateMenu(),
            BuildTextTransformMenu(),
            new MenuItem
            {
                Header = "行操作",
                Items =
                {
                    Item("复制选中或当前行\tCtrl+D", () => { DuplicateSelectionOrLine(); return Task.CompletedTask; }),
                    Item("删除当前行\tCtrl+Shift+K", () => { DeleteCurrentLine(); return Task.CompletedTask; }),
                    Item("上移当前行\tAlt+Up", () => { MoveCurrentLine(up: true); return Task.CompletedTask; }),
                    Item("下移当前行\tAlt+Down", () => { MoveCurrentLine(up: false); return Task.CompletedTask; }),
                    Item("在下方插入新行\tShift+Enter", () => { InsertLineBelow(); return Task.CompletedTask; }),
                    Item("在上方插入新行\tCtrl+Alt+Enter", () => { InsertLineAbove(); return Task.CompletedTask; }),
                    Item("删除到行尾\tCtrl+Shift+Delete", () => { DeleteToLineEnd(); return Task.CompletedTask; }),
                    new Separator(),
                    Item("切换行注释\tCtrl+/", () => { ToggleLineComment(); return Task.CompletedTask; }),
                    Item("插入当前时间", () => { InsertTimestamp(); return Task.CompletedTask; }),
                    new Separator(),
                    Item("转到行…\tCtrl+L", () => { _ = GoToEditorLineAsync(); return Task.CompletedTask; }),
                },
            },
            new MenuItem
            {
                Header = "语句",
                Items =
                {
                    Item("选中当前语句", () => { SelectCurrentStatement(); return Task.CompletedTask; }),
                    Item("复制当前语句", () => { _ = CopyCurrentStatementAsync(); return Task.CompletedTask; }),
                    Item("格式化当前语句\tCtrl+Alt+Shift+L", () => { FormatSelectionOrStatement(); return Task.CompletedTask; }),
                },
            },
            new MenuItem
            {
                Header = "文本操作",
                Items =
                {
                    Item("复制当前行\tCtrl+C（无选中）", () => { _ = CopyCurrentLineAsync(); return Task.CompletedTask; }),
                    Item("切换块注释\tCtrl+Shift+/", () => { ToggleBlockComment(); return Task.CompletedTask; }),
                    Item("切换大小写\tCtrl+Shift+U", () => { ToggleCase(); return Task.CompletedTask; }),
                    Item("合并行\tCtrl+Shift+J", () => { JoinLines(); return Task.CompletedTask; }),
                    Item("在光标处断行", () => { ConsoleSplitLine(); return Task.CompletedTask; }),
                    Item("选中内容转 JSON", () => { ShowSelectionAsJson(); return Task.CompletedTask; }),
                    Item("折叠同类行", () => { FoldLinesLikeThis(); return Task.CompletedTask; }),
                    Item("按字母排序选中行", () => { SortSelectedLines(); return Task.CompletedTask; }),
                    Item("按字母降序排序选中行", () => { SortSelectedLines(descending: true); return Task.CompletedTask; }),
                    Item("删除选中重复行", () => { RemoveDuplicateLines(); return Task.CompletedTask; }),
                    Item("删除连续重复行", () => { RemoveConsecutiveDuplicateLines(); return Task.CompletedTask; }),
                    Item("选中行末尾加逗号", () => { AppendToSelectedLines(","); return Task.CompletedTask; }),
                    Item("选中行末尾加分号", () => { AppendToSelectedLines(";"); return Task.CompletedTask; }),
                    Item("选中行转 SQL 字符串", () => { QuoteSelectedLines(); return Task.CompletedTask; }),
                    Item("转 snake_case", () => { ToSnakeCase(); return Task.CompletedTask; }),
                    Item("转 UPPER_SNAKE", () => { ToUpperSnakeCase(); return Task.CompletedTask; }),
                    Item("转 camelCase", () => { ToCamelCase(); return Task.CompletedTask; }),
                    Item("转义 SQL 单引号", () => { EscapeSqlText(); return Task.CompletedTask; }),
                    Item("还原 SQL 单引号", () => { UnescapeSqlText(); return Task.CompletedTask; }),
                    Item("清理选中行缩进", () => { TrimLeadingWhitespace(); return Task.CompletedTask; }),
                    Item("压缩连续空行", () => { CollapseBlankLines(); return Task.CompletedTask; }),
                    Item("切换 LF / CRLF", () => { ToggleLineEndings(); return Task.CompletedTask; }),
                    Item("Tab 转 4 空格", () => { TabsToSpaces(); return Task.CompletedTask; }),
                    Item("4 空格转 Tab", () => { SpacesToTabs(); return Task.CompletedTask; }),
                    Item("反转选中行", () => { ReverseSelectedLines(); return Task.CompletedTask; }),
                    Item("删除空白行", () => { DeleteBlankLines(); return Task.CompletedTask; }),
                    Item("清理行尾空白", () => { TrimTrailingWhitespace(); return Task.CompletedTask; }),
                    new Separator(),
                    Item("增加缩进\tCtrl+]", () => { IndentSelection(outdent: false); return Task.CompletedTask; }),
                    Item("减少缩进\tCtrl+[", () => { IndentSelection(outdent: true); return Task.CompletedTask; }),
                    Item("选中当前行\tAlt+L", () => { SelectCurrentLine(); return Task.CompletedTask; }),
                    Item("向上复制当前行", () => { DuplicateLineAbove(); return Task.CompletedTask; }),
                    Item("跳到匹配括号\tCtrl+Shift+M", () => { GoToMatchingBracket(); return Task.CompletedTask; }),
                },
            },
            Item("搜索…\tCtrl+K", () =>
            {
                OpenSearch();
                return Task.CompletedTask;
            }),
            Item("对象检索…\tCtrl+Alt+O", () => ObjectSearchWindow.ShowAsync(this, _session)),
            new Separator(),
            Item("设为比较基准", () =>
            {
                CaptureBaseline();
                return Task.CompletedTask;
            }),
            Item("与比较基准比较…", () =>
            {
                CompareWithBaseline();
                return Task.CompletedTask;
            }),
            Item("清除比较基准", () =>
            {
                _baselineResult = null;
                _baselineLabel = string.Empty;
                SetStatus("已清除比较基准");
                return Task.CompletedTask;
            }));

        _showObjectDetail.Header = "对象详情";
        _showObjectDetail.ToggleType = MenuItemToggleType.CheckBox;
        _showObjectDetail.IsChecked = false;
        _showObjectDetail.Click += (_, _) => ToggleObjectPanel();

        _showOutline.Header = "文件大纲";
        _showOutline.ToggleType = MenuItemToggleType.CheckBox;
        _showOutline.IsChecked = false;
        _showOutline.Click += (_, _) => ToggleOutlinePanel();

        _showHistory.Header = "执行历史";
        _showHistory.ToggleType = MenuItemToggleType.CheckBox;
        _showHistory.IsChecked = false;
        _showHistory.Click += (_, _) => ToggleHistoryPanel();

        _showAudit.Header = "审计";
        _showAudit.ToggleType = MenuItemToggleType.CheckBox;
        _showAudit.IsChecked = false;
        _showAudit.Click += (_, _) =>
        {
            if (_showAudit.IsChecked == true)
            {
                _auditPanel.ShowPanel();
            }
            else
            {
                _auditPanel.HidePanel();
            }
        };

        _themeItem.Header = "浅色模式";
        _themeItem.ToggleType = MenuItemToggleType.CheckBox;
        _themeItem.IsChecked = _settings.ThemeMode.Equals("light", StringComparison.OrdinalIgnoreCase);
        _themeItem.Click += (_, _) => ToggleTheme();

        var view = Group(
            "视图",
            _showObjectDetail,
            _showOutline,
            _showHistory,
            _showAudit,
            new Separator(),
            Item("显示结果", () =>
            {
                ShowResultTab(ResultTab.Data);
                return Task.CompletedTask;
            }),
            Item("显示输出", () =>
            {
                ShowResultTab(ResultTab.Output);
                return Task.CompletedTask;
            }),
            Item("显示执行计划", () =>
            {
                ShowResultTab(ResultTab.Plan);
                return Task.CompletedTask;
            }),
            Item("DBMS 输出面板", () => { ShowDbmsOutput(); return Task.CompletedTask; }),
            Item("清空输出", () => { ClearConsoleOutput(); return Task.CompletedTask; }),
            ShortenTabTitlesMenuItem(),
            Item("最小化 / 展开结果区", () =>
            {
                ToggleResultCollapsed();
                return Task.CompletedTask;
            }),
            new Separator(),
            _themeItem,
            Item("显示 / 隐藏行号", () => { ToggleLineNumbers(); return Task.CompletedTask; }),
            Item("高亮 / 取消当前行", () => { ToggleCurrentLineHighlight(); return Task.CompletedTask; }),
            Item("放大编辑器\tCtrl+=", () => { ZoomEditor(1); return Task.CompletedTask; }),
            Item("缩小编辑器\tCtrl+-", () => { ZoomEditor(-1); return Task.CompletedTask; }),
            Item("重置编辑器字号\tCtrl+0", () => { ResetEditorZoom(); return Task.CompletedTask; }),
            new Separator(),
            Item("当前列值分布…", () => { ShowFrequencyWindow(); return Task.CompletedTask; }),
            Item("复制值分布", () => { _ = CopyFrequencyAsync(); return Task.CompletedTask; }),
            Item("转置结果…", () => { ShowTransposeWindow(); return Task.CompletedTask; }),
            Item("复制转置 TSV", () => { _ = CopyTransposeAsync(); return Task.CompletedTask; }),
            Item("跳到下一个 NULL", () => { ActiveGrid.GoToAdjacentNull(forward: true, nonNull: false); return Task.CompletedTask; }),
            Item("跳到上一个 NULL", () => { ActiveGrid.GoToAdjacentNull(forward: false, nonNull: false); return Task.CompletedTask; }),
            Item("跳到下一个非 NULL", () => { ActiveGrid.GoToAdjacentNull(forward: true, nonNull: true); return Task.CompletedTask; }),
            Item("跳到上一个非 NULL", () => { ActiveGrid.GoToAdjacentNull(forward: false, nonNull: true); return Task.CompletedTask; }),
            Item("当前列第一个值", () => { ActiveGrid.GoToColumnEdge(last: false); return Task.CompletedTask; }),
            Item("当前列最后一个值", () => { ActiveGrid.GoToColumnEdge(last: true); return Task.CompletedTask; }),
            Item("复制当前列唯一值", () => { _ = CopyGridTextAsync(ActiveGrid.UniqueValuesText(), "已复制唯一值"); return Task.CompletedTask; }),
            Item("复制当前列非空值", () => { _ = CopyGridTextAsync(ActiveGrid.NonNullValuesText(), "已复制非空值"); return Task.CompletedTask; }),
            Item("复制当前列 NULL 行号", () => { _ = CopyGridTextAsync(ActiveGrid.NullRowNumbersText(), "已复制 NULL 行号"); return Task.CompletedTask; }),
            new Separator(),
            Item("在结果中查找…", () => { _ = FindInGridAsync(); return Task.CompletedTask; }),
            Item("查找下一个", () => { FindNextInGrid(); return Task.CompletedTask; }),
            Item("记录视图…", () => { GridRecordWindow.ShowFor(ActiveGrid, this); return Task.CompletedTask; }),
            Item("图表视图…", () => { GridChartWindow.ShowFor(ActiveGrid, this); return Task.CompletedTask; }),
            Item("转置视图…", () => { GridTransposeWindow.ShowFor(ActiveGrid, this); return Task.CompletedTask; }),
            Item("重置视图", () => { ActiveGrid.ResetView(); return Task.CompletedTask; }),
            Item("列…", () => { GridColumnsWindow.ShowFor(ActiveGrid, this); return Task.CompletedTask; }),
            Item("最大化当前单元格…", () => { ShowCurrentCell(); return Task.CompletedTask; }),
            Item("在编辑器中打开单元格…", () =>
            {
                if (ActiveGrid.TryGetCurrentCell(out var column, out var value))
                {
                    ShowTextInEditor(column, System.Convert.ToString(value) ?? "NULL");
                }

                return Task.CompletedTask;
            }),
            Item("比较当前单元格…", () =>
            {
                if (ActiveGrid.TryGetCurrentCellText(out var column, out var text))
                {
                    _ = CompareCurrentCellAsync(column, text);
                }

                return Task.CompletedTask;
            }),
            Item("重命名当前列…", () =>
            {
                var index = ActiveGrid.CurrentOutputColumn;
                if (index >= 0)
                {
                    _ = RenameGridColumnAsync(index, ActiveGrid.DisplayColumnNameAt(index));
                }

                return Task.CompletedTask;
            }),
            Item("单元格另存为…", () => { _ = SaveCurrentCellAsync(); return Task.CompletedTask; }),
            Item("固定当前列", () => { SetStatus(ActiveGrid.PinCurrentColumn() ? "已固定当前列" : "没有可固定的列"); return Task.CompletedTask; }),
            Item("取消全部固定", () => { ActiveGrid.UnpinAllColumns(); SetStatus("已取消列固定"); return Task.CompletedTask; }),
            new MenuItem
            {
                Header = "分页",
                Items =
                {
                    Item("第一页", () => { ActiveGrid.GoToPage(1); SetStatus(ActiveGrid.PageStatus()); return Task.CompletedTask; }),
                    Item("上一页", () => { ActiveGrid.GoToPage(ActiveGrid.CurrentPage - 1); SetStatus(ActiveGrid.PageStatus()); return Task.CompletedTask; }),
                    Item("下一页", () => { ActiveGrid.GoToPage(ActiveGrid.CurrentPage + 1); SetStatus(ActiveGrid.PageStatus()); return Task.CompletedTask; }),
                    Item("最后一页", () => { ActiveGrid.GoToPage(ActiveGrid.PageCount); SetStatus(ActiveGrid.PageStatus()); return Task.CompletedTask; }),
                    Item("分页状态", () => { SetStatus(ActiveGrid.PageStatus()); return Task.CompletedTask; }),
                },
            },
            Item("预览 DML…", () => { ShowEditDmlPreview(); return Task.CompletedTask; }),
            Item("重新执行结果查询", ReloadCurrentResultAsync),
            Item("恢复列原始顺序", () => { ActiveGrid.RestoreOriginalOrder(); return Task.CompletedTask; }),
            Item("取消当前列固定", () => { ActiveGrid.UnpinSelectedColumn(); return Task.CompletedTask; }),
            Item("清空当前单元格改动", () => { ActiveGrid.ClearCurrentCellEdit(); return Task.CompletedTask; }),
            Item("按列条件筛选…", () => PromptColumnConditionAsync(ActiveGrid.CurrentOutputColumn)),
            Item("显示 / 隐藏筛选行", () => { ActiveGrid.FilterRowVisible = !ActiveGrid.FilterRowVisible; return Task.CompletedTask; }),
            Item("置 NULL（预览 UPDATE）", () => { PreviewSetCurrentCellAsync(null); return Task.CompletedTask; }),
            Item("置默认值（预览 UPDATE）", () => { PreviewSetCurrentCellAsync(DefaultCellValue.Instance); return Task.CompletedTask; }),
            Item("提交修改并结束事务", SubmitAndCommitAsync),
            Item("在编辑器打开并执行结果查询", OpenAndExecuteResultSetQueryAsync),
            Item("高亮编辑器中的结果查询", () => { HighlightResultSetQuery(); return Task.CompletedTask; }),
            Item("复制列名与类型", () => { _ = CopyGridTextAsync(ActiveGrid.ColumnNamesAndTypesText(), "已复制列名与类型"); return Task.CompletedTask; }),
            Item("复制结果查询", () => { _ = CopyGridTextAsync(_lastSql, "已复制结果查询"); return Task.CompletedTask; }),
            Item("显示结果查询…", () =>
            {
                new InfoWindow("结果查询", "生成当前结果的 SQL", string.IsNullOrWhiteSpace(_lastSql) ? "当前没有执行记录" : _lastSql).ShowDialog(this);
                return Task.CompletedTask;
            }),
            Item("复制分页 SQL", () =>
            {
                _ = CopyGridTextAsync(_pagingLastPageSql ?? string.Empty, string.IsNullOrWhiteSpace(_pagingLastPageSql) ? "当前没有分页 SQL" : "已复制分页 SQL");
                return Task.CompletedTask;
            }),
            Item("显示分页 SQL…", () =>
            {
                new InfoWindow("分页 SQL", "本页实际执行的 SQL", string.IsNullOrWhiteSpace(_pagingLastPageSql) ? "当前没有分页 SQL" : _pagingLastPageSql).ShowDialog(this);
                return Task.CompletedTask;
            }),
            BuildGridBulkMenu(),
            BuildGridMoreMenu(),
            Item("全部展开", () =>
            {
                _tree.SetExpanded(true);
                return Task.CompletedTask;
            }),
            Item("全部折叠", () =>
            {
                _tree.SetExpanded(false);
                return Task.CompletedTask;
            }));

        var run = Group(
            "运行",
            Item("执行光标处语句\tF5", ExecuteAsync),
            Item("执行选中/多行语句", ExecuteMultilineAsync),
            Item("执行光标语句（直跑）", ExecuteCaretPlainAsync),
            Item("执行选中语句", ExecuteSelectionAsync),
            Item("执行片段", ExecuteSnippetAsync),
            Item("执行整个脚本", ExecuteScriptAsync),
            Item("执行计划…", ExplainAsync),
            Item("执行计划（Analyze + Buffers）…", ExplainAnalyzeAsync),
            Item("执行计划（Analyze 原文）…", ExplainAnalyzeRawAsync),
            Item("执行计划缺失提示", ShowMissingPlanAsync),
            Item("浏览查询历史…", () => { BrowseQueryHistory(); return Task.CompletedTask; }),
            Item("工作区上下文", () => { ShowWorkspaceHint(); return Task.CompletedTask; }),
            Item("停止执行", () =>
            {
                if (_execution is null)
                {
                    SetStatus("当前没有正在执行的语句");
                    return Task.CompletedTask;
                }

                _execution.Cancel();
                SetStatus("正在停止执行…");
                return Task.CompletedTask;
            }),
            Item("放弃改动并回滚", RevertAndRollbackAsync),
            new Separator(),
            Item("上一条历史语句", () => { NavigateHistory(-1); return Task.CompletedTask; }),
            Item("下一条历史语句", () => { NavigateHistory(1); return Task.CompletedTask; }),
            new Separator(),
            Item("执行计划对比…", () =>
            {
                ComparePlans();
                return Task.CompletedTask;
            }));

        var refactor = Group(
            "重构",
            Item("重命名对象…", RenameObjectAtCaretAsync),
            Item("关键字转大写", () =>
            {
                ChangeKeywordCase(upper: true);
                return Task.CompletedTask;
            }),
            Item("关键字转小写", () =>
            {
                ChangeKeywordCase(upper: false);
                return Task.CompletedTask;
            }),
            Item("复制限定名", () =>
            {
                _ = CopyQualifiedNameAtCaretAsync();
                return Task.CompletedTask;
            }));

        var data = Group(
            "数据源",
            Item("连接数据源…", ShowConnectAsync),
            Item("选择数据源或数据库…", () => ShowDatabasePickerAsync()),
            Item("编辑当前数据源…", EditCurrentConnectionAsync),
            Item("选择显示的 schema…", ChooseCurrentSchemasAsync),
            Item("刷新数据库列表", async () =>
            {
                await RefreshDatabaseListAsync();
                SetStatus("数据库列表已刷新");
            }),
            Item("重新载入结构", ReloadTreeAsync),
            new Separator(),
            Item("数据库图表…", ShowDiagramAsync),
            Item("断开连接", DisconnectAsync));

        var sessionsItem = Item("会话与锁…", () =>
        {
            SessionsWindow.ShowAsync(this, _session, _connectionName);
            return Task.CompletedTask;
        });
        sessionsItem.IsEnabled = _session?.Descriptor.Has(Capabilities.SessionMonitor) == true;

        var tools = Group(
            "工具",
            Item("设置…", () =>
            {
                ShowSettings();
                return Task.CompletedTask;
            }),
            Item("服务器状态…", () =>
            {
                var live = _session;
                if (live is null)
                {
                    SetStatus("尚未连接，无法查看服务器状态");
                    return Task.CompletedTask;
                }

                StatusWindow.For(live, live.Descriptor).Show(this);
                return Task.CompletedTask;
            }),
            sessionsItem,
            Item("数据库目录…", () =>
            {
                var live = _session;
                if (live is null)
                {
                    SetStatus("尚未连接，无法读取服务器目录");
                    return Task.CompletedTask;
                }

                CatalogWindow.ShowFor(live, this, InsertTextAtCaret);
                return Task.CompletedTask;
            }),
            new Separator(),
            Item("自定义动作…", () =>
            {
                DebugShowActions().Show(this);
                return Task.CompletedTask;
            }),
            Item("比较结构…", () =>
            {
                new SchemaCompareWindow(_host, text =>
                {
                    AddQueryTab();
                    _editor.Document.Replace(0, _editor.Document.TextLength, text);
                    _editor.Focus();
                }).Show(this);
                return Task.CompletedTask;
            }),
            Item("导出诊断包…", () =>
            {
                new DiagnosticsWindow().Show(this);
                return Task.CompletedTask;
            }));

        var help = Group(
            "帮助",
            Item("快捷键…", () =>
            {
                new InfoWindow(
                    "快捷键",
                    "DataSurf 键位",
                    "F5            执行光标处语句\n" +
                    "Ctrl+Enter    执行光标处语句\n" +
                    "Ctrl+Shift+Enter  执行整个脚本\n" +
                    "Ctrl+Alt+L    格式化 SQL\n" +
                    "Ctrl+Alt+Shift+L  格式化选中/当前语句\n" +
                    "Ctrl+D        复制选中或当前行\n" +
                    "Ctrl+C        无选中时复制当前行\n" +
                    "Ctrl+Shift+K  删除当前行\n" +
                    "Alt+Up/Down   上移/下移当前行\n" +
                    "Ctrl+/        切换行注释\n" +
                    "Ctrl+Shift+/  切换块注释\n" +
                    "Ctrl+Shift+U  切换大小写\n" +
                    "Ctrl+Shift+J  合并行\n" +
                    "Ctrl+L        转到编辑器行\n" +
                    "Alt+Left      导航后退\n" +
                    "Alt+Right     导航前进\n" +
                    "F11           切换书签\n" +
                    "Ctrl+F11      下一个书签\n" +
                    "Ctrl+Shift+F11 上一个书签\n" +
                    "Ctrl+G        转到结果行\n" +
                    "Ctrl+Shift+T  恢复关闭的查询页\n" +
                    "Ctrl+Tab      下一个页签\n" +
                    "Ctrl+K        搜索对象和命令\n" +
                    "Ctrl+O        打开 SQL 文件\n" +
                    "Ctrl+S        保存\n" +
                    "Ctrl+Shift+H  本地历史\n" +
                    "Ctrl+Space    打开补全").ShowDialog(this);
                return Task.CompletedTask;
            }),
            Item("关于 DataSurf", () =>
            {
                var version = typeof(ShellWindow).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
                new InfoWindow(
                    "关于 DataSurf",
                    "DataSurf " + version,
                    "跨平台数据库工作台\n\n" +
                    "PostgreSQL · SQLite · Redis\n" +
                    "Avalonia + FluentAvaloniaUI\n\n" +
                    "界面按 DataGrip 的日常操作路径组织：左侧对象树、\n" +
                    "中间 SQL 编辑器、下方结果网格、顶部数据源上下文。").ShowDialog(this);
                return Task.CompletedTask;
            }));

        var flyout = new MenuFlyout();
        flyout.Items.Add(file);
        flyout.Items.Add(navigate);
        flyout.Items.Add(edit);
        flyout.Items.Add(refactor);
        flyout.Items.Add(view);
        flyout.Items.Add(run);
        flyout.Items.Add(data);
        flyout.Items.Add(tools);
        flyout.Items.Add(help);

        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("menu", Tokens.Icon),
            Flyout = flyout,
        };
        ToolTip.SetTip(button, "主菜单");
        AutomationProperties.SetName(button, "主菜单");
        _menuButton = button;
        return button;
    }

    private MenuItem Item(string header, Func<Task> action)
    {
        var item = new MenuItem { Header = header };
        item.Click += async (_, _) => await action();
        return item;
    }

    private static int? DigitSlot(Key key) => key switch
    {
        Key.D1 => 1,
        Key.D2 => 2,
        Key.D3 => 3,
        Key.D4 => 4,
        Key.D5 => 5,
        Key.D6 => 6,
        Key.D7 => 7,
        Key.D8 => 8,
        Key.D9 => 9,
        _ => null,
    };

    private MenuItem BuildBookmarkSlotMenu()
    {
        var root = new MenuItem { Header = "编号书签" };
        var set = new MenuItem { Header = "设置书签" };
        var go = new MenuItem { Header = "跳到书签" };
        for (var slot = 1; slot <= 9; slot++)
        {
            var captured = slot;
            var setItem = new MenuItem { Header = "Ctrl+Shift+" + slot };
            setItem.Click += (_, _) => SetBookmarkSlot(captured);
            set.Items.Add(setItem);
            var goItem = new MenuItem { Header = "Ctrl+" + slot };
            goItem.Click += (_, _) => GoToBookmarkSlot(captured);
            go.Items.Add(goItem);
        }

        root.Items.Add(set);
        root.Items.Add(go);
        root.Items.Add(BuildBookmarkLetterMenu());
        root.Items.Add(new Separator());
        root.Items.Add(Item("编号书签列表…", () => { ShowBookmarkSlots(); return Task.CompletedTask; }));
        root.Items.Add(Item("清除编号书签", () => { ClearBookmarkSlots(); return Task.CompletedTask; }));
        return root;
    }

    private MenuItem TabNumberItem(int number)
    {
        var item = new MenuItem { Header = "第 " + number + " 个页签" };
        item.Click += (_, _) => GoToDocumentNumber(number);
        return item;
    }

    /// <summary>
    /// 导出当前结果。格式复用 CLI 那套 ResultWriter，界面不另写一份，
    /// 保证同一个结果从哪条入口导出都是同样的字面量。
    /// </summary>
    private async Task ExportAsync(string format, QueryResult? result = null)
    {
        result ??= _grid.Result;
        if (result is null || result.Columns.Count == 0)
        {
            SetStatus("先执行一条查询再导出", error: true);
            return;
        }

        var extension = format switch
        {
            "json" => "json",
            "insert" => "sql",
            "xlsx" => "xlsx",
            _ => "csv",
        };
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "导出结果",
            SuggestedFileName = "result." + extension,
            DefaultExtension = extension,
            FileTypeChoices = new[]
            {
                new FilePickerFileType(extension.ToUpperInvariant()) { Patterns = new[] { "*." + extension } },
            },
        });

        if (file is null)
        {
            return;
        }

        if (format == "xlsx")
        {
            await using var workbook = await file.OpenWriteAsync();
            await workbook.WriteAsync(DataSurf.Core.Export.ExcelResultWriter.ToBytes(result));
            SetStatus("已导出 " + result.Rows.Count + " 行到 " + file.Name);
            AppendOutput("导出 XLSX：" + file.Path.LocalPath);
            return;
        }

        var text = format switch
        {
            "json" => ResultWriter.ToJson(result),
            "insert" => ResultWriter.ToInsertStatements(GuessSchema(), GuessTable(), result),
            _ => ResultWriter.ToCsv(result),
        };

        await using var stream = await file.OpenWriteAsync();
        System.Text.Encoding encoding = _settings.ExportEncoding switch
        {
            "utf-8-bom" => new System.Text.UTF8Encoding(true),
            "utf-16" => new System.Text.UnicodeEncoding(false, true),
            _ => new System.Text.UTF8Encoding(false),
        };
        await using var writer = new StreamWriter(stream, encoding);
        await writer.WriteAsync(text);

        SetStatus("已导出 " + result.Rows.Count + " 行到 " + file.Name);
        AppendOutput("导出 " + format.ToUpperInvariant() + "：" + file.Path.LocalPath);
    }

    private string GuessSchema() => string.IsNullOrEmpty(_breadcrumb.Text)
        ? "public"
        : _breadcrumb.Text.Split(new[] { '/', '>' }, StringSplitOptions.RemoveEmptyEntries)[^1].Trim();

    /// <summary>从当前语句里猜表名，猜不到就叫 exported_rows——INSERT 导出需要个落点。</summary>
    private string GuessTable()
    {
        var sql = " " + (_editor.Text ?? string.Empty).Replace("\n", " ", StringComparison.Ordinal) + " ";
        var index = sql.IndexOf(" from ", StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            return "exported_rows";
        }

        var rest = sql[(index + 6)..].TrimStart();
        var end = rest.IndexOfAny(new[] { ' ', ',', ';', '(', '\t' });
        var name = end < 0 ? rest : rest[..end];
        name = name.Trim('"');
        var dot = name.LastIndexOf('.');
        return dot > 0 ? name[(dot + 1)..].Trim('"') : name;
    }

    private Control BuildStatusBar()
    {
        _status.Text = "就绪";
        _status.FontSize = 12;
        _status.Foreground = Palette.Muted;
        _status.VerticalAlignment = VerticalAlignment.Center;
        _status.TextTrimming = TextTrimming.CharacterEllipsis;

        _infoLabel.Text = string.Empty;
        _infoLabel.FontSize = 12;
        _infoLabel.Foreground = Palette.Faint;
        _infoLabel.VerticalAlignment = VerticalAlignment.Center;

        _statusDot.Width = 6;
        _statusDot.Height = 6;
        _statusDot.Fill = Palette.Muted;
        _statusDot.VerticalAlignment = VerticalAlignment.Center;

        _envBadge.Text = "生产";
        _envBadge.FontSize = 11;
        _envBadge.FontWeight = FontWeight.SemiBold;
        _envBadge.Foreground = Palette.Error;
        _envBadge.VerticalAlignment = VerticalAlignment.Center;
        _envBadge.IsVisible = false;

        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _statusDot, _status, _envBadge },
        };

        // 右侧只放"我在哪"和只读开关，动作类按钮一律在工具条
        _breadcrumb.FontSize = 12;
        _breadcrumb.Foreground = Palette.Faint;
        _breadcrumb.VerticalAlignment = VerticalAlignment.Center;
        _breadcrumb.TextTrimming = TextTrimming.CharacterEllipsis;
        _breadcrumb.Margin = new Thickness(Tokens.Space4, 0, Tokens.Space3, 0);

        ToolTip.SetTip(_readOnly, "只读模式：勾选后执行任何写入都会被拒绝");
        AutomationProperties.SetName(_readOnly, "只读模式");
        _readOnly.VerticalAlignment = VerticalAlignment.Center;

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.Space3,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _infoLabel, _breadcrumb, _readOnly },
        };

        var bar = new DockPanel { Margin = new Thickness(10, 0, 12, 0) };
        DockPanel.SetDock(right, Dock.Right);
        bar.Children.Add(right);
        bar.Children.Add(left);

        return new Border
        {
            Background = Palette.Toolbar,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0, Tokens.Space2),
            Child = bar
        };
    }

    private Control BuildLeftPanel()
    {
        var panel = new DockPanel { Width = 300 };

        var header = new Border
        {
            Height = 30,
            Padding = new Thickness(10, 0, 8, 0),
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = new TextBlock
            {
                Text = "数据库资源管理器",
                FontSize = 12,
                FontWeight = FontWeight.SemiBold,
                Foreground = Palette.TextStrong,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        DockPanel.SetDock(header, Dock.Top);
        panel.Children.Add(header);

        // 顶栏只留工具栏，不再单独占一行标题；顺序照 DataGrip：
        // 新建、数据源属性 | 刷新、折叠 | 控制台、新建表、DDL、跳转 | 视图选项
        var ddl = new Button
        {
            Classes = { "icon" },
            Width = 32,
            Content = new TextBlock
            {
                Text = "DDL",
                FontSize = 10,
                Foreground = Palette.Text,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        ToolTip.SetTip(ddl, "查看选中对象的 DDL");
        ddl.Click += (_, _) =>
        {
            if (_tree.SelectedObject is { } reference)
            {
                ShowDefinition(reference);
            }
            else
            {
                SetStatus("先在结构树里选中一个对象", error: true);
            }
        };

        var newItem = new MenuItem { Header = "数据源…", Icon = Icons.View("database", 14, Palette.Muted) };
        newItem.Click += (_, _) => _ = ShowConnectAsync();
        var newQueryItem = new MenuItem { Header = "查询控制台", Icon = Icons.View("terminal", 14, Palette.Muted) };
        newQueryItem.Click += (_, _) => AddQueryTab();
        var newTableItem = new MenuItem { Header = "表…", Icon = Icons.View("table", 14, Palette.Muted) };
        newTableItem.Click += (_, _) => _ = CreateTableInteractiveAsync();
        var newDatabaseItem = new MenuItem { Header = "数据库…", Icon = Icons.View("database", 14, Palette.Muted) };
        newDatabaseItem.Click += (_, _) => _ = CreateDatabaseInteractiveAsync();
        var newSchemaItem = new MenuItem { Header = "架构…", Icon = Icons.View("folder", 14, Palette.Muted) };
        newSchemaItem.Click += (_, _) => _ = CreateSchemaInteractiveAsync();
        var newViewItem = new MenuItem { Header = "视图…", Icon = Icons.View("view", 14, Palette.Muted) };
        newViewItem.Click += (_, _) => _ = CreateViewInteractiveAsync();
        var newSequenceItem = new MenuItem { Header = "序列…", Icon = Icons.View("sequence", 14, Palette.Muted) };
        newSequenceItem.Click += (_, _) => _ = CreateSequenceInteractiveAsync();
        var newFunctionItem = new MenuItem { Header = "函数…", Icon = Icons.View("function", 14, Palette.Muted) };
        newFunctionItem.Click += (_, _) => _ = CreateRoutineInteractiveAsync(null, procedure: false);
        var newProcedureItem = new MenuItem { Header = "过程…", Icon = Icons.View("function", 14, Palette.Muted) };
        newProcedureItem.Click += (_, _) => _ = CreateRoutineInteractiveAsync(null, procedure: true);
        var newTriggerItem = new MenuItem { Header = "触发器…", Icon = Icons.View("trigger", 14, Palette.Muted) };
        newTriggerItem.Click += (_, _) => _ = CreateTriggerInteractiveAsync();
        var newButton = new Button
        {
            Classes = { "icon" },
            Content = IconWithCorner("plus", "chevron-down", Palette.Muted, 6),
            Flyout = new MenuFlyout
            {
                Items =
                {
                    newItem,
                    newQueryItem,
                    new Separator(),
                    newTableItem,
                    newViewItem,
                    newSequenceItem,
                    newFunctionItem,
                    newProcedureItem,
                    newTriggerItem,
                    newDatabaseItem,
                    newSchemaItem,
                },
            },
        };
        ToolTip.SetTip(newButton, "新建");

        var tools = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                newButton,
                DatabasePropertiesButton(),
                Separator(),
                IconButton("refresh", "重新载入结构", async () =>
                {
                    if (_session is not null)
                    {
                        await _tree.LoadAsync(_session, _connectionName, SavedConnections(), _hiddenSchemas, hidden => _ = ApplyHiddenSchemasAsync(hidden));
                        SyncTreeConnectionStates();
                    }
                }, Palette.Text),
                IconButton("chevron-up", "全部折叠", () =>
                {
                    _tree.CollapseAll();
                    return Task.CompletedTask;
                }, Palette.Text),
                Separator(),
                IconButton("terminal", "新建查询控制台", () =>
                {
                    AddQueryTab();
                    return Task.CompletedTask;
                }, Palette.Text),
                IconButton("table", "新建表", () =>
                {
                    _ = CreateTableInteractiveAsync();
                    return Task.CompletedTask;
                }, Palette.Text),
                ddl,
                IconButton("chevron-right", "在查询控制台中打开", () =>
                {
                    AddQueryTab();
                    if (_tree.SelectedObject is { } reference)
                    {
                        GenerateSelect(reference);
                    }
                    else
                    {
                        SetStatus("已新建查询页");
                    }

                    return Task.CompletedTask;
                }, Palette.Text),
                Separator(),
                BuildViewOptionsButton(),
            },
        };

        var toolsRow = new Border
        {
            Height = 34,
            Padding = new Thickness(6, 0),
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = tools,
        };
        DockPanel.SetDock(toolsRow, Dock.Top);
        panel.Children.Add(toolsRow);

        var scroll = new ScrollViewer { Content = _tree.View, Padding = new Thickness(0, 0, 0, 8) };
        panel.Children.Add(scroll);

        return new Border
        {
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = panel
        };
    }

    private Button DatabasePropertiesButton()
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = IconWithCorner("database", "settings", Palette.Accent, 8),
        };
        ToolTip.SetTip(button, "数据源属性");
        button.Click += async (_, _) => await EditCurrentConnectionAsync();
        return button;
    }

    private static Control IconWithCorner(string icon, string corner, IBrush cornerBrush, double cornerSize)
    {
        var grid = new Avalonia.Controls.Grid { Width = Tokens.Icon, Height = Tokens.Icon };
        grid.Children.Add(Icons.View(icon, Tokens.Icon, Palette.Text));
        var badge = Icons.View(corner, cornerSize, cornerBrush);
        badge.HorizontalAlignment = HorizontalAlignment.Right;
        badge.VerticalAlignment = VerticalAlignment.Bottom;
        badge.Margin = new Thickness(0, 0, -1, -1);
        grid.Children.Add(badge);
        return grid;
    }

    /// <summary>
    /// DataGrip 的眼睛按钮是“视图选项”，不是预览数据。
    /// 这里只放已经能工作的项：筛选、显示全部模式、全部折叠。
    /// </summary>
    private Button BuildViewOptionsButton()
    {
        var filter = new MenuItem { Header = "筛选…", Icon = Icons.View("filter", 14, Palette.Muted) };
        filter.Click += async (_, _) =>
        {
            var text = await PromptWindow.ShowAsync(
                this,
                "筛选对象",
                "包含文本",
                string.Empty,
                "筛选",
                "按对象名过滤结构树；取消不会改动。");
            if (text is null)
            {
                return;
            }

            var hits = _tree.ApplyFilter(text);
            SetStatus(text.Length == 0 ? "已清除筛选" : "筛选“" + text + "”：" + hits + " 项");
        };

        var clearFilter = new MenuItem { Header = "清除筛选", Icon = Icons.View("close", 14, Palette.Muted) };
        clearFilter.Click += (_, _) =>
        {
            _tree.ApplyFilter(string.Empty);
            SetStatus("已清除筛选");
        };

        var showAll = new MenuItem { Header = "显示全部模式", Icon = Icons.View("database", 14, Palette.Muted) };
        showAll.Click += async (_, _) =>
        {
            if (_session is null)
            {
                SetStatus("先连接一个数据源", error: true);
                return;
            }

            await ApplyHiddenSchemasAsync(Array.Empty<string>());
            SetStatus("已显示全部模式");
        };

        var collapse = new MenuItem { Header = "全部折叠", Icon = Icons.View("chevron-up", 14, Palette.Muted) };
        collapse.Click += (_, _) => _tree.CollapseAll();

        var button = new Button
        {
            Classes = { "icon" },
            Content = IconWithCorner("view", "chevron-down", Palette.Muted, 6),
            Flyout = new MenuFlyout
            {
                Items =
                {
                    filter,
                    clearFilter,
                    new Separator(),
                    showAll,
                    collapse,
                },
            },
        };
        ToolTip.SetTip(button, "视图选项");
        return button;
    }

    private MenuItem BuildSqlTemplateMenu()
    {
        var root = new MenuItem { Header = "SQL 模板" };
        foreach (var group in SqlTemplates.All.GroupBy(static template => template.Category))
        {
            var category = new MenuItem { Header = group.Key };
            foreach (var template in group)
            {
                var captured = template;
                var item = new MenuItem { Header = captured.Title };
                item.Click += (_, _) => InsertSqlTemplate(captured);
                category.Items.Add(item);
            }

            root.Items.Add(category);
        }

        return root;
    }

    private MenuItem BuildTextTransformMenu()
    {
        var root = new MenuItem { Header = "批量文本" };
        foreach (var group in TextTransformCatalog.All.GroupBy(static transform => transform.Category))
        {
            var category = new MenuItem { Header = group.Key };
            foreach (var transform in group)
            {
                var captured = transform;
                var item = new MenuItem { Header = captured.Title };
                item.Click += (_, _) => ApplyTextTransform(captured);
                category.Items.Add(item);
            }

            root.Items.Add(category);
        }

        return root;
    }

    private MenuItem BuildGridMoreMenu()
    {
        var root = new MenuItem { Header = "网格高级操作" };
        var width = new MenuItem { Header = "列宽" };
        foreach (var value in new double[] { 60, 80, 100, 120, 150, 180, 220, 300 })
        {
            var captured = value;
            width.Items.Add(Item(captured.ToString("0") + " px", () => { ActiveGrid.SetColumnWidth(captured); return Task.CompletedTask; }));
        }

        root.Items.Add(width);

        var height = new MenuItem { Header = "行高" };
        foreach (var value in new double[] { 20, 22, 24, 26, 30, 34 })
        {
            var captured = value;
            height.Items.Add(Item(captured.ToString("0") + " px", () => { ActiveGrid.SetRowHeight(captured); return Task.CompletedTask; }));
        }

        root.Items.Add(height);

        var visibility = new MenuItem { Header = "列可见性" };
        visibility.Items.Add(Item("显示全部列", () => { ActiveGrid.ShowAllColumns(); return Task.CompletedTask; }));
        visibility.Items.Add(Item("隐藏空列", () => { SetStatus("已隐藏 " + ActiveGrid.HideEmptyColumns() + " 个空列"); return Task.CompletedTask; }));
        visibility.Items.Add(Item("隐藏当前列", () => { ActiveGrid.SetColumnVisible(ActiveGrid.CurrentOutputColumn, false); return Task.CompletedTask; }));
        visibility.Items.Add(Item("显示当前列", () => { ActiveGrid.SetColumnVisible(ActiveGrid.CurrentOutputColumn, true); return Task.CompletedTask; }));
        root.Items.Add(visibility);

        var data = new MenuItem { Header = "数据处理" };
        data.Items.Add(Item("清除本地过滤", () => { ActiveGrid.ClearLocalView(); return Task.CompletedTask; }));
        data.Items.Add(Item("清除本地排序", () => { ActiveGrid.ClearLocalSort(); return Task.CompletedTask; }));
        data.Items.Add(Item("刷新聚合条", () => { ActiveGrid.RefreshAggregation(); return Task.CompletedTask; }));
        data.Items.Add(Item("撤销单元格编辑", () => { ActiveGrid.Undo(); return Task.CompletedTask; }));
        data.Items.Add(Item("重做单元格编辑", () => { ActiveGrid.Redo(); return Task.CompletedTask; }));
        data.Items.Add(Item("选中当前列", () => { ActiveGrid.SelectAllInColumn(ActiveGrid.CurrentOutputColumn); return Task.CompletedTask; }));
        data.Items.Add(Item("只保留当前值", () =>
        {
            if (ActiveGrid.TryGetCurrentCell(out var column, out var value))
            {
                ActiveGrid.FilterToValue(column, value);
            }

            return Task.CompletedTask;
        }));
        data.Items.Add(Item("清除当前列值过滤", () =>
        {
            ActiveGrid.SetValueFilter(ActiveGrid.CurrentOutputColumn, null);
            return Task.CompletedTask;
        }));
        root.Items.Add(data);

        var navigation = new MenuItem { Header = "定位" };
        navigation.Items.Add(Item("第一行", () => { ActiveGrid.GoToFirstRow(); return Task.CompletedTask; }));
        navigation.Items.Add(Item("最后一行", () => { ActiveGrid.GoToLastRow(); return Task.CompletedTask; }));
        navigation.Items.Add(Item("下一行", () => { ActiveGrid.GoToNextRow(); return Task.CompletedTask; }));
        navigation.Items.Add(Item("上一行", () => { ActiveGrid.GoToPreviousRow(); return Task.CompletedTask; }));
        navigation.Items.Add(Item("第一列", () => { ActiveGrid.GoToFirstColumn(); return Task.CompletedTask; }));
        navigation.Items.Add(Item("最后一列", () => { ActiveGrid.GoToLastColumn(); return Task.CompletedTask; }));
        navigation.Items.Add(Item("下一列", () => { ActiveGrid.GoToNextColumn(); return Task.CompletedTask; }));
        navigation.Items.Add(Item("上一列", () => { ActiveGrid.GoToPreviousColumn(); return Task.CompletedTask; }));
        root.Items.Add(navigation);

        var copy = new MenuItem { Header = "复制" };
        copy.Items.Add(Item("当前单元格", () => { _ = CopyGridTextAsync(ActiveGrid.CurrentCellText(), "已复制单元格"); return Task.CompletedTask; }));
        copy.Items.Add(Item("当前行", () => { _ = CopyGridTextAsync(ActiveGrid.CurrentRowText(), "已复制当前行"); return Task.CompletedTask; }));
        copy.Items.Add(Item("当前列", () => { _ = CopyGridTextAsync(ActiveGrid.CurrentColumnText(), "已复制当前列"); return Task.CompletedTask; }));
        copy.Items.Add(Item("列名", () => { _ = CopyGridTextAsync(ActiveGrid.ColumnNamesText(), "已复制列名"); return Task.CompletedTask; }));
        copy.Items.Add(Item("选中行号", () => { _ = CopyGridTextAsync(ActiveGrid.SelectedRowNumbersText(), "已复制行号"); return Task.CompletedTask; }));
        copy.Items.Add(Item("单元格坐标", () => { _ = CopyGridTextAsync(ActiveGrid.CurrentCoordinateText(), "已复制坐标"); return Task.CompletedTask; }));
        root.Items.Add(copy);
        return root;
    }

    private MenuItem BuildGridBulkMenu()
    {
        var root = new MenuItem { Header = "网格批量操作" };
        var position = new MenuItem { Header = "列位置" };
        position.Items.Add(Item("当前列移到最前", () => { ActiveGrid.MoveColumnToEdge(false); return Task.CompletedTask; }));
        position.Items.Add(Item("当前列移到最后", () => { ActiveGrid.MoveColumnToEdge(true); return Task.CompletedTask; }));
        root.Items.Add(position);

        var freeze = new MenuItem { Header = "冻结列" };
        for (var count = 1; count <= 5; count++)
        {
            var captured = count;
            freeze.Items.Add(Item("冻结前 " + count + " 列", () => { ActiveGrid.FreezeColumns(captured); return Task.CompletedTask; }));
        }

        freeze.Items.Add(Item("取消冻结", () => { ActiveGrid.FreezeColumns(0); return Task.CompletedTask; }));
        root.Items.Add(freeze);

        var width = new MenuItem { Header = "列宽" };
        width.Items.Add(Item("窄（90）", () => { ActiveGrid.SetColumnWidth(90); return Task.CompletedTask; }));
        width.Items.Add(Item("中（160）", () => { ActiveGrid.SetColumnWidth(160); return Task.CompletedTask; }));
        width.Items.Add(Item("宽（260）", () => { ActiveGrid.SetColumnWidth(260); return Task.CompletedTask; }));
        root.Items.Add(width);

        var height = new MenuItem { Header = "行高" };
        height.Items.Add(Item("紧凑（22）", () => { ActiveGrid.SetRowHeight(22); return Task.CompletedTask; }));
        height.Items.Add(Item("默认（28）", () => { ActiveGrid.SetRowHeight(28); return Task.CompletedTask; }));
        height.Items.Add(Item("舒适（34）", () => { ActiveGrid.SetRowHeight(34); return Task.CompletedTask; }));
        root.Items.Add(height);

        var visibility = new MenuItem { Header = "列可见" };
        visibility.Items.Add(Item("只显示当前列", () => { ActiveGrid.ShowOnlyCurrentColumn(); return Task.CompletedTask; }));
        visibility.Items.Add(Item("隐藏左侧列", () => { ActiveGrid.HideColumnsBeforeCurrent(); return Task.CompletedTask; }));
        visibility.Items.Add(Item("隐藏右侧列", () => { ActiveGrid.HideColumnsAfterCurrent(); return Task.CompletedTask; }));
        root.Items.Add(visibility);

        var select = new MenuItem { Header = "选择行" };
        select.Items.Add(Item("反向选择", () => { ActiveGrid.InvertSelection(); return Task.CompletedTask; }));
        select.Items.Add(Item("选择奇数行", () => { ActiveGrid.SelectRowsByParity(false); return Task.CompletedTask; }));
        select.Items.Add(Item("选择偶数行", () => { ActiveGrid.SelectRowsByParity(true); return Task.CompletedTask; }));
        select.Items.Add(Item("选择前 10 行", () => { ActiveGrid.SelectEdgeRows(false, 10); return Task.CompletedTask; }));
        select.Items.Add(Item("选择后 10 行", () => { ActiveGrid.SelectEdgeRows(true, 10); return Task.CompletedTask; }));
        root.Items.Add(select);

        var extreme = new MenuItem { Header = "极值" };
        extreme.Items.Add(Item("跳到最大值行", () => { ActiveGrid.GoToExtremeValue(true); return Task.CompletedTask; }));
        extreme.Items.Add(Item("跳到最小值行", () => { ActiveGrid.GoToExtremeValue(false); return Task.CompletedTask; }));
        extreme.Items.Add(Item("复制最大值", () => { _ = CopyGridTextAsync(ActiveGrid.ExtremeValueText(true), "已复制最大值"); return Task.CompletedTask; }));
        extreme.Items.Add(Item("复制最小值", () => { _ = CopyGridTextAsync(ActiveGrid.ExtremeValueText(false), "已复制最小值"); return Task.CompletedTask; }));
        root.Items.Add(extreme);

        root.Items.Add(Item("显示可见/总行数", () =>
        {
            SetStatus(ActiveGrid.DimensionStatus());
            return Task.CompletedTask;
        }));
        return root;
    }

    private void ApplyTextTransform(TextTransform transform)
    {
        var selection = _editor.TextArea.Selection;
        if (selection.IsEmpty)
        {
            SetStatus("先选中要处理的文本", error: true);
            return;
        }

        var start = selection.SurroundingSegment.Offset;
        var length = selection.SurroundingSegment.Length;
        var source = selection.GetText();
        var result = transform.Run(source);
        _editor.Document.Replace(start, length, result);
        _editor.Select(start, result.Length);
        _editor.TextArea.Caret.Offset = start + result.Length;
        _editor.Focus();
        SetStatus("已执行：" + transform.Title);
    }

    /// <summary>自检：63 个文本变换全部跑一遍，统计不抛异常且输出非空的数量。</summary>
    internal string DebugTextTransforms()
    {
        var ok = 0;
        var changed = 0;
        var failed = new List<string>();
        const string sample = "Hello, world!\norder_item 42 user@example.com https://example.com\n192.168.1.1 550e8400-e29b-41d4-a716-446655440000 2026-12-05 12:34:56 #a1b2c3\n{\"key\":1} (inner) 'quoted'";
        foreach (var transform in TextTransformCatalog.All)
        {
            try
            {
                var result = transform.Run(sample);
                if (result.Length > 0)
                {
                    ok++;
                }
                else
                {
                    failed.Add(transform.Title);
                }

                if (!string.Equals(result, sample, StringComparison.Ordinal))
                {
                    changed++;
                }
            }
            catch (Exception)
            {
                failed.Add(transform.Title + "!");
            }
        }

        return "TEXT=" + ok + "/" + TextTransformCatalog.All.Count + " CHANGED=" + changed +
               " DUP=" + TextTransformCatalog.All.GroupBy(static transform => transform.Title).Count(group => group.Count() > 1) +
               (failed.Count == 0 ? string.Empty : " FAILED=" + string.Join(",", failed));
    }

    private void InsertSqlTemplate(SqlTemplate template)
    {
        var start = _editor.SelectionStart;
        if (_editor.SelectionLength > 0)
        {
            _editor.Document.Remove(start, _editor.SelectionLength);
        }

        var line = _editor.Document.GetLineByOffset(Math.Clamp(start, 0, _editor.Document.TextLength));
        var lineText = _editor.Document.GetText(line.Offset, line.Length);
        var indent = new string(' ', lineText.Length - lineText.TrimStart(' ').Length);
        var body = template.Body.ReplaceLineEndings("\n");
        var lines = body.Split('\n');
        for (var index = 1; index < lines.Length; index++)
        {
            if (lines[index].Length > 0)
            {
                lines[index] = indent + lines[index];
            }
        }

        body = string.Join(Environment.NewLine, lines);
        var marker = body.IndexOf("$0", StringComparison.Ordinal);
        if (marker >= 0)
        {
            body = body.Remove(marker, 2);
        }

        _editor.Document.Insert(start, body);
        _editor.TextArea.Caret.Offset = start + (marker >= 0 ? marker : body.Length);
        _editor.Focus();
        SetStatus("已插入模板：" + template.Title);
    }

    private Border BuildFindBar()
    {
        _findBox = new TextBox
        {
            PlaceholderText = "查找",
            Width = 220,
            Height = 26,
            FontSize = 12,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        _replaceBox = new TextBox
        {
            PlaceholderText = "替换为",
            Width = 220,
            Height = 26,
            FontSize = 12,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        _findStatus = new TextBlock
        {
            FontSize = 11,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
            MinWidth = 54,
        };
        _findCase = new CheckBox { Content = "Aa", FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(_findCase, "区分大小写");
        _findRegex = new CheckBox { Content = ".*", FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(_findRegex, "正则表达式");
        _findWhole = new CheckBox { Content = "全词", FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(_findWhole, "全词匹配");

        Button Step(string glyph, string tip, Action action)
        {
            var button = new Button
            {
                Content = glyph,
                Width = glyph.Length > 1 ? 48 : 26,
                Height = 24,
                FontSize = 12,
                Padding = new Thickness(0),
                Classes = { "icon" },
            };
            ToolTip.SetTip(button, tip);
            button.Click += (_, _) => action();
            return button;
        }

        var close = Step("×", "关闭查找", CloseFindBar);
        close.Margin = new Thickness(6, 0, 0, 0);

        var firstRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = "查找",
                    FontSize = 12,
                    Foreground = Palette.Muted,
                    VerticalAlignment = VerticalAlignment.Center,
                },
                _findBox,
                Step("↑", "上一个（Shift+F3）", () => FindNext(forward: false)),
                Step("↓", "下一个（F3）", () => FindNext(forward: true)),
                _findStatus,
                _findCase,
                _findRegex,
                _findWhole,
                close,
            },
        };

        var replaceRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(0, 5, 0, 0),
            Children =
            {
                new TextBlock
                {
                    Text = "替换",
                    FontSize = 12,
                    Foreground = Palette.Muted,
                    VerticalAlignment = VerticalAlignment.Center,
                    Width = 28,
                },
                _replaceBox,
                Step("替换", "替换当前匹配", ReplaceCurrentMatch),
                Step("全部", "替换全部匹配", ReplaceAllMatches),
            },
        };
        _findReplaceRow = replaceRow;

        _findBox.TextChanged += (_, _) =>
        {
            _findIndex = -1;
            RefreshFindMatches();
        };
        _findCase.IsCheckedChanged += (_, _) => RefreshFindMatches();
        _findRegex.IsCheckedChanged += (_, _) => RefreshFindMatches();
        _findWhole.IsCheckedChanged += (_, _) => RefreshFindMatches();
        _findBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                FindNext(forward: !e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            }
        };
        _replaceBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                ReplaceCurrentMatch();
            }
        };

        return new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(8, 5, 8, 6),
            IsVisible = false,
            Child = new StackPanel
            {
                Children = { firstRow, replaceRow },
            },
        };
    }

    private void ShowFind(bool replace)
    {
        if (_findBar is null)
        {
            return;
        }

        var selected = _editor.SelectedText ?? string.Empty;
        if (selected.Length is > 0 and < 200 && !selected.Contains('\n') && !selected.Contains('\r'))
        {
            _findBox.Text = selected;
        }

        if (_findReplaceRow is not null)
        {
            _findReplaceRow.IsVisible = replace;
        }

        _findBar.IsVisible = true;
        _findBox.Focus();
        _findBox.SelectAll();
        RefreshFindMatches();
        if (!replace && _findMatches.Count > 0 && _findIndex < 0)
        {
            FindNext(forward: true);
        }
    }

    private void CloseFindBar()
    {
        if (_findBar is null)
        {
            return;
        }

        _findBar.IsVisible = false;
        _editor.Focus();
    }

    private Regex? BuildFindRegex(out string? error)
    {
        error = null;
        var pattern = _findBox.Text ?? string.Empty;
        if (pattern.Length == 0)
        {
            return null;
        }

        if (_findRegex.IsChecked != true)
        {
            pattern = Regex.Escape(pattern);
        }

        if (_findWhole.IsChecked == true)
        {
            pattern = "(?<![\\w])" + pattern + "(?![\\w])";
        }

        var options = RegexOptions.CultureInvariant | RegexOptions.Multiline;
        if (_findCase.IsChecked != true)
        {
            options |= RegexOptions.IgnoreCase;
        }

        try
        {
            return new Regex(pattern, options, TimeSpan.FromSeconds(1));
        }
        catch (ArgumentException)
        {
            error = "正则无效";
            _findStatus.Text = error;
            _findStatus.Foreground = Palette.Error;
            _findMatches.Clear();
            _findIndex = -1;
            return null;
        }
    }

    private void RefreshFindMatches()
    {
        _findMatches.Clear();
        _findIndex = -1;
        var regex = BuildFindRegex(out var error);
        if (regex is null)
        {
            if (error is null)
            {
                _findStatus.Text = string.Empty;
            }

            return;
        }

        var text = _editor.Text ?? string.Empty;
        try
        {
            foreach (Match match in regex.Matches(text))
            {
                _findMatches.Add((match.Index, match.Length));
            }
        }
        catch (RegexMatchTimeoutException)
        {
            _findStatus.Text = "匹配超时";
            _findStatus.Foreground = Palette.Error;
            return;
        }

        _findStatus.Foreground = Palette.Muted;
        _findStatus.Text = _findMatches.Count == 0 ? "无结果" : _findMatches.Count + " 项";
    }

    private void FindNext(bool forward)
    {
        if (_findBar?.IsVisible != true)
        {
            ShowFind(replace: false);
            return;
        }

        RefreshFindMatches();
        if (_findMatches.Count == 0)
        {
            return;
        }

        if (forward)
        {
            var reference = _editor.SelectionStart + _editor.SelectionLength;
            var next = _findMatches.FindIndex(match => match.Start >= reference);
            _findIndex = next >= 0 ? next : 0;
        }
        else
        {
            var reference = _editor.SelectionStart;
            _findIndex = -1;
            for (var index = _findMatches.Count - 1; index >= 0; index--)
            {
                if (_findMatches[index].Start < reference)
                {
                    _findIndex = index;
                    break;
                }
            }

            if (_findIndex < 0)
            {
                _findIndex = _findMatches.Count - 1;
            }
        }

        var target = _findMatches[_findIndex];
        _editor.Select(target.Start, target.Length);
        _editor.TextArea.Caret.Offset = target.Start + target.Length;
        _editor.TextArea.Caret.BringCaretToView();
        _findStatus.Foreground = Palette.Muted;
        _findStatus.Text = (_findIndex + 1) + "/" + _findMatches.Count;
    }

    private void ReplaceCurrentMatch()
    {
        if (_findMatches.Count == 0 || _findIndex < 0 || _findIndex >= _findMatches.Count)
        {
            FindNext(forward: true);
        }

        if (_findMatches.Count == 0)
        {
            return;
        }

        var target = _findMatches[Math.Clamp(_findIndex, 0, _findMatches.Count - 1)];
        if (_editor.SelectionStart != target.Start || _editor.SelectionLength != target.Length)
        {
            _editor.Select(target.Start, target.Length);
        }

        _editor.Document.Replace(target.Start, target.Length, _replaceBox.Text ?? string.Empty);
        SetFindStatus("已替换 1 处");
        FindNext(forward: true);
    }

    private void ReplaceAllMatches()
    {
        var regex = BuildFindRegex(out _);
        if (regex is null)
        {
            return;
        }

        var text = _editor.Text ?? string.Empty;
        var replacement = _replaceBox.Text ?? string.Empty;
        var count = 0;
        string result;
        try
        {
            result = regex.Replace(text, _ =>
            {
                count++;
                return replacement;
            });
        }
        catch (RegexMatchTimeoutException)
        {
            SetFindStatus("替换超时", error: true);
            return;
        }

        if (count == 0)
        {
            SetFindStatus("没有匹配");
            return;
        }

        _editor.Document.Replace(0, _editor.Document.TextLength, result);
        SetFindStatus("已替换 " + count + " 处");
        RefreshFindMatches();
    }

    private void SetFindStatus(string text, bool error = false)
    {
        _findStatus.Text = text;
        _findStatus.Foreground = error ? Palette.Error : Palette.Success;
    }

    private Control BuildWorkArea()
    {
        _editor.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _editor.FontSize = _settings.EditorFontSize;
        _editor.ShowLineNumbers = _settings.ShowLineNumbers;
        _editor.Background = Palette.Background;
        _editor.Padding = new Thickness(6, 6, 0, 6);
        EditorGutterStyle.Attach(_editor);

        // 当前行高亮与行号配色跟着主题走
        _editor.Options.HighlightCurrentLine = true;
        _editor.TextArea.TextView.CurrentLineBackground = Palette.SurfaceAlt;
        _editor.TextArea.TextView.CurrentLineBorder = new Pen(Palette.Border, 1);
        _editor.TextChanged += (_, _) =>
        {
            _lastEdit = (_activeQuery, _editor.TextArea.Caret.Offset);
            _selectionPath.Clear();
            RefreshBookmarks();
            _colorizer.Refresh(_editor.Text ?? string.Empty);
            _editor.TextArea.TextView.InvalidateVisual();
            _outlineTimer.Stop();
            _outlineTimer.Start();

            // 文本一变，旧诊断立即作废；随即排一次新的检查（结构没就绪也要跑，好把旧标记清掉）
            _checkTimer.Stop();
            if (_schema.TableCount > 0)
            {
                _checkTimer.Start();
            }
            else
            {
                _overlay.Clear();
            }
        };

        var tabs = BuildEditorTabs();

        var toolbar = BuildEditorToolbar();
        _findBar = BuildFindBar();
        var queryDoc = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        queryDoc.Children.Add(toolbar);
        DockPanel.SetDock(_findBar, Dock.Top);
        queryDoc.Children.Add(_findBar);
        queryDoc.Children.Add(_editor);
        _queryDoc = queryDoc;
        _docHost.Children.Add(_queryDoc);

        // 页签全关掉后的空态：说明 + 一个新建入口，不摆一个关不掉的假页签
        var emptyNew = new Button
        {
            Content = "新建查询",
            HorizontalAlignment = HorizontalAlignment.Center,
            MinWidth = 96,
        };
        emptyNew.Click += (_, _) => AddQueryTab();
        _emptyDoc = new StackPanel
        {
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
            Children =
            {
                new TextBlock
                {
                    Text = "没有打开的查询",
                    FontSize = 13,
                    Foreground = Palette.Muted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                },
                new TextBlock
                {
                    Text = "从左侧双击表看数据，或新建一个查询页",
                    FontSize = 12,
                    Foreground = Palette.Faint,
                    HorizontalAlignment = HorizontalAlignment.Center,
                },
                emptyNew,
            },
        };
        _docHost.Children.Add(_emptyDoc);

        var work = new DockPanel();
        DockPanel.SetDock(tabs, Dock.Top);
        work.Children.Add(tabs);
        work.Children.Add(_docHost);

        _resultSplitter = new GridSplitter
        {
            Height = 3,
            Background = Palette.Border,
            ResizeDirection = GridResizeDirection.Rows,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        _resultSplitter.DragCompleted += (_, _) =>
        {
            if (_workGrid is not null && _workGrid.RowDefinitions[2].ActualHeight > 60)
            {
                _resultHeight = _workGrid.RowDefinitions[2].ActualHeight;
            }
        };

        _resultPanel = BuildResultPanel();

        var grid = new AvaloniaGrid
        {
            RowDefinitions = new RowDefinitions("*,3,320"),
            Children = { work, _resultSplitter, _resultPanel }
        };
        AvaloniaGrid.SetRow(work, 0);
        AvaloniaGrid.SetRow(_resultSplitter, 1);
        AvaloniaGrid.SetRow(_resultPanel, 2);
        _workGrid = grid;

        return grid;
    }

    /// <summary>
    /// 结果区：页签在左（结果 / 输出），统计信息在右。
    /// 数据页签自己画网格，输出页签只是一段可选中的纯文本日志。
    /// </summary>
    private Control BuildResultPanel()
    {
        _resultSummary.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _resultSummary.FontSize = 12;
        _resultSummary.Foreground = Palette.Muted;
        _resultSummary.VerticalAlignment = VerticalAlignment.Center;

        _resultFlags.FontSize = 12;
        _resultFlags.Foreground = Palette.Warning;
        _resultFlags.VerticalAlignment = VerticalAlignment.Center;

        // 有待提交的单元格修改时才出现的三个小件，平时不占位置
        _editSummary.FontSize = 11;
        _editSummary.Foreground = Palette.Edit;
        _editSummary.VerticalAlignment = VerticalAlignment.Center;
        _editSummary.IsVisible = false;

        _commitEditsButton.Content = "提交";
        _commitEditsButton.IsVisible = false;
        _commitEditsButton.Click += async (_, _) => await CommitEditsAsync();

        _revertEditsButton.Content = "放弃";
        _revertEditsButton.IsVisible = false;
        _revertEditsButton.Click += (_, _) =>
        {
            _grid.ClearEdits();
            UpdateEditBar();
        };

        var stats = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
            Children = { _editSummary, _commitEditsButton, _revertEditsButton, _resultSummary, _resultFlags },
        };

        _resultCollapseButton = IconButton("chevron-down", "收起结果", () =>
        {
            ToggleResultCollapsed();
            return Task.CompletedTask;
        });
        _aggregateButton = IconButton("aggregate", "显示聚合", () =>
        {
            ToggleAggregation();
            return Task.CompletedTask;
        });
        stats.Children.Add(_aggregateButton);
        stats.Children.Add(_resultCollapseButton);

        var tabs = _resultTabs;
        tabs.VerticalAlignment = VerticalAlignment.Bottom;
        _grid.SortRequested += (index, append) =>
        {
            if (append && index != _querySortIndex)
            {
                // 查询结果没有服务端排序可用，本地只保留一列
                return;
            }

            if (index == _querySortIndex)
            {
                _querySortDesc = !_querySortDesc;
            }
            else
            {
                _querySortIndex = index;
                _querySortDesc = false;
            }

            _grid.SortLocal(index, _querySortDesc);
            UpdateResultSummary();
        };
        _grid.SortDirectionRequested += (index, descending) =>
        {
            _querySortIndex = index;
            _querySortDesc = descending;
            _grid.SortLocal(index, descending);
            UpdateResultSummary();
        };

        var header = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(tabs, Dock.Left);
        header.Children.Add(tabs);
        DockPanel.SetDock(stats, Dock.Right);
        header.Children.Add(stats);

        tabs.Add(TabLabel("结果"));
        tabs.Add(TabLabel("输出"));
        tabs.Add(TabLabel("执行计划"));
        tabs.SelectedIndexChanged += index => ShowResultTab((ResultTab)index);

        // 结果区标题行：细线垫在页签底下，选中页签盖住它
        var headerLine = new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            VerticalAlignment = VerticalAlignment.Bottom,
            IsHitTestVisible = false,
        };
        var headerHost = new Panel { Background = Palette.SurfaceAlt, Children = { headerLine, header } };

        _outputLog.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _outputLog.FontSize = 12;
        _outputLog.Foreground = Palette.Muted;
        _outputLog.Margin = new Thickness(10, 6);
        _outputLog.TextWrapping = TextWrapping.NoWrap;

        _outputScroll.Content = _outputLog;
        _outputScroll.IsVisible = false;

        var body = new Panel { Children = { _grid, _outputScroll, _planView } };
        _resultBody = body;

        _resultSetStripHost = new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = _resultSetStrip,
            IsVisible = false,
        };

        var bodyHost = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_resultSetStripHost, Dock.Top);
        bodyHost.Children.Add(_resultSetStripHost);
        bodyHost.Children.Add(body);

        var panel = new DockPanel { Background = Palette.Background, Children = { headerHost, bodyHost } };
        DockPanel.SetDock(headerHost, Dock.Top);

        ShowResultTab(ResultTab.Data);
        return panel;
    }

    private enum ResultTab
    {
        Data,
        Output,
        Plan,
    }

    /// <summary>结果区折叠只留标题行；展开时恢复用户拖过的高度。</summary>
    private void ToggleResultCollapsed()
    {
        if (_workGrid is null)
        {
            return;
        }

        if (!_resultCollapsed)
        {
            var actual = _workGrid.RowDefinitions[2].ActualHeight;
            if (actual > 60)
            {
                _resultHeight = actual;
            }

            _resultCollapsed = true;
        }
        else
        {
            _resultCollapsed = false;
        }

        ApplyResultLayout();
    }

    /// <summary>结果区底部的聚合条，和 DataGrip 一样按当前列统计。</summary>
    private void ToggleAggregation()
    {
        _aggregateEnabled = !_aggregateEnabled;
        _grid.AggregationVisible = _aggregateEnabled;
        if (_aggregateButton is not null)
        {
            _aggregateButton.Content = Icons.View(
                "aggregate",
                Tokens.Icon,
                _aggregateEnabled ? Palette.Accent : Palette.Muted);
            ToolTip.SetTip(_aggregateButton, _aggregateEnabled ? "隐藏聚合" : "显示聚合");
        }

        if (_resultCollapsed)
        {
            ToggleResultCollapsed();
        }
    }

    private void ApplyResultLayout()
    {
        if (_workGrid is null)
        {
            return;
        }

        var query = _activeQuery is not null;
        if (_resultBody is not null)
        {
            _resultBody.IsVisible = query && !_resultCollapsed;
        }

        if (_resultSplitter is not null)
        {
            _resultSplitter.IsVisible = query && !_resultCollapsed;
        }

        if (_resultCollapseButton is not null)
        {
            _resultCollapseButton.Content = Icons.View(
                _resultCollapsed ? "chevron-up" : "chevron-down",
                Tokens.Icon,
                Palette.Muted);
            ToolTip.SetTip(_resultCollapseButton, _resultCollapsed ? "展开结果" : "收起结果");
        }

        if (query)
        {
            _workGrid.RowDefinitions[1].Height = _resultCollapsed ? new GridLength(0) : new GridLength(3);
            _workGrid.RowDefinitions[2].Height = new GridLength(_resultCollapsed ? 34 : _resultHeight);
        }
        else
        {
            _workGrid.RowDefinitions[1].Height = new GridLength(0);
            _workGrid.RowDefinitions[2].Height = new GridLength(0);
        }
    }

    private static TextBlock TabLabel(string text) => new()
    {
        Text = text,
        FontSize = 12,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private void ShowResultTab(ResultTab tab)
    {
        _showingOutput = tab == ResultTab.Output;
        _grid.IsVisible = tab == ResultTab.Data;
        _outputScroll.IsVisible = tab == ResultTab.Output;
        _planView.IsVisible = tab == ResultTab.Plan;

        if (_resultTabs is not null && _resultTabs.SelectedIndex != (int)tab)
        {
            _resultTabs.SelectedIndex = (int)tab;
        }
    }

    private void ShowPlan(string sql, QueryResult plan)
    {
        string? json = null;
        if (plan.Rows.Count == 1
            && plan.Rows[0].Length == 1
            && plan.Rows[0][0] is string text
            && text.TrimStart().StartsWith('['))
        {
            json = text;
        }

        var lines = new System.Text.StringBuilder();
        lines.Append("语句  ").Append(Preview(sql)).Append('\n').Append('\n');
        if (plan.Columns.Count == 0)
        {
            lines.Append(plan.Message ?? "（没有返回执行计划）");
        }
        else if (json is not null)
        {
            lines.Append(PlanView.Pretty(json));
        }
        else
        {
            foreach (var row in plan.Rows)
            {
                lines.Append(string.Join("  ", row.Select(static v => v?.ToString() ?? "NULL"))).Append('\n');
            }
        }

        lines.Append('\n').Append("耗时 ").Append(plan.Elapsed.TotalMilliseconds.ToString("F1")).Append(" ms");
        _planView.Show(lines.ToString(), json);
        ShowResultTab(ResultTab.Plan);
    }

    /// <summary>留住最近两份计划文本，供并排比较。</summary>
    private void KeepPlan(string sql, QueryResult plan)
    {
        var text = PlanText(plan);
        _previousPlan = _lastPlan;
        _lastPlan = (Preview(sql), text);
    }

    private (string Label, string Text)? _lastPlan;
    private (string Label, string Text)? _previousPlan;

    private static string PlanText(QueryResult plan)
    {
        var lines = new System.Text.StringBuilder();
        lines.Append(plan.Message ?? string.Empty);
        foreach (var row in plan.Rows)
        {
            lines.Append('\n').Append(string.Join("  ", row.Select(static v => v?.ToString() ?? "NULL")));
        }

        return lines.ToString();
    }

    /// <summary>并排比较最近两份计划；不足两份就提示先生成。</summary>
    private void ComparePlans()
    {
        if (_lastPlan is not { } right || _previousPlan is not { } left)
        {
            SetStatus("先生成两次执行计划再比较", error: true);
            return;
        }

        var window = new PlanCompareWindow(left.Label, left.Text, right.Label, right.Text);
        _planCompareWindow = window;
        window.Show(this);
    }

    private Window? _planCompareWindow;

    /// <summary>往输出页签追加一行。时间戳用本地时间，和状态栏口径一致。</summary>
    private void AppendOutput(string message)
    {
        var line = DateTime.Now.ToString("HH:mm:ss") + "  " + message;
        _outputLog.Text = string.IsNullOrEmpty(_outputLog.Text) ? line : _outputLog.Text + Environment.NewLine + line;
        _outputScroll.ScrollToEnd();
    }

    private static string Preview(string sql)
    {
        var single = sql.Replace("\r", " ").Replace("\n", " ").Trim();
        while (single.Contains("  ", StringComparison.Ordinal))
        {
            single = single.Replace("  ", " ", StringComparison.Ordinal);
        }

        return single.Length <= 120 ? single : single[..120] + "…";
    }

    /// <summary>执行键：16 号实心三角，颜色 #4B7D4F。</summary>
    private Button? _runButton;

    private Button RunButton()
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.Solid("play", Tokens.Icon, Palette.Run),
        };
        ToolTip.SetTip(button, "执行光标处语句或选中内容（F5 / Ctrl+Enter）");
        button.Click += async (_, _) => await ExecuteAsync();
        _runButton = button;
        return button;
    }

    private void SetRunning(bool running)
    {
        if (_runButton is null)
        {
            return;
        }

        _runButton.Content = running
            ? Icons.Solid("stop", Tokens.Icon, Palette.Error)
            : Icons.Solid("play", Tokens.Icon, Palette.Run);
        ToolTip.SetTip(_runButton, running ? "停止当前执行" : "执行光标处语句或选中内容（F5 / Ctrl+Enter）");
    }

    /// <summary>工具栏的动作区：只列连接级动作，末尾给管理入口。</summary>
    private Button BuildActionsButton()
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("flash", Tokens.Icon, Palette.Muted),
        };
        ToolTip.SetTip(button, "自定义动作");
        var flyout = new MenuFlyout();
        flyout.Opening += (_, _) =>
        {
            flyout.Items.Clear();
            var actions = DataSurf.Core.Actions.CustomActionStore.Default.List()
                .Where(static action => action.Scope == "connection")
                .ToArray();
            foreach (var action in actions)
            {
                var item = new MenuItem { Header = action.Name };
                var captured = action;
                item.Click += (_, _) => _ = RunActionAsync(captured, null);
                flyout.Items.Add(item);
            }

            if (actions.Length == 0)
            {
                flyout.Items.Add(new MenuItem { Header = "暂无连接级动作", IsEnabled = false });
            }

            flyout.Items.Add(new Separator());
            var manage = new MenuItem { Header = "管理动作…" };
            manage.Click += (_, _) => DebugShowActions().Show(this);
            flyout.Items.Add(manage);
        };
        button.Flyout = flyout;
        return button;
    }

    private static Button IconButton(string icon, string tooltip, Func<Task> onClick) =>
        IconButton(icon, tooltip, onClick, Palette.Muted);

    private static Button IconButton(string icon, string tooltip, Func<Task> onClick, IBrush brush)
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View(icon, Tokens.Icon, brush),
        };
        ToolTip.SetTip(button, tooltip);
        AutomationProperties.SetName(button, tooltip);
        button.Click += async (_, _) => await onClick();
        return button;
    }

    private static Button IconTextButton(string icon, string text, string tooltip, Func<Task> onClick, bool primary = false)
    {
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Icons.View(icon, Tokens.IconSmall, primary ? Palette.Accent : Palette.Text),
                new TextBlock
                {
                    Text = text,
                    FontSize = Tokens.FontSmall,
                    Foreground = primary ? Palette.TextStrong : Palette.Text,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            },
        };

        var button = new Button
        {
            Content = content,
        };
        if (primary)
        {
            button.Classes.Add("run");
        }

        ToolTip.SetTip(button, tooltip);
        AutomationProperties.SetName(button, tooltip);
        button.Click += async (_, _) => await onClick();
        return button;
    }

    private static Control Separator() => new Border
    {
        Width = 1,
        Height = 16,
        Margin = new Thickness(4, 0),
        Background = Palette.Border,
        VerticalAlignment = VerticalAlignment.Center
    };

    private async Task AutoConnectAsync()
    {
        var connection = Environment.GetEnvironmentVariable("DS_CONN");
        if (string.IsNullOrWhiteSpace(connection))
        {
            SetStatus("未自动连接：点“连接”选择数据源，或设置 DS_CONN 环境变量");
            return;
        }

        var provider = Environment.GetEnvironmentVariable("DS_PROVIDER") ?? "postgres";
        var environment = Environment.GetEnvironmentVariable("DS_ENV");
        var proxy = ParseProxyForTest(Environment.GetEnvironmentVariable("DS_PROXY"));
        await ConnectAsync(new ConnectionProfile(
            provider, "临时连接", connection, _readOnly.IsChecked == true, environment, Proxy: proxy), remember: false);
    }

    /// <summary>自检用代理串：socks5://host:port 或 http://host:port。</summary>
    private static ProxyOptions? ParseProxyForTest(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var kind = text.StartsWith("socks5://", StringComparison.OrdinalIgnoreCase)
            ? ProxyKind.Socks5
            : text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                ? ProxyKind.HttpConnect
                : ProxyKind.None;
        if (kind == ProxyKind.None)
        {
            return null;
        }

        var rest = text[(text.IndexOf("://", StringComparison.Ordinal) + 3)..];
        var hostPort = rest.Split('/')[0];
        var colon = hostPort.LastIndexOf(':');
        if (colon <= 0 || !int.TryParse(hostPort[(colon + 1)..], out var port))
        {
            return null;
        }

        return new ProxyOptions(kind, hostPort[..colon], port);
    }

    /// <summary>编辑已保存连接：同一 Id 覆盖，名字变了就迁移隐藏 schema 设置。</summary>
    private async Task EditConnectionAsync(SavedConnection saved)
    {
        ConnectionProfile profile;
        try
        {
            profile = ConnectionStore.Default.ToProfile(saved.Name);
        }
        catch (ProviderException ex)
        {
            SetStatus("读取连接失败：" + ex.Message, error: true);
            return;
        }

        var names = SavedConnections()
            .Where(connection => !connection.Id.Equals(saved.Id, StringComparison.OrdinalIgnoreCase))
            .Select(static connection => connection.Name)
            .ToArray();
        IReadOnlyList<string>? schemas = null;
        IDbSession? editSession = null;
        if (saved.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase) && _session is not null)
        {
            editSession = _session;
            try
            {
                var containers = await _session.GetContainersAsync(CancellationToken.None);
                schemas = containers
                    .Where(static container => !container.Name.StartsWith("pg_toast", StringComparison.OrdinalIgnoreCase))
                    .Select(static container => container.Name)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(static name => name, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }
            catch (ProviderException)
            {
                // 读不到模式列表时，属性窗退化成“连接后到结构树里选”
            }
        }

        IReadOnlyList<string>? databases = null;
        Func<string, Task<IReadOnlyList<string>>>? schemaLoader = null;
        if (editSession is not null)
        {
            try
            {
                databases = await LoadDatabaseNamesAsync(editSession, profile);
            }
            catch (ProviderException)
            {
                // 列不出库时只显示当前库，模式页仍可手改连接里的数据库
            }

            schemaLoader = async database =>
            {
                IReadOnlyList<ContainerInfo> containers;
                if (database.Equals(DatabaseName(profile), StringComparison.OrdinalIgnoreCase))
                {
                    containers = await editSession.GetContainersAsync(CancellationToken.None);
                }
                else
                {
                    var tempProfile = profile with
                    {
                        ConnectionString = ReplaceDatabase(profile, database),
                        ConnectTimeoutSeconds = 8,
                    };
                    await using var temp = await OpenWithTimeoutAsync(tempProfile);
                    containers = await temp.GetContainersAsync(CancellationToken.None);
                }

                return containers
                    .Where(static container => !container.Name.StartsWith("pg_toast", StringComparison.OrdinalIgnoreCase))
                    .Select(static container => container.Name)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(static name => name.Equals("public", StringComparison.OrdinalIgnoreCase))
                    .ThenBy(static name => name, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            };
        }

        var dialog = new ConnectDialog(
            _providers,
            profile.ProviderId,
            profile,
            names,
            "编辑数据源",
            "保存",
            schemas,
            HiddenSchemasFor(saved.Name),
            saved.SavePassword,
            databases,
            DatabaseName(profile),
            schemaLoader);
        if (Environment.GetEnvironmentVariable("DS_UI_CONN_EDIT") is { Length: > 0 })
        {
            dialog.Show(this);
            DebugConnectionDialog = dialog;
            return;
        }

        var result = await dialog.ShowDialog<ConnectDialog.ConnectionEditResult?>(this);
        if (result?.Profile is not { } edited)
        {
            return;
        }

        try
        {
            var store = ConnectionStore.Default;
            store.Save(
                ToSaved(edited, saved.Id) with { SavePassword = edited.SavePassword },
                sshPassword: edited.Tunnel?.Password,
                proxyPassword: edited.Proxy?.Password,
                saveDatabasePassword: edited.SavePassword);

            if (!saved.Name.Equals(edited.Name, StringComparison.OrdinalIgnoreCase))
            {
                if (_settings.HiddenSchemas.Remove(saved.Name, out var hidden))
                {
                    _settings.HiddenSchemas[edited.Name] = hidden;
                    _settings.Save();
                }
            }

            if (result.HiddenSchemas is not null)
            {
                PersistHiddenSchemas(edited.Name, result.HiddenSchemas);
            }

            var wasActive = saved.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase);
            if (_openSessions.Remove(saved.Name, out var oldSession))
            {
                try
                {
                    await oldSession.DisposeAsync();
                }
                catch
                {
                    // 旧会话关不掉不影响保存后的重连
                }
            }

            _openProfiles.Remove(saved.Name);
            if (wasActive)
            {
                _session = null;
                _connectionName = edited.Name;
                await ConnectAsync(edited);
            }
            else
            {
                if (_session is not null)
                {
                    await _tree.LoadAsync(_session, _connectionName, SavedConnections(), _hiddenSchemas, hidden => _ = ApplyHiddenSchemasAsync(hidden));
                    SyncTreeConnectionStates();
                }
                else
                {
                    _tree.ShowSavedConnections(SavedConnections());
                }

                SetStatus("连接已更新：" + edited.Name);
            }
        }
        catch (ProviderException ex)
        {
            SetStatus("保存连接失败：" + ex.Message, error: true);
        }
    }

    /// <summary>选择这条连接显示哪些 schema；未连接时临时开会话读列表，读完就关。</summary>
    private async Task ChooseSchemasAsync(SavedConnection saved)
    {
        IDbSession? session = null;
        var temporary = false;
        try
        {
            if (saved.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase))
            {
                session = _session;
            }
            else
            {
                _openSessions.TryGetValue(saved.Name, out session);
            }

            if (session is null)
            {
                session = await OpenWithTimeoutAsync(ConnectionStore.Default.ToProfile(saved.Name));
                temporary = true;
            }

            var containers = await session.GetContainersAsync(CancellationToken.None);
            var all = containers
                .Where(static container => !container.Name.StartsWith("pg_toast", StringComparison.OrdinalIgnoreCase))
                .Select(static container => container.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(static name => name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var hidden = await SchemaPickerWindow.ShowAsync(this, saved.Name, all, HiddenSchemasFor(saved.Name));
            if (hidden is null)
            {
                return;
            }

            PersistHiddenSchemas(saved.Name, hidden);
            if (saved.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase) && _session is not null)
            {
                _hiddenSchemas = hidden;
                if (_tree.SavedNodeForTest(saved.Name) is { } activeNode)
                {
                    await _tree.LoadConnectionAsync(_session, activeNode, hidden);
                }

                SyncTreeConnectionStates();
            }
            else if (!temporary && _tree.SavedNodeForTest(saved.Name) is { } node)
            {
                await _tree.LoadConnectionAsync(session, node, hidden);
                _tree.SetConnectionState(saved.Name, TreeConnectionState.Connected);
            }

            SetStatus(hidden.Count == 0 ? "已显示全部 schema" : "已隐藏 " + hidden.Count + " 个 schema");
        }
        catch (ProviderException ex)
        {
            SetStatus("读取 schema 失败：" + ex.Message, error: true);
        }
        finally
        {
            if (temporary && session is not null)
            {
                await session.DisposeAsync();
            }
        }
    }

    /// <summary>隐藏集合按连接名写到设置；供 schema 选择器与右键隐藏共用。</summary>
    private void PersistHiddenSchemas(string connectionName, IReadOnlyList<string> hidden)
    {
        if (hidden.Count == 0)
        {
            _settings.HiddenSchemas.Remove(connectionName);
        }
        else
        {
            _settings.HiddenSchemas[connectionName] = hidden.ToList();
        }

        _settings.Save();
    }

    private static bool CanEditSchema(IDbSession session) =>
        session is { ReadOnly: false } && session.Descriptor.Has(Capabilities.SchemaEdit);

    private async Task RenameContainerAsync(IDbSession session, string container)
    {
        if (!CanEditSchema(session) || !session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前连接不支持重命名 schema", error: true);
            return;
        }

        var next = await PromptWindow.ShowAsync(this, "重命名模式", "新的模式名", container, "重命名");
        if (next is null || next.Equals(container, StringComparison.Ordinal))
        {
            return;
        }

        await ExecuteDdlAsync(
            session,
            "alter schema " + Quote(container) + " rename to " + Quote(next),
            "模式已重命名：" + container + " → " + next);
    }

    private async Task DropContainerAsync(IDbSession session, string container)
    {
        if (!CanEditSchema(session) || !session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前连接不支持删除 schema", error: true);
            return;
        }

        var confirmed = await DropConfirmWindow.ShowAsync(
            this,
            "删除模式",
            "确认删除这个模式？",
            container,
            "会连同模式里的表、视图、函数一起删除，且不能撤销。");
        if (!confirmed)
        {
            return;
        }

        await ExecuteDdlAsync(
            session,
            "drop schema " + Quote(container) + " cascade",
            "模式已删除：" + container);
    }

    private async Task DropTriggerInteractiveAsync(IDbSession session, ObjectRef reference)
    {
        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持触发器", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持删除触发器", error: true);
            return;
        }

        var result = await session.ExecuteWithParametersAsync(
            """
            select c.relname
            from pg_trigger t
            join pg_class c on c.oid = t.tgrelid
            join pg_namespace n on n.oid = c.relnamespace
            where n.nspname = @p1 and t.tgname = @p2 and not t.tgisinternal
            """,
            new object?[] { reference.Container, reference.Name },
            DataSurf.Abstractions.SqlParameterStyle.Named,
            CancellationToken.None);
        var tables = result.Rows.Select(static row => row[0]?.ToString() ?? string.Empty)
            .Where(static name => name.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (tables.Length != 1)
        {
            SetStatus(tables.Length == 0
                ? "找不到触发器：" + reference.Name
                : "存在多个同名触发器，请先在修改对话框确认表：" + reference.Name,
                error: true);
            return;
        }

        var confirmed = await DropConfirmWindow.ShowAsync(
            this,
            "删除触发器",
            "确认删除这个触发器？",
            reference.Container + "." + tables[0] + "." + reference.Name,
            "触发器会被删除，不会影响表和函数本身。");
        if (!confirmed)
        {
            return;
        }

        await ExecuteDdlAsync(
            session,
            "drop trigger " + Quote(reference.Name) + " on " + Quote(reference.Container) + "." + Quote(tables[0]),
            "触发器已删除：" + reference.Name);
    }

    private async Task CreateTriggerInteractiveAsync(string? requestedSchema = null)
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持触发器", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持新建触发器", error: true);
            return;
        }

        var schema = requestedSchema ?? _tree.SelectedObject?.Container ?? _currentSchema;
        var created = await TriggerEditorWindow.ShowCreateAsync(this, session, schema, OpenSqlInConsole);
        if (!created)
        {
            return;
        }

        SetStatus("触发器已创建：" + schema);
        await ReloadTreeAsync();
    }

    private async Task ModifyTriggerInteractiveAsync(IDbSession session, ObjectRef reference)
    {
        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持触发器", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持修改触发器", error: true);
            return;
        }

        var changed = await TriggerEditorWindow.ShowModifyAsync(
            this,
            session,
            reference.Container,
            reference.Name,
            null,
            OpenSqlInConsole);
        if (!changed)
        {
            return;
        }

        SetStatus("触发器已修改：" + reference.Name);
        await ReloadTreeAsync();
    }

    private async Task CreateTypeInteractiveAsync(string? requestedSchema, string kind)
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase) || !CanEditSchema(session))
        {
            SetStatus("当前连接不支持新建类型", error: true);
            return;
        }

        var schema = string.IsNullOrWhiteSpace(requestedSchema)
            ? _tree.SelectedObject?.Container ?? _currentSchema
            : requestedSchema;
        var created = await TypeEditorWindow.ShowCreateAsync(this, session, schema, kind, OpenSqlInConsole);
        if (!created)
        {
            return;
        }

        SetStatus("类型已创建");
        await ReloadTreeAsync();
    }

    private async Task ModifyTypeInteractiveAsync(IDbSession session, ObjectRef reference)
    {
        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase) || !CanEditSchema(session))
        {
            SetStatus("当前连接不支持修改类型", error: true);
            return;
        }

        var changed = await TypeEditorWindow.ShowModifyAsync(
            this,
            session,
            reference.Container,
            reference.Name,
            reference.Kind,
            OpenSqlInConsole);
        if (changed)
        {
            SetStatus("类型已修改：" + reference.Name);
            await ReloadTreeAsync();
        }
    }

    private async Task DropTypeInteractiveAsync(IDbSession session, ObjectRef reference)
    {
        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase) || !CanEditSchema(session))
        {
            SetStatus("当前连接不支持删除类型", error: true);
            return;
        }

        var domain = reference.Kind.Equals("domain", StringComparison.OrdinalIgnoreCase);
        var confirmed = await DropConfirmWindow.ShowAsync(
            this,
            domain ? "删除域" : "删除类型",
            "确认删除这个" + (domain ? "域" : "类型") + "？",
            reference.Container + "." + reference.Name,
            "如果列、函数或其他对象仍在使用它，PostgreSQL 会拒绝删除。");
        if (!confirmed)
        {
            return;
        }

        await ExecuteDdlAsync(
            session,
            "drop " + (domain ? "domain " : "type ") + Quote(reference.Container) + "." + Quote(reference.Name),
            (domain ? "域" : "类型") + "已删除：" + reference.Name);
    }

    private async Task ShowRoleManagerAsync(IDbSession session)
    {
        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持角色管理", error: true);
            return;
        }

        await RoleManagerWindow.ShowAsync(this, session);
        await ReloadTreeAsync();
    }

    private async Task CreateSchemaInteractiveAsync()
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase) || !CanEditSchema(session))
        {
            SetStatus("当前连接不支持新建模式", error: true);
            return;
        }

        var created = await SchemaEditorWindow.ShowCreateAsync(this, session, OpenSqlInConsole);
        if (!created)
        {
            return;
        }

        SetStatus("模式已创建");
        await ReloadTreeAsync();
    }

    private async Task CreateTableInteractiveAsync(string? requestedSchema = null)
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (session.Descriptor.Id.Equals("redis", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源没有表结构", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持新建表", error: true);
            return;
        }

        var schema = requestedSchema ?? _tree.SelectedObject?.Container ?? _currentSchema;
        var created = await TableEditorWindow.ShowCreateAsync(
            this,
            session,
            schema,
            OpenSqlInConsole);
        if (!created)
        {
            return;
        }

        SetStatus("表已创建：" + schema);
        await ReloadTreeAsync();
        await RefreshDatabaseListAsync();
        AppendOutput("表已创建（schema " + schema + "）");
    }

    private async Task CreateDatabaseInteractiveAsync()
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持新建数据库", error: true);
            return;
        }

        if (session.ReadOnly)
        {
            SetStatus("连接为只读，不能新建数据库", error: true);
            return;
        }

        var created = await DatabaseEditorWindow.ShowCreateAsync(this, session, OpenSqlInConsole);
        if (!created)
        {
            return;
        }

        SetStatus("数据库已创建");
        _databaseListLoaded = false;
        await RefreshDatabaseListAsync();
        AppendOutput("数据库已创建（当前连接仍停留在原库）");
    }

    private async Task ModifyDatabaseInteractiveAsync()
    {
        var session = _session;
        var profile = _profile;
        if (session is null || profile is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持修改数据库属性", error: true);
            return;
        }

        if (session.ReadOnly)
        {
            SetStatus("连接为只读，不能修改数据库", error: true);
            return;
        }

        var database = DatabaseName(profile);
        if (string.IsNullOrWhiteSpace(database))
        {
            SetStatus("当前连接没有数据库名", error: true);
            return;
        }

        var changed = await DatabaseEditorWindow.ShowModifyAsync(this, session, database, OpenSqlInConsole);
        if (!changed)
        {
            return;
        }

        SetStatus("数据库属性已更新：" + database);
        _databaseListLoaded = false;
        await RefreshDatabaseListAsync();
        await ReloadTreeAsync();
    }

    private async Task ModifySchemaInteractiveAsync(IDbSession session, string schema)
    {
        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持修改模式", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持修改模式", error: true);
            return;
        }

        var changed = await SchemaEditorWindow.ShowModifyAsync(this, session, schema, OpenSqlInConsole);
        if (!changed)
        {
            return;
        }

        SetStatus("模式已修改：" + schema);
        await ReloadTreeAsync();
    }

    private async Task CreateRoutineInteractiveAsync(string? requestedSchema, bool procedure)
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持函数或过程", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持新建函数或过程", error: true);
            return;
        }

        var schema = requestedSchema ?? _tree.SelectedObject?.Container ?? _currentSchema;
        var created = await RoutineEditorWindow.ShowCreateAsync(
            this,
            session,
            schema,
            procedure,
            OpenSqlInConsole);
        if (!created)
        {
            return;
        }

        SetStatus((procedure ? "过程已创建：" : "函数已创建：") + schema);
        await ReloadTreeAsync();
    }

    private async Task ModifyRoutineInteractiveAsync(IDbSession session, ObjectRef reference)
    {
        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持函数或过程", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持修改函数或过程", error: true);
            return;
        }

        var procedure = reference.Kind.Equals("procedure", StringComparison.OrdinalIgnoreCase);
        var changed = await RoutineEditorWindow.ShowModifyAsync(
            this,
            session,
            reference.Container,
            reference.Name,
            procedure,
            OpenSqlInConsole);
        if (!changed)
        {
            return;
        }

        SetStatus((procedure ? "过程已修改：" : "函数已修改：") + reference.Name);
        await ReloadTreeAsync();
    }

    private async Task CreateSequenceInteractiveAsync(string? requestedSchema = null)
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持序列", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持新建序列", error: true);
            return;
        }

        var schema = requestedSchema ?? _tree.SelectedObject?.Container ?? _currentSchema;
        var created = await SequenceEditorWindow.ShowCreateAsync(this, session, schema, OpenSqlInConsole);
        if (!created)
        {
            return;
        }

        SetStatus("序列已创建：" + schema);
        await ReloadTreeAsync();
        AppendOutput("序列已创建（schema " + schema + "）");
    }

    private async Task ModifySequenceInteractiveAsync(IDbSession session, ObjectRef reference)
    {
        if (!session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持序列", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持修改序列", error: true);
            return;
        }

        var changed = await SequenceEditorWindow.ShowModifyAsync(
            this,
            session,
            reference.Container,
            reference.Name,
            OpenSqlInConsole);
        if (!changed)
        {
            return;
        }

        SetStatus("序列已修改：" + reference.Name);
        await ReloadTreeAsync();
    }

    private async Task CreateViewInteractiveAsync(string? requestedSchema = null)
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (session.Descriptor.Id.Equals("redis", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源没有视图", error: true);
            return;
        }

        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持新建视图", error: true);
            return;
        }

        var schema = requestedSchema ?? _tree.SelectedObject?.Container ?? _currentSchema;
        var created = await ViewEditorWindow.ShowCreateAsync(
            this,
            session,
            schema,
            OpenSqlInConsole);
        if (!created)
        {
            return;
        }

        SetStatus("视图已创建：" + schema);
        await ReloadTreeAsync();
        AppendOutput("视图已创建（schema " + schema + "）");
    }

    private async Task ModifyViewInteractiveAsync(IDbSession session, ObjectRef reference)
    {
        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持修改视图", error: true);
            return;
        }

        var changed = await ViewEditorWindow.ShowModifyAsync(
            this,
            session,
            reference.Container,
            reference.Name,
            OpenSqlInConsole);
        if (!changed)
        {
            return;
        }

        SetStatus("视图已修改：" + reference.Name);
        await ReloadTreeAsync();
    }

    private async Task RenameObjectAsync(IDbSession session, ObjectRef reference)
    {
        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持修改对象", error: true);
            return;
        }

        var isView = reference.Kind.Equals("view", StringComparison.OrdinalIgnoreCase);
        if (isView && !session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("当前数据源不支持重命名视图", error: true);
            return;
        }

        var next = await PromptWindow.ShowAsync(
            this,
            isView ? "重命名视图" : "重命名表",
            "新名称",
            reference.Name,
            "重命名");
        if (next is null || next.Equals(reference.Name, StringComparison.Ordinal))
        {
            return;
        }

        await ExecuteDdlAsync(
            session,
            "alter " + (isView ? "view" : "table") + " " + Qualified(reference) + " rename to " + Quote(next),
            (isView ? "视图已重命名：" : "表已重命名：") + reference.Name + " → " + next);
    }

    private async Task DropObjectAsync(IDbSession session, ObjectRef reference)
    {
        if (!CanEditSchema(session))
        {
            SetStatus("当前连接不支持修改对象", error: true);
            return;
        }

        var isView = reference.Kind.Equals("view", StringComparison.OrdinalIgnoreCase);
        var isSequence = reference.Kind.Equals("sequence", StringComparison.OrdinalIgnoreCase);
        var title = isSequence ? "删除序列" : isView ? "删除视图" : "删除表";
        var question = isSequence ? "确认删除这个序列？" : isView ? "确认删除这个视图？" : "确认删除这张表？";
        var warning = isSequence
            ? "序列对象会被删除；如果仍被列的默认值引用，数据库会拒绝删除。"
            : isView
                ? "视图定义会被删除，底层表不受影响。"
                : "表里的数据和索引会一起删除，且不能撤销。";
        var confirmed = await DropConfirmWindow.ShowAsync(
            this,
            title,
            question,
            reference.Container + "." + reference.Name,
            warning);
        if (!confirmed)
        {
            return;
        }

        await ExecuteDdlAsync(
            session,
            "drop " + (isSequence ? "sequence" : isView ? "view" : "table") + " " + Qualified(reference),
            (isSequence ? "序列已删除：" : isView ? "视图已删除：" : "表已删除：") + reference.Name);
    }

    private async Task ExecuteDdlAsync(IDbSession session, string sql, string done)
    {
        try
        {
            await session.ExecuteAsync(sql, CancellationToken.None);
            SetStatus(done);
            AppendOutput(sql);
            await ReloadConnectionAsync(session);
        }
        catch (ProviderException ex)
        {
            SetStatus("执行失败：" + ex.Message, error: true);
            AppendOutput("DDL 失败：" + sql + " · " + ex.Message);
        }
    }

    /// <summary>DDL 后只重载这条连接对应的子树，不重建别的连接。</summary>
    private async Task ReloadConnectionAsync(IDbSession session)
    {
        var name = _openSessions.FirstOrDefault(pair => ReferenceEquals(pair.Value, session)).Key;
        if (name is null && ReferenceEquals(_session, session))
        {
            name = _connectionName;
        }

        if (name is null)
        {
            return;
        }

        if (_tree.SavedNodeForTest(name) is { } node)
        {
            await _tree.LoadConnectionAsync(session, node, HiddenSchemasFor(name));
            _tree.SetConnectionState(name, TreeConnectionState.Connected);
        }

        if (!ReferenceEquals(_session, session))
        {
            return;
        }

        try
        {
            var container = await PickContainerAsync(session);
            _schema = await SchemaSnapshot.LoadAsync(session, container, 500, CancellationToken.None);
            _breadcrumb.Text = "Database > " + name + " > " + DatabaseName(_profile ?? new ConnectionProfile(session.Descriptor.Id, name, string.Empty)) + " > " + container;
            _infoLabel.Text = _schema.TableCount + " 表 / " + _schema.ColumnCount + " 列";
        }
        catch (ProviderException)
        {
            // 结构变了但快照刷新失败，不影响树已经刷新
        }
    }

    private static string Qualified(ObjectRef reference) =>
        Quote(reference.Container) + "." + Quote(reference.Name);

    private static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static SavedConnection ToSaved(ConnectionProfile profile, string id) =>
        new(
            id,
            profile.Name,
            profile.ProviderId,
            profile.ConnectionString,
            profile.Environment,
            profile.ReadOnly,
            profile.Tunnel,
            false,
            profile.Tls,
            profile.Proxy,
            profile.AllowAgent,
            profile.ConnectTimeoutSeconds,
            profile.CommandTimeoutSeconds,
            profile.TimeZone,
            profile.SavePassword);

    private SavedConnection? CurrentSavedConnection() =>
        SavedConnections().FirstOrDefault(
            connection => connection.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase));

    private async Task EditCurrentConnectionAsync()
    {
        if (CurrentSavedConnection() is not { } saved)
        {
            SetStatus("先连接一个已保存的数据源", error: true);
            return;
        }

        await EditConnectionAsync(saved);
    }

    private async Task ChooseCurrentSchemasAsync()
    {
        if (CurrentSavedConnection() is not { } saved)
        {
            SetStatus("先连接一个已保存的数据源", error: true);
            return;
        }

        await ChooseSchemasAsync(saved);
    }

    private async Task ShowConnectAsync()
    {
        var result = await ConnectDialog.ShowAsync(
            this,
            _providers,
            "postgres",
            existingNames: SavedConnections().Select(static c => c.Name).ToArray());
        if (result?.Profile is not { } profile)
        {
            return;
        }

        await ConnectAsync(profile with { ReadOnly = _readOnly.IsChecked == true });
    }

    /// <summary>首次连接未知主机的报错，用来决定是否弹出指纹确认。</summary>
    private static bool IsUnknownHost(string message) =>
        message.Contains("主机指纹", StringComparison.Ordinal) && message.Contains("未确认", StringComparison.Ordinal);

    /// <summary>连接按设置里的超时取消，避免地址黑洞时一直转。</summary>
    private async Task<IDbSession> OpenWithTimeoutAsync(ConnectionProfile profile)
    {
        var seconds = profile.ConnectTimeoutSeconds ?? _settings.ConnectTimeoutSeconds;
        using var timeout = new CancellationTokenSource();
        if (seconds > 0)
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
        }

        try
        {
            return await _host.OpenAsync(profile, timeout.Token);
        }
        catch (OperationCanceledException)
        {
            throw new ProviderException(
                ProviderErrorKind.Timeout,
                "连接超时（" + seconds + " 秒）：" + profile.Name + "，检查地址、网络与跳板机");
        }
    }

    /// <summary>当前会话实际连到的数据库名；SQLite 取文件名，Redis 取库号。</summary>
    private static string DatabaseName(ConnectionProfile profile)
    {
        if (profile.ProviderId.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
        {
            var file = ConnectionValue(profile.ConnectionString, "Data Source");
            return string.IsNullOrWhiteSpace(file) ? "main" : Path.GetFileNameWithoutExtension(file);
        }

        if (profile.ProviderId.Equals("redis", StringComparison.OrdinalIgnoreCase))
        {
            var database = profile.ConnectionString
                .Split(',')
                .Select(static part => part.Split('=', 2))
                .FirstOrDefault(static pair => pair.Length == 2
                                               && pair[0].Trim().Equals("defaultDatabase", StringComparison.OrdinalIgnoreCase));
            return "db" + (database is { Length: 2 } ? database[1].Trim() : "0");
        }

        return ConnectionValue(profile.ConnectionString, "Database") ?? "postgres";
    }

    private static string? ConnectionValue(string connection, string key)
    {
        foreach (var part in connection.Split(';'))
        {
            var pair = part.Split('=', 2);
            if (pair.Length == 2 && pair[0].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                return pair[1].Trim();
            }
        }

        return null;
    }

    /// <summary>工具条上的库名与页签提示一起换，避免查错库还不知道。</summary>
    private void SetDatabaseContext(ConnectionProfile profile)
    {
        var database = DatabaseName(profile);
        _databaseLabel.Text = database;
        _databaseLabel.Foreground = Palette.Text;
        _windowDatabaseLabel.Text = database;
        _windowDatabaseLabel.Foreground = Palette.TextStrong;
        _databaseNames = _databaseNames.Count == 0 ? new[] { database } : _databaseNames;
        UpdateDatabaseChipTip();
    }

    private void UpdateDatabaseChipTip()
    {
        if (_profile is null)
        {
            ToolTip.SetTip(_databaseChip, "还没有连接数据源，点这里选择");
            if (_windowDatabaseChip is not null)
            {
                ToolTip.SetTip(_windowDatabaseChip, "还没有连接数据源，点这里选择");
            }

            return;
        }

        var tip = _connectionName + " → " + DatabaseName(_profile) + " / " + _currentSchema
                  + "；点这里切换数据源、数据库或当前 schema";
        ToolTip.SetTip(_databaseChip, tip);
        if (_windowDatabaseChip is not null)
        {
            ToolTip.SetTip(_windowDatabaseChip, tip);
        }
    }

    private async Task ConnectAsync(ConnectionProfile profile, bool remember = true)
    {
        await DisconnectAsync();
        _tree.SetConnectionState(profile.Name, TreeConnectionState.Connecting);
        SetStatus("连接中：" + profile.Name);

        try
        {
            _session = await OpenWithTimeoutAsync(profile);
        }
        catch (ProviderException ex) when (IsUnknownHost(ex.Message) && profile.Tunnel is { } tunnel)
        {
            // 首次连接未知跳板机：把指纹摆出来让人确认，确认后才写入已知主机
            var accepted = await ConfirmWindow.ShowAsync(
                this,
                "主机指纹未确认",
                "首次连接 " + tunnel.Host + ":" + tunnel.Port + "，确认指纹无误后再继续。",
                ex.Message);
            if (!accepted)
            {
                _tree.SetConnectionState(profile.Name, TreeConnectionState.Failed);
                SetStatus("已取消：主机指纹未确认", error: true);
                return;
            }

            try
            {
                _session = await OpenWithTimeoutAsync(
                    profile with { Tunnel = tunnel with { AcceptUnknownHostKey = true } });
            }
            catch (ProviderException retry)
            {
                _tree.SetConnectionState(profile.Name, TreeConnectionState.Failed);
                SetStatus("连接失败：" + retry.Message, error: true);
                return;
            }
        }
        catch (ProviderException ex)
        {
            _tree.SetConnectionState(profile.Name, TreeConnectionState.Failed);
            SetStatus("连接失败：" + ex.Message, error: true);
            return;
        }
        catch (Exception ex)
        {
            _tree.SetConnectionState(profile.Name, TreeConnectionState.Failed);
            SetStatus("连接失败：" + ex.GetType().Name + "：" + ex.Message, error: true);
            return;
        }

        var descriptor = _session.Descriptor;
        _profile = profile;
        _openSessions[profile.Name] = _session;
        _openProfiles[profile.Name] = profile;
        ResultGridView.DisplayTimeZone = ResolveTimeZone(profile.TimeZone ?? _settings.TimeZone);
        _tunneled = _session as DataSurf.Core.Tunneling.TunneledSession;
        _reconnect.IsVisible = false;
        _connectionName = profile.Name;
        _hiddenSchemas = HiddenSchemasFor(profile.Name);
        _extraSearchEntries.Clear();
        _databaseListLoaded = false;
        _tabTitle.Text = DatabaseName(profile) + " [" + profile.Name + "]";
        _tabBrand.Content = ProviderBrand.View(descriptor.Id, 14);
        SetDatabaseContext(profile);
        _environment = profile.Environment;
        _sessionId = Guid.NewGuid().ToString("N");
        _sessionStarted = DateTimeOffset.Now;
        DataSurf.Core.Diagnostics.Log.Info("connect", "connected", 0, profile.Name + " " + profile.ProviderId);
        _pipeline = new ExecutionPipeline(
            _environment,
            audit: AuditStore.Default,
            connectionName: profile.Name,
            sessionId: _sessionId);
        _envBadge.IsVisible = IsProduction;

        if (remember)
        {
            RememberConnection(profile);
        }
        await _tree.LoadAsync(_session, profile.Name, SavedConnections(), _hiddenSchemas, hidden => _ = ApplyHiddenSchemasAsync(hidden));
        SyncTreeConnectionStates();
        SetStatus("已连接，正在载入元数据…");

        var session = _session;
        var container = await PickContainerAsync(session);
        _currentSchema = container;
        UpdateDatabaseChipTip();
        var snapshot = await SchemaSnapshot.LoadAsync(session, container, 500, CancellationToken.None);
        _schema = snapshot;

        _breadcrumb.Text = "Database > " + profile.Name + " > " + DatabaseName(profile) + " > " + container;
        if (profile.Tunnel is { } tunnelPath)
        {
            _breadcrumb.Text += " · 经 SSH 隧道 " + tunnelPath.Host + ":" + tunnelPath.Port;
        }
        else if (profile.Proxy is { Kind: not ProxyKind.None } proxyPath)
        {
            _breadcrumb.Text += " · 经代理 " + proxyPath.Host + ":" + proxyPath.Port;
        }
        _infoLabel.Text = snapshot.TableCount + " 表 / " + snapshot.ColumnCount + " 列";
        SetStatus("已连接 · 打字即检查，输入字母或点号自动补全");
        UpdateTransactionBar();
        AppendOutput("已连接 " + descriptor.DisplayName + " · " + container + " · " + snapshot.TableCount + " 表 / " + snapshot.ColumnCount + " 列 · 元数据 "
                     + snapshot.LoadedIn.TotalMilliseconds.ToString("F0") + " ms");
        RunDiagnostics(silent: true);
        _ = RefreshDatabaseListAsync();
    }

    /// <summary>
    /// M1 只取一个容器做元数据快照：优先 public，其次第一个非系统 schema。
    /// PG 的容器列表里混着 pg_toast_temp_* 这类临时 schema，直接取第一个会拿到空的。
    /// </summary>
    private static async Task<string> PickContainerAsync(IDbSession session)
    {
        var containers = await session.GetContainersAsync(CancellationToken.None);
        if (containers.Count == 0)
        {
            return string.Empty;
        }

        var preferred = containers.FirstOrDefault(static c => c.Name.Equals("public", StringComparison.OrdinalIgnoreCase));
        if (preferred is not null)
        {
            return preferred.Name;
        }

        var usable = containers.FirstOrDefault(static c =>
            !c.Name.StartsWith("pg_", StringComparison.OrdinalIgnoreCase)
            && !c.Name.Equals("information_schema", StringComparison.OrdinalIgnoreCase));

        return (usable ?? containers[0]).Name;
    }

    private async Task DisconnectAsync()
    {
        if (_session is null && _openSessions.Count == 0)
        {
            return;
        }

        var closing = new HashSet<IDbSession>(_openSessions.Values);
        if (_session is not null)
        {
            closing.Add(_session);
        }

        foreach (var session in closing)
        {
            try
            {
                await session.DisposeAsync();
            }
            catch
            {
                // 关闭失败不阻断后续重连
            }
        }

        _openSessions.Clear();
        _openProfiles.Clear();
        _session = null;
        _profile = null;
        ResultGridView.DisplayTimeZone = ResolveTimeZone(_settings.TimeZone);
        _tunneled = null;
        _reconnect.IsVisible = false;
        _schema = SchemaSnapshot.Empty;
        _environment = null;
        WriteSessionSummary();
        _pipeline = new ExecutionPipeline();
        _envBadge.IsVisible = false;
        _grid.SetResult(null);
        ResetPagingState();
        _resultSummary.Text = string.Empty;
        _resultFlags.Text = string.Empty;
        _tabTitle.Text = "DataSurf";
        _tabBrand.Content = Icons.View("database", 13);
        _databaseLabel.Text = "未连接";
        _databaseLabel.Foreground = Palette.Muted;
        _windowDatabaseLabel.Text = "未连接";
        _windowDatabaseLabel.Foreground = Palette.Muted;
        _databaseNames = Array.Empty<string>();
        _databaseListLoaded = false;
        _schemaNames = Array.Empty<string>();
        _currentSchema = "public";
        ToolTip.SetTip(_databaseChip, "还没有连接数据源，点这里选择");
        if (_windowDatabaseChip is not null)
        {
            ToolTip.SetTip(_windowDatabaseChip, "还没有连接数据源，点这里选择");
        }
        _infoLabel.Text = string.Empty;
        _tree.ShowSavedConnections(SavedConnections());
        AppendOutput("已断开连接");
        UpdateTransactionBar();
    }

    private async Task ExecuteAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (_busy)
        {
            _execution?.Cancel();
            return;
        }

        _busy = true;
        _execution = new CancellationTokenSource();
        SetRunning(true);
        var token = _execution.Token;
        var execution = _execution;
        _commandTimedOut = false;
        var timeoutSeconds = _profile?.CommandTimeoutSeconds ?? _settings.CommandTimeoutSeconds;
        Timer? deadline = null;
        if (timeoutSeconds > 0)
        {
            deadline = new Timer(
                _ =>
                {
                    _commandTimedOut = true;
                    execution.Cancel();
                },
                null,
                TimeSpan.FromSeconds(timeoutSeconds),
                Timeout.InfiniteTimeSpan);
        }

        ShowQueryEditor();
        SetStatus("执行中…");
        AppendOutput("执行：" + Preview(_editor.TextArea.Selection.IsEmpty
            ? _editor.Text ?? string.Empty
            : _editor.TextArea.Selection.GetText()));

        try
        {
            var selection = _editor.TextArea.Selection;
            var executed = selection.IsEmpty ? _editor.Text ?? string.Empty : selection.GetText();
            var statement = selection.IsEmpty
                ? StatementAtCaret(_editor.Text ?? string.Empty, _editor.TextArea.Caret.Offset)
                : executed;
            WarnRisk(selection.IsEmpty ? CurrentStatement() : executed);

            QueryResult result;
            string statementText;
            TimeSpan total;
            ParameterPlan? pagingPlan = null;
            var parameterKeys = SupportsParameters ? ParameterBinder.Describe(statement) : (IReadOnlyList<string>)Array.Empty<string>();
            if (parameterKeys.Count > 0)
            {
                var dialog = new ParameterDialog(parameterKeys);
                dialog.Show(this);
                var inputs = await dialog.Result;
                if (inputs is null)
                {
                    SetStatus("已取消");
                    AppendOutput("参数未填，未执行");
                    return;
                }

                pagingPlan = ParameterBinder.Plan(statement, _session.Descriptor.Id, inputs);
                var parameterOutcome = await _pipeline.RunWithParametersAsync(_session, statement, pagingPlan, token);
                result = parameterOutcome.Result;
                statementText = parameterOutcome.Statement;
                total = parameterOutcome.Total;
            }
            else
            {
                var outcome = selection.IsEmpty
                    ? await _pipeline.RunAtCaretAsync(_session, _editor.Text ?? string.Empty, _editor.TextArea.Caret.Offset, token)
                    : await _pipeline.RunAsync(_session, selection.GetText(), token);
                result = outcome.Result;
                statementText = outcome.Statement;
                total = outcome.Total;
            }

            ApplyResult(result);
            _lastSql = selection.IsEmpty
                ? StatementAtCaret(_editor.Text ?? string.Empty, _editor.TextArea.Caret.Offset)
                : executed;
            // 分批上下文以实际执行的语句为准：参数化时用绑定占位符后的 plan.Sql，下一批按同一套值重新绑定。
            var pagingSourceSql = pagingPlan?.Sql ?? statementText;
            var pagingDecision = QueryPaging.Classify(pagingSourceSql, _session.Dialect);
            _pagingCanPage = pagingDecision.CanPage;
            _pagingReason = pagingDecision.Reason;
            _pagingOriginalSql = pagingSourceSql;
            _pagingLastPageSql = null;
            _pagingEnded = false;
            _pagingPlan = pagingPlan;
            _grid.SetPagingContext(_pagingCanPage, _pagingReason);
            await RefreshEditabilityAsync(_lastSql);

            RecordHistory(statementText, total, ResultRowCount(result));
            DataSurf.Core.Diagnostics.Log.Info("execute", "statement-done", total.TotalMilliseconds);
            SetStatus("执行完成 · " + result.Elapsed.TotalMilliseconds.ToString("F1") + " ms");
            AppendOutput(_resultSummary.Text ?? string.Empty);
        }
        catch (OperationCanceledException)
        {
            if (_commandTimedOut)
            {
                SetStatus("命令超时（" + timeoutSeconds + " 秒），已取消", error: true);
                AppendOutput("命令超时（" + timeoutSeconds + " 秒），已取消");
            }
            else
            {
                SetStatus("已取消");
                AppendOutput("执行已取消");
            }
        }
        catch (ProviderException ex)
        {
            if (_commandTimedOut && ex.Kind == ProviderErrorKind.Cancelled)
            {
                SetStatus("命令超时（" + timeoutSeconds + " 秒），已取消", error: true);
                AppendOutput("命令超时（" + timeoutSeconds + " 秒），已取消");
                RecordHistoryFailure(CurrentStatement(), "命令超时");
                return;
            }

            RecordHistoryFailure(CurrentStatement(), ex.Message);
            _grid.SetResult(null);
            ResetPagingState();
            _resultSummary.Text = string.Empty;
            _resultFlags.Text = string.Empty;
            SetStatus(ex.Message, error: true);
            AppendOutput("失败：" + ex.Message);
            OfferReconnect(ex);
        }
        catch (Exception ex)
        {
            RecordHistoryFailure(CurrentStatement(), ex.Message);
            _grid.SetResult(null);
            ResetPagingState();
            SetStatus(ex.GetType().Name + "：" + ex.Message, error: true);
            AppendOutput("失败：" + ex.GetType().Name + "：" + ex.Message);
            OfferReconnect(ex);
        }
        finally
        {
            _busy = false;
            SetRunning(false);
            deadline?.Dispose();
            _execution?.Dispose();
            _execution = null;
            UpdateTransactionBar();
        }
    }

    /// <summary>整段脚本逐条执行。任何一条失败都停下，前面的语句已经生效，界面如实显示停在哪。</summary>
    private async Task ExecuteScriptAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (_busy)
        {
            SetStatus("已有语句在执行", error: true);
            return;
        }

        _busy = true;
        _execution = new CancellationTokenSource();
        SetRunning(true);
        ShowQueryEditor();
        SetStatus("执行脚本…");
        AppendOutput("执行脚本：" + Preview(_editor.Text ?? string.Empty));

        try
        {
            WarnRisk(_editor.Text ?? string.Empty);
            var outcomes = await _pipeline.RunScriptAsync(_session, _editor.Text ?? string.Empty, _execution.Token);
            ShowScriptResults(outcomes);
            ResetPagingState();

            foreach (var outcome in outcomes)
            {
                RecordHistory(outcome.Statement, outcome.Total, ResultRowCount(outcome.Result));
                AppendOutput(outcome.Result.Elapsed.TotalMilliseconds.ToString("F1") + " ms  " + Preview(outcome.Statement));
            }

            SetStatus("脚本完成 · " + outcomes.Count + " 条");
            ShowResultTab(ResultTab.Data);
        }
        catch (OperationCanceledException)
        {
            SetStatus("已取消");
            AppendOutput("脚本已取消");
        }
        catch (ProviderException ex)
        {
            RecordHistoryFailure(_editor.Text ?? string.Empty, ex.Message);
            SetStatus(ex.Message, error: true);
            AppendOutput("脚本中断：" + ex.Message);
        }
        catch (Exception ex)
        {
            SetStatus(ex.GetType().Name + "：" + ex.Message, error: true);
            AppendOutput("脚本中断：" + ex.GetType().Name + "：" + ex.Message);
        }
        finally
        {
            _busy = false;
            SetRunning(false);
            _execution?.Dispose();
            _execution = null;
            UpdateTransactionBar();
        }
    }

    /// <summary>执行计划只看光标所在的那一条，不跑整段。</summary>
    /// <summary>把一次执行结果铺到界面上：网格、统计、截断标记，顺带复位待提交条。</summary>
    private void ApplyResult(QueryResult result)
    {
        _scriptResults.Clear();
        _scriptSelections.Clear();
        _activeScriptResult = -1;
        UpdateResultSetStrip();
        ShowResultInGrid(result);
    }

    /// <summary>脚本结果多于一条时，在结果区上方排一行结果集切换。</summary>
    private void ShowScriptResults(IReadOnlyList<ExecutionOutcome> outcomes)
    {
        _scriptResults.Clear();
        _scriptSelections.Clear();
        for (var index = 0; index < outcomes.Count; index++)
        {
            var result = outcomes[index].Result;
            if (result.Columns.Count == 0)
            {
                continue;
            }

            _scriptResults.Add(("结果 " + (_scriptResults.Count + 1), result));
        }

        if (_scriptResults.Count == 0)
        {
            ApplyResult(outcomes[^1].Result);
            return;
        }

        _activeScriptResult = _scriptResults.Count - 1;
        UpdateResultSetStrip();
        ShowScriptResult(_activeScriptResult);
    }

    private void UpdateResultSetStrip()
    {
        _resultSetStrip.Children.Clear();
        if (_resultSetStripHost is not null)
        {
            _resultSetStripHost.IsVisible = _scriptResults.Count > 1;
        }

        for (var index = 0; index < _scriptResults.Count; index++)
        {
            var captured = index;
            var selected = index == _activeScriptResult;
            var button = new Button
            {
                Content = _scriptResults[index].Label,
                FontSize = 12,
                Padding = new Thickness(9, 2),
                MinHeight = 24,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = selected ? Palette.Accent : Palette.Muted,
            };
            ToolTip.SetTip(button, "切换到 " + _scriptResults[index].Label);
            button.Click += (_, _) => ShowScriptResult(captured);
            _resultSetStrip.Children.Add(new Border
            {
                BorderBrush = selected ? Palette.Accent : Brushes.Transparent,
                BorderThickness = new Thickness(0, 0, 0, 2),
                Child = button,
            });
        }
    }

    private void ShowScriptResult(int index)
    {
        if (index < 0 || index >= _scriptResults.Count)
        {
            return;
        }

        if (_activeScriptResult >= 0)
        {
            _scriptSelections[_activeScriptResult] = _grid.SelectedRowIndex;
        }

        _activeScriptResult = index;
        UpdateResultSetStrip();
        ShowResultInGrid(_scriptResults[index].Result);
        if (_scriptSelections.TryGetValue(index, out var row))
        {
            _grid.RestoreRow(row);
        }

        ShowResultTab(ResultTab.Data);
    }

    /// <summary>Ctrl+G：按当前页的可见行号定位。</summary>
    private async Task GoToRowAsync()
    {
        if (_grid.VisibleRowCount == 0)
        {
            SetStatus("当前结果没有可定位的行", error: true);
            return;
        }

        var text = await PromptWindow.ShowAsync(
            this,
            "转到行",
            "行号（1 - " + _grid.VisibleRowCount + "）",
            string.Empty,
            "转到",
            "只在本页已加载并显示的行里定位，不重新查库。");
        if (text is null)
        {
            return;
        }

        if (!int.TryParse(text, out var number) || !_grid.GoToRow(number))
        {
            SetStatus("行号超出范围：1 - " + _grid.VisibleRowCount, error: true);
            return;
        }

        SetStatus("已定位到第 " + number + " 行");
    }

    private void ShowResultInGrid(QueryResult result)
    {
        _grid.ClearLocalView();
        _querySortIndex = -1;
        _querySortDesc = false;
        _grid.SetResult(result);
        UpdateEditBar();
        _resultBaseSummary = result.Columns.Count > 0
            ? result.Rows.Count + " 行 · " + result.Columns.Count + " 列 · "
              + result.Elapsed.TotalMilliseconds.ToString("F1") + " ms"
            : "影响 " + result.AffectedRows + " 行 · "
              + result.Elapsed.TotalMilliseconds.ToString("F1") + " ms";
        _resultFlags.Text = result.Truncated ? "已截断" : string.Empty;
        UpdateResultSummary();
    }

    /// <summary>清空分批取数的上下文；换结果、断连或失败时调用。</summary>
    private void ResetPagingState()
    {
        _pagingCanPage = false;
        _pagingReason = null;
        _pagingOriginalSql = string.Empty;
        _pagingLastPageSql = null;
        _pagingEnded = false;
        _pagingPlan = null;
    }

    /// <summary>从服务器取下一批：offset=已加载行数，重新查库后追加到现有行集合。</summary>
    private async Task FetchNextBatchAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (_busy)
        {
            SetStatus("已有语句在执行", error: true);
            return;
        }

        if (!_pagingCanPage)
        {
            SetStatus(string.IsNullOrWhiteSpace(_pagingReason) ? "当前结果不支持分批取数" : _pagingReason, error: true);
            return;
        }

        if (_pagingEnded)
        {
            SetStatus("已经是末页，没有更多行");
            return;
        }

        var dialect = _session.Dialect;
        var offset = _grid.LoadedRowCount;
        var plan = QueryPaging.BuildPlan(_pagingOriginalSql, dialect, QueryPaging.DefaultBatchSize, offset);

        _busy = true;
        _execution = new CancellationTokenSource();
        SetRunning(true);
        var token = _execution.Token;
        var execution = _execution;
        try
        {
            // 参数化时必须为分页语句另建 plan：管道真正执行的是 plan.Sql（text 只用于留痕/风险判定），
            // 沿用首屏 plan 会把原始语句再发一次，导致重复行。值/风格/键沿用首屏绑定。
            var outcome = _pagingPlan is { Values.Count: > 0 }
                ? await _pipeline.RunWithParametersAsync(
                    _session,
                    plan.PageSql,
                    new ParameterPlan(plan.PageSql, _pagingPlan.Values, _pagingPlan.Style, _pagingPlan.Names),
                    token)
                : await _pipeline.RunAsync(_session, plan.PageSql, token);
            var append = _grid.AppendPage(outcome.Result, QueryPaging.DefaultBatchSize);
            if (!append.Ok)
            {
                var reason = append.Reason ?? "下一批结果列结构不一致，拒绝追加";
                SetStatus(reason, error: true);
                AppendOutput("下一批追加失败：" + reason);
                return;
            }

            _pagingLastPageSql = plan.PageSql;
            _pagingEnded = append.Ended;
            var total = _grid.LoadedRowCount;
            var columnCount = _grid.ColumnCount;
            _resultBaseSummary = append.Ended
                ? "已到末页 · 共 " + total + " 行 · " + columnCount + " 列"
                : "已加载 " + total + " 行 · " + columnCount + " 列 · 可继续取下一批";
            _resultFlags.Text = string.Empty;
            _grid.RefreshAggregation();
            UpdateResultSummary();
            SetStatus(append.Ended
                ? "已到末页 · 共 " + total + " 行"
                : "已追加 " + outcome.Result.Rows.Count + " 行 · 共 " + total + " 行");
            AppendOutput("下一批：offset=" + offset + "，取 " + outcome.Result.Rows.Count + " 行");
        }
        catch (OperationCanceledException)
        {
            SetStatus("已取消");
            AppendOutput("取下一批已取消");
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("失败：" + ex.Message);
            OfferReconnect(ex);
        }
        catch (Exception ex)
        {
            SetStatus(ex.GetType().Name + "：" + ex.Message, error: true);
            AppendOutput("失败：" + ex.GetType().Name + "：" + ex.Message);
            OfferReconnect(ex);
        }
        finally
        {
            _busy = false;
            SetRunning(false);
            execution.Dispose();
            if (ReferenceEquals(_execution, execution))
            {
                _execution = null;
            }

            UpdateTransactionBar();
        }
    }

    /// <summary>筛选或本页排序生效时，把命中数与排序方向补在统计后面。</summary>
    private void UpdateResultSummary()
    {
        if (_resultBaseSummary.Length == 0)
        {
            return;
        }

        if (!_grid.HasLocalView)
        {
            _resultSummary.Text = _resultBaseSummary;
            return;
        }

        var text = "本页命中 " + _grid.VisibleRowCount + " / " + _grid.TotalRowCount + " 行";
        if (_querySortIndex >= 0 && _querySortIndex < _grid.ColumnNames.Count)
        {
            text += " · 排序 " + _grid.ColumnNames[_querySortIndex] + (_querySortDesc ? " ↓" : " ↑");
        }

        _resultSummary.Text = text;
    }

    /// <summary>光标所在的那一条语句；光标落在空行上就取最后一条。</summary>
    private static string StatementAtCaret(string document, int caret)
    {
        var statements = StatementSplitter.Split(document);
        foreach (var statement in statements)
        {
            if (caret >= statement.Start && caret <= statement.Start + statement.Length)
            {
                return statement.Slice(document);
            }
        }

        return statements.Count > 0 ? statements[^1].Slice(document) : document;
    }

    private async Task ExplainAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        var document = _editor.Text ?? string.Empty;
        var caret = _editor.TextArea.Caret.Offset;
        var statements = StatementSplitter.Split(document);

        TextRange? target = null;
        foreach (var statement in statements)
        {
            if (caret >= statement.Start && caret <= statement.Start + statement.Length)
            {
                target = statement;
                break;
            }
        }

        if (target is null && statements.Count > 0)
        {
            target = statements[^1];
        }

        if (target is not { } range)
        {
            SetStatus("光标处没有可分析的语句", error: true);
            return;
        }

        var sql = range.Slice(document);
        try
        {
            var plan = await _session.ExplainAsync(sql, CancellationToken.None);
            ShowPlan(sql, plan);
            KeepPlan(sql, plan);
            SetStatus("执行计划 · " + plan.Elapsed.TotalMilliseconds.ToString("F1") + " ms");
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("执行计划失败：" + ex.Message);
        }
    }

    private void ChangeKeywordCase(bool upper)
    {
        var text = _editor.Text ?? string.Empty;
        if (text.Length == 0)
        {
            return;
        }

        var selected = _editor.SelectedText ?? string.Empty;
        var start = selected.Length > 0 ? _editor.SelectionStart : 0;
        var length = selected.Length > 0 ? selected.Length : text.Length;
        var slice = selected.Length > 0 ? selected : text;

        var tokens = SqlLexer.Tokenize(slice);
        var builder = new StringBuilder(slice.Length);
        var cursor = 0;
        var keywords = SqlKeywordSet;
        foreach (var token in tokens.Where(static t => t.Kind == SqlTokenKind.Word))
        {
            builder.Append(slice, cursor, token.Start - cursor);
            var word = token.TextOf(slice);
            builder.Append(keywords.Contains(word.ToUpperInvariant())
                ? upper ? word.ToUpperInvariant() : word.ToLowerInvariant()
                : word);
            cursor = token.Start + token.Length;
        }

        builder.Append(slice, cursor, slice.Length - cursor);
        var result = builder.ToString();
        if (string.Equals(result, slice, StringComparison.Ordinal))
        {
            SetStatus("关键字大小写没有变化");
            return;
        }

        _suppressAutoComplete = true;
        _editor.Document.Replace(start, length, result);
        _editor.SelectionStart = start;
        _editor.SelectionLength = result.Length;
        _suppressAutoComplete = false;
        SetStatus(upper ? "关键字已转大写" : "关键字已转小写");
    }

    private static readonly HashSet<string> SqlKeywordSet = new(StringComparer.OrdinalIgnoreCase)
    {
        "ADD", "ALTER", "AND", "AS", "ASC", "BEGIN", "BETWEEN", "BY", "CASCADE", "CASE",
        "CHECK", "COLUMN", "COMMIT", "CONSTRAINT", "CREATE", "CROSS", "DEFAULT", "DELETE",
        "DESC", "DISTINCT", "DO", "DROP", "ELSE", "END", "EXCEPT", "EXISTS", "FALSE",
        "FETCH", "FOR", "FOREIGN", "FROM", "FULL", "GRANT", "GROUP", "HAVING", "IF",
        "IN", "INDEX", "INNER", "INSERT", "INTERSECT", "INTO", "IS", "JOIN", "KEY",
        "LATERAL", "LEFT", "LIKE", "LIMIT", "NOT", "NULL", "OFFSET", "ON", "OR",
        "ORDER", "OUTER", "PRIMARY", "REFERENCES", "RETURNING", "REVOKE", "RIGHT",
        "ROLLBACK", "SELECT", "SET", "TABLE", "THEN", "TRUE", "UNION", "UNIQUE",
        "UPDATE", "USING", "VALUES", "VIEW", "WHEN", "WHERE", "WITH",
    };

    private async Task CopyQualifiedNameAtCaretAsync()
    {
        var (schema, name) = IdentifierAtCaret();
        if (name.Length == 0)
        {
            SetStatus("光标处没有可复制的对象名", error: true);
            return;
        }

        var text = string.IsNullOrEmpty(schema) ? name : schema + "." + name;
        var ok = await ClipboardText.SetAsync(this, text);
        SetStatus(ok ? "已复制 " + text : "复制失败：剪贴板不可用");
    }

    /// <summary>把光标处标识符当作对象名，查一次元数据后执行对应的 RENAME。</summary>
    private async Task RenameObjectAtCaretAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        var (schema, name) = IdentifierAtCaret();
        if (name.Length == 0)
        {
            SetStatus("光标处没有可重命名的对象名", error: true);
            return;
        }

        if (schema.Length == 0)
        {
            schema = _currentSchema;
        }

        try
        {
            var found = await _session.ExecuteWithParametersAsync(
                """
                select case c.relkind when 'v' then 'view' when 'm' then 'view' when 'S' then 'sequence' else 'table' end
                from pg_class c join pg_namespace n on n.oid = c.relnamespace
                where n.nspname = @p1 and c.relname = @p2 and c.relkind in ('r','p','v','m','S')
                union all
                select case t.typtype when 'd' then 'domain' else 'type' end
                from pg_type t join pg_namespace n on n.oid = t.typnamespace
                where n.nspname = @p1 and t.typname = @p2 and t.typtype in ('e','d','r')
                limit 1
                """,
                new object?[] { schema, name },
                DataSurf.Abstractions.SqlParameterStyle.Named,
                CancellationToken.None);
            if (found.Rows.Count == 0)
            {
                SetStatus("找不到对象：" + schema + "." + name, error: true);
                return;
            }

            var kind = Convert.ToString(found.Rows[0][0]) ?? "table";
            var newName = await PromptWindow.ShowAsync(
                this,
                "重命名对象",
                "新名称",
                name,
                "重命名",
                "会执行 " + kind + " " + schema + "." + name + " 的重命名语句。");
            if (string.IsNullOrWhiteSpace(newName) || newName.Equals(name, StringComparison.Ordinal))
            {
                return;
            }

            var keyword = kind switch
            {
                "view" => "view",
                "sequence" => "sequence",
                "type" => "type",
                "domain" => "domain",
                _ => "table",
            };
            await ExecuteDdlAsync(
                _session,
                "alter " + keyword + " " + Quote(schema) + "." + Quote(name)
                + " rename to " + Quote(newName.Trim()),
                "已重命名：" + name + " → " + newName.Trim());
        }
        catch (ProviderException ex)
        {
            SetStatus("重命名失败：" + ex.Message, error: true);
        }
    }

    private (string Schema, string Name) IdentifierAtCaret()
    {
        var text = _editor.Text ?? string.Empty;
        if (text.Length == 0)
        {
            return (string.Empty, string.Empty);
        }

        var offset = Math.Clamp(_editor.TextArea.Caret.Offset, 0, text.Length);
        var start = offset;
        while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] is '_' or '.' or '"'))
        {
            start--;
        }

        var end = offset;
        while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] is '_' or '.' or '"'))
        {
            end++;
        }

        var candidate = text[start..end].Trim('"');
        if (candidate.Length == 0)
        {
            return (string.Empty, string.Empty);
        }

        var parts = candidate.Split('.', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2
            ? (parts[^2].Trim('"'), parts[^1].Trim('"'))
            : (string.Empty, parts[^1].Trim('"'));
    }

    private async Task ExplainAnalyzeAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        var document = _editor.Text ?? string.Empty;
        var sql = StatementAtCaret(document, _editor.TextArea.Caret.Offset);
        if (string.IsNullOrWhiteSpace(sql))
        {
            SetStatus("光标处没有可分析的语句", error: true);
            return;
        }

        var analyzeSql = _session.Dialect.ExplainAnalyzeJson(sql.Trim().TrimEnd(';'));
        if (analyzeSql is null)
        {
            SetStatus("该数据源不提供 Analyze 计划（JSON）", error: true);
            AppendOutput("该数据源不提供 Analyze 计划（JSON）：" + Preview(sql));
            return;
        }

        try
        {
            var plan = await _session.ExecuteAsync(
                analyzeSql,
                CancellationToken.None);
            ShowPlan(sql, plan);
            KeepPlan(sql, plan);
            SetStatus("执行计划（Analyze + Buffers）· " + plan.Elapsed.TotalMilliseconds.ToString("F1") + " ms");
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("执行计划失败：" + ex.Message);
        }
    }

    private bool EditorHasFocus => _editor.IsFocused || _editor.TextArea.IsFocused;

    private void DuplicateCurrentLine()
    {
        var document = _editor.Document;
        var line = document.GetLineByNumber(_editor.TextArea.Caret.Line);
        var text = document.GetText(line.Offset, line.Length);
        var insertAt = line.EndOffset;
        document.Insert(insertAt, Environment.NewLine + text);
        _editor.TextArea.Caret.Offset = insertAt + Environment.NewLine.Length + text.Length;
    }

    private void DeleteCurrentLine()
    {
        var document = _editor.Document;
        var line = document.GetLineByNumber(_editor.TextArea.Caret.Line);
        var caret = line.Offset;
        if (document.LineCount == 1)
        {
            document.Remove(0, document.TextLength);
            caret = 0;
        }
        else if (line.LineNumber < document.LineCount)
        {
            document.Remove(line.Offset, line.TotalLength);
        }
        else
        {
            var previous = document.GetLineByNumber(line.LineNumber - 1);
            document.Remove(previous.EndOffset, document.TextLength - previous.EndOffset);
            caret = previous.Offset;
        }

        _editor.TextArea.Caret.Offset = Math.Clamp(caret, 0, document.TextLength);
    }

    private void MoveCurrentLine(bool up)
    {
        var document = _editor.Document;
        var line = document.GetLineByNumber(_editor.TextArea.Caret.Line);
        var column = Math.Max(0, _editor.TextArea.Caret.Offset - line.Offset);
        if (up && line.LineNumber <= 1)
        {
            return;
        }

        if (!up && line.LineNumber >= document.LineCount)
        {
            return;
        }

        var text = document.GetText(line.Offset, line.Length);
        var other = document.GetLineByNumber(line.LineNumber + (up ? -1 : 1));
        var otherText = document.GetText(other.Offset, other.Length);
        var start = up ? other.Offset : line.Offset;
        var end = up ? line.EndOffset : other.EndOffset;
        var replacement = up
            ? text + Environment.NewLine + otherText
            : otherText + Environment.NewLine + text;
        document.Replace(start, end - start, replacement);
        var caret = up
            ? start + Math.Min(column, text.Length)
            : start + otherText.Length + Environment.NewLine.Length + Math.Min(column, text.Length);
        _editor.TextArea.Caret.Offset = Math.Clamp(caret, 0, document.TextLength);
    }

    private void ToggleLineComment()
    {
        var document = _editor.Document;
        var selectionStart = _editor.SelectionStart;
        var selectionLength = _editor.SelectionLength;
        var startLine = document.GetLineByOffset(Math.Clamp(selectionStart, 0, document.TextLength)).LineNumber;
        var endOffset = selectionLength == 0
            ? _editor.TextArea.Caret.Offset
            : Math.Clamp(selectionStart + selectionLength - 1, 0, document.TextLength);
        var endLine = document.GetLineByOffset(endOffset).LineNumber;

        var lines = new List<AvaloniaEdit.Document.DocumentLine>();
        var allCommented = true;
        for (var number = startLine; number <= endLine; number++)
        {
            var line = document.GetLineByNumber(number);
            lines.Add(line);
            var text = document.GetText(line.Offset, line.Length);
            if (text.Length > 0 && !text.StartsWith("--", StringComparison.Ordinal))
            {
                allCommented = false;
            }
        }

        for (var index = lines.Count - 1; index >= 0; index--)
        {
            var line = lines[index];
            var text = document.GetText(line.Offset, line.Length);
            if (allCommented)
            {
                if (text.StartsWith("-- ", StringComparison.Ordinal))
                {
                    document.Remove(line.Offset, 3);
                }
                else if (text.StartsWith("--", StringComparison.Ordinal))
                {
                    document.Remove(line.Offset, 2);
                }
            }
            else if (text.Length > 0)
            {
                document.Insert(line.Offset, "-- ");
            }
        }

        _editor.TextArea.Caret.Offset = Math.Clamp(selectionStart, 0, document.TextLength);
    }

    private void InsertTimestamp()
    {
        var text = "-- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine;
        _editor.Document.Insert(_editor.TextArea.Caret.Offset, text);
    }

    /// <summary>有选区复制选区，没有选区复制光标所在整行。</summary>
    private async Task CopyCurrentLineAsync()
    {
        var text = _editor.SelectionLength > 0
            ? _editor.SelectedText ?? string.Empty
            : _editor.Document.GetText(
                _editor.Document.GetLineByNumber(_editor.TextArea.Caret.Line).Offset,
                _editor.Document.GetLineByNumber(_editor.TextArea.Caret.Line).Length);
        var copied = await ClipboardText.SetAsync(this, text);
        SetStatus(copied ? "已复制 " + text.Length + " 个字符" : "复制失败：剪贴板不可用", error: !copied);
    }

    /// <summary>有选区复制选区，否则复制整行，和 IntelliJ 的 Ctrl+D 一致。</summary>
    private void DuplicateSelectionOrLine()
    {
        if (_editor.SelectionLength > 0)
        {
            var start = _editor.SelectionStart;
            var text = _editor.SelectedText ?? string.Empty;
            _editor.Document.Insert(start + text.Length, text);
            _editor.Select(start + text.Length, text.Length);
            return;
        }

        DuplicateCurrentLine();
    }

    private void ToggleBlockComment()
    {
        var document = _editor.Document;
        var hasSelection = _editor.SelectionLength > 0;
        var start = hasSelection
            ? _editor.SelectionStart
            : document.GetLineByNumber(_editor.TextArea.Caret.Line).Offset;
        var length = hasSelection
            ? _editor.SelectionLength
            : document.GetLineByNumber(_editor.TextArea.Caret.Line).Length;
        var text = document.GetText(start, length);
        if (text.Length == 0)
        {
            SetStatus("当前行没有内容可注释");
            return;
        }

        string replacement;
        if (text.StartsWith("/*", StringComparison.Ordinal) && text.EndsWith("*/", StringComparison.Ordinal))
        {
            replacement = text.Length > 4 ? text[2..^2].Trim() : string.Empty;
        }
        else
        {
            replacement = "/* " + text + " */";
        }

        document.Replace(start, length, replacement);
        _editor.Select(start, replacement.Length);
    }

    /// <summary>只格式化选区或光标所在语句，保留文件其余部分。</summary>
    private void FormatSelectionOrStatement()
    {
        var document = _editor.Document;
        var full = _editor.Text ?? string.Empty;
        var start = 0;
        var length = 0;
        if (_editor.SelectionLength > 0)
        {
            start = _editor.SelectionStart;
            length = _editor.SelectionLength;
        }
        else if (CurrentStatementRange() is { } statement)
        {
            start = statement.Start;
            length = statement.Length;
        }
        else
        {
            SetStatus("光标不在可格式化的语句上");
            return;
        }

        if (length <= 0)
        {
            return;
        }

        var original = document.GetText(start, length);
        var formatted = SqlFormatter.Format(original).TrimEnd();
        if (string.Equals(original, formatted, StringComparison.Ordinal))
        {
            SetStatus("这段已经排好");
            return;
        }

        document.Replace(start, length, formatted);
        _editor.Select(start, formatted.Length);
        SetStatus("已格式化选区");
    }

    private void ToggleCase()
    {
        var document = _editor.Document;
        var text = _editor.Text ?? string.Empty;
        var start = _editor.SelectionStart;
        var length = _editor.SelectionLength;
        if (length == 0)
        {
            var caret = Math.Clamp(_editor.TextArea.Caret.Offset, 0, text.Length);
            start = caret;
            while (start > 0 && IsWordChar(text[start - 1]))
            {
                start--;
            }

            var end = caret;
            while (end < text.Length && IsWordChar(text[end]))
            {
                end++;
            }

            length = end - start;
        }

        if (length == 0)
        {
            return;
        }

        var original = document.GetText(start, length);
        var upper = original.Any(char.IsLower);
        var replacement = upper ? original.ToUpperInvariant() : original.ToLowerInvariant();
        if (string.Equals(original, replacement, StringComparison.Ordinal))
        {
            return;
        }

        document.Replace(start, length, replacement);
        _editor.Select(start, replacement.Length);
    }

    /// <summary>把选中行或当前行与下一行并成一行，行首尾空白收掉。</summary>
    private void JoinLines()
    {
        var document = _editor.Document;
        var selectionStart = _editor.SelectionStart;
        var first = document.GetLineByOffset(Math.Clamp(selectionStart, 0, document.TextLength));
        var endOffset = _editor.SelectionLength > 0
            ? Math.Clamp(selectionStart + _editor.SelectionLength - 1, 0, document.TextLength)
            : first.EndOffset;
        var last = document.GetLineByOffset(endOffset);
        if (last.LineNumber == first.LineNumber)
        {
            if (first.LineNumber >= document.LineCount)
            {
                SetStatus("最后一行没有可合并的下一行");
                return;
            }

            last = document.GetLineByNumber(first.LineNumber + 1);
        }

        var lines = new List<string>();
        for (var number = first.LineNumber; number <= last.LineNumber; number++)
        {
            var line = document.GetLineByNumber(number);
            lines.Add(document.GetText(line.Offset, line.Length).Trim());
        }

        var joined = string.Join(" ", lines).Trim();
        document.Replace(first.Offset, last.EndOffset - first.Offset, joined);
        _editor.TextArea.Caret.Offset = first.Offset + joined.Length;
    }

    private void SplitLine()
    {
        var offset = _editor.TextArea.Caret.Offset;
        _editor.Document.Insert(offset, Environment.NewLine);
        _editor.TextArea.Caret.Offset = offset + Environment.NewLine.Length;
    }

    private void SortSelectedLines(bool descending = false)
    {
        var document = _editor.Document;
        if (_editor.SelectionLength == 0)
        {
            SetStatus("先选中要排序的多行");
            return;
        }

        var start = _editor.SelectionStart;
        var end = Math.Clamp(start + _editor.SelectionLength - 1, 0, document.TextLength);
        var first = document.GetLineByOffset(start);
        var last = document.GetLineByOffset(end);
        if (last.LineNumber <= first.LineNumber)
        {
            SetStatus("至少选中两行才能排序");
            return;
        }

        var lines = SelectedLineTexts(first, last);
        lines.Sort(StringComparer.OrdinalIgnoreCase);
        if (descending)
        {
            lines.Reverse();
        }

        var replacement = string.Join(Environment.NewLine, lines);
        document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        _editor.Select(first.Offset, replacement.Length);
    }

    private List<string> SelectedLineTexts(AvaloniaEdit.Document.DocumentLine first, AvaloniaEdit.Document.DocumentLine last)
    {
        var document = _editor.Document;
        var lines = new List<string>();
        for (var number = first.LineNumber; number <= last.LineNumber; number++)
        {
            var line = document.GetLineByNumber(number);
            lines.Add(document.GetText(line.Offset, line.Length));
        }

        return lines;
    }

    private bool TryGetSelectedLineRange(out AvaloniaEdit.Document.DocumentLine first, out AvaloniaEdit.Document.DocumentLine last)
    {
        var document = _editor.Document;
        first = document.GetLineByOffset(Math.Clamp(_editor.SelectionStart, 0, document.TextLength));
        last = first;
        if (_editor.SelectionLength == 0)
        {
            return false;
        }

        var end = Math.Clamp(_editor.SelectionStart + _editor.SelectionLength - 1, 0, document.TextLength);
        last = document.GetLineByOffset(end);
        return true;
    }

    /// <summary>选中行去重，保留第一次出现的行。</summary>
    private void RemoveDuplicateLines()
    {
        if (!TryGetSelectedLineRange(out var first, out var last))
        {
            SetStatus("至少选中两行才能去重");
            return;
        }

        var lines = SelectedLineTexts(first, last);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var kept = lines.Where(seen.Add).ToList();
        var replacement = string.Join(Environment.NewLine, kept);
        _editor.Document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        _editor.Select(first.Offset, replacement.Length);
        SetStatus("已移除 " + (lines.Count - kept.Count) + " 行重复内容");
    }

    /// <summary>只删除相邻重复行，间隔出现的相同行保留。</summary>
    private void RemoveConsecutiveDuplicateLines()
    {
        if (!TryGetSelectedLineRange(out var first, out var last))
        {
            SetStatus("至少选中两行才能去重");
            return;
        }

        var lines = SelectedLineTexts(first, last);
        var kept = new List<string>(lines.Count);
        string? previous = null;
        foreach (var line in lines)
        {
            if (!string.Equals(line, previous, StringComparison.Ordinal))
            {
                kept.Add(line);
                previous = line;
            }
        }

        var replacement = string.Join(Environment.NewLine, kept);
        _editor.Document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        _editor.Select(first.Offset, replacement.Length);
        SetStatus("已移除 " + (lines.Count - kept.Count) + " 行连续重复");
    }

    /// <summary>给选中每一行末尾追加后缀，已有该后缀的行跳过。</summary>
    private void AppendToSelectedLines(string suffix)
    {
        if (!TryGetSelectedLineRange(out var first, out var last))
        {
            SetStatus("先选中要处理的多行");
            return;
        }

        var lines = SelectedLineTexts(first, last);
        for (var index = 0; index < lines.Count; index++)
        {
            if (lines[index].Length > 0 && !lines[index].EndsWith(suffix, StringComparison.Ordinal))
            {
                lines[index] += suffix;
            }
        }

        var replacement = string.Join(Environment.NewLine, lines);
        _editor.Document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        _editor.Select(first.Offset, replacement.Length);
    }

    /// <summary>把选中每行包成 SQL 单引号字符串，内部单引号翻倍。</summary>
    private void QuoteSelectedLines()
    {
        if (!TryGetSelectedLineRange(out var first, out var last))
        {
            SetStatus("先选中要转成字符串的多行");
            return;
        }

        var lines = SelectedLineTexts(first, last)
            .Select(line => "'" + line.Replace("'", "''", StringComparison.Ordinal) + "'")
            .ToList();
        var replacement = string.Join(Environment.NewLine, lines);
        _editor.Document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        _editor.Select(first.Offset, replacement.Length);
    }

    /// <summary>把选中文本交给转换函数，结果整体替换并保持选中。</summary>
    private void TransformSelection(Func<string, string> transform, string action)
    {
        if (_editor.SelectionLength == 0)
        {
            SetStatus("先选中要" + action + "的文本");
            return;
        }

        var start = _editor.SelectionStart;
        var selected = _editor.SelectedText ?? string.Empty;
        var replaced = transform(selected);
        _editor.Document.Replace(start, selected.Length, replaced);
        _editor.Select(start, replaced.Length);
    }

    private void ToSnakeCase() =>
        TransformSelection(
            value => Regex.Replace(value.Trim().Replace('-', '_').Replace(' ', '_'), "([a-z0-9])([A-Z])", "$1_$2")
                .ToLowerInvariant(),
            "转 snake_case");

    private void ToUpperSnakeCase() =>
        TransformSelection(
            value => Regex.Replace(value.Trim().Replace('-', '_').Replace(' ', '_'), "([a-z0-9])([A-Z])", "$1_$2")
                .ToUpperInvariant(),
            "转 UPPER_SNAKE");

    private void ToCamelCase() => TransformSelection(value =>
    {
        var parts = Regex.Split(value.Trim(), "[_\\-\\s]+");
        var builder = new StringBuilder();
        for (var index = 0; index < parts.Length; index++)
        {
            if (parts[index].Length == 0)
            {
                continue;
            }

            var part = parts[index];
            builder.Append(index == 0
                ? char.ToLowerInvariant(part[0]) + part[1..]
                : char.ToUpperInvariant(part[0]) + part[1..]);
        }

        return builder.ToString();
    }, "转 camelCase");

    private void EscapeSqlText() =>
        TransformSelection(value => value.Replace("'", "''", StringComparison.Ordinal), "转义 SQL 字符串");

    private void UnescapeSqlText() =>
        TransformSelection(value => value.Replace("''", "'", StringComparison.Ordinal), "还原 SQL 字符串");

    private void TrimLeadingWhitespace()
    {
        if (!TryGetSelectedLineRange(out var first, out var last))
        {
            SetStatus("先选中要清理缩进的多行");
            return;
        }

        var lines = SelectedLineTexts(first, last).Select(static line => line.TrimStart()).ToList();
        var replacement = string.Join(Environment.NewLine, lines);
        _editor.Document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        _editor.Select(first.Offset, replacement.Length);
    }

    private void CollapseBlankLines()
    {
        var text = _editor.Text ?? string.Empty;
        var collapsed = Regex.Replace(
            text,
            "([ \\t]*\\r?\\n){3,}",
            Environment.NewLine + Environment.NewLine);
        if (string.Equals(text, collapsed, StringComparison.Ordinal))
        {
            SetStatus("没有连续空行");
            return;
        }

        _editor.Text = collapsed;
        SetStatus("已压缩连续空行");
    }

    private void ToggleLineEndings()
    {
        var text = _editor.Text ?? string.Empty;
        var useCrLf = !text.Contains("\r\n", StringComparison.Ordinal);
        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        var converted = useCrLf
            ? normalized.Replace("\n", "\r\n", StringComparison.Ordinal)
            : normalized;
        var caret = Math.Clamp(_editor.TextArea.Caret.Offset, 0, converted.Length);
        _editor.Text = converted;
        _editor.TextArea.Caret.Offset = caret;
        SetStatus(useCrLf ? "已转为 CRLF" : "已转为 LF");
    }

    private void TabsToSpaces()
    {
        if (!TryGetSelectedLineRange(out var first, out var last))
        {
            SetStatus("先选中要转换缩进的多行");
            return;
        }

        var lines = SelectedLineTexts(first, last)
            .Select(static line => Regex.Replace(line, "^\\t+", match => new string(' ', match.Length * 4)))
            .ToList();
        var replacement = string.Join(Environment.NewLine, lines);
        _editor.Document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        _editor.Select(first.Offset, replacement.Length);
    }

    private void SpacesToTabs()
    {
        if (!TryGetSelectedLineRange(out var first, out var last))
        {
            SetStatus("先选中要转换缩进的多行");
            return;
        }

        var lines = SelectedLineTexts(first, last)
            .Select(static line => Regex.Replace(line, "^((?:    )+)", match =>
                new string('\t', match.Length / 4)))
            .ToList();
        var replacement = string.Join(Environment.NewLine, lines);
        _editor.Document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        _editor.Select(first.Offset, replacement.Length);
    }

    private void InsertLineBelow()
    {
        var line = _editor.Document.GetLineByNumber(_editor.TextArea.Caret.Line);
        var offset = line.EndOffset;
        _editor.Document.Insert(offset, Environment.NewLine);
        _editor.TextArea.Caret.Offset = offset + Environment.NewLine.Length;
    }

    private void InsertLineAbove()
    {
        var line = _editor.Document.GetLineByNumber(_editor.TextArea.Caret.Line);
        _editor.Document.Insert(line.Offset, Environment.NewLine);
        _editor.TextArea.Caret.Offset = line.Offset;
    }

    private void DeleteToLineEnd()
    {
        var line = _editor.Document.GetLineByNumber(_editor.TextArea.Caret.Line);
        var caret = _editor.TextArea.Caret.Offset;
        if (caret < line.EndOffset)
        {
            _editor.Document.Remove(caret, line.EndOffset - caret);
        }
    }

    private void TrimTrailingWhitespace()
    {
        var document = _editor.Document;
        var text = _editor.Text ?? string.Empty;
        var trimmed = Regex.Replace(text, "[ \t]+(?=\r?$)", string.Empty, RegexOptions.Multiline);
        if (string.Equals(text, trimmed, StringComparison.Ordinal))
        {
            SetStatus("没有行尾空白");
            return;
        }

        var caret = _editor.TextArea.Caret.Offset;
        _editor.Text = trimmed;
        _editor.TextArea.Caret.Offset = Math.Clamp(caret, 0, trimmed.Length);
        SetStatus("已清理行尾空白");
    }

    private void IndentSelection(bool outdent)
    {
        var document = _editor.Document;
        var first = document.GetLineByOffset(Math.Clamp(_editor.SelectionStart, 0, document.TextLength));
        var end = _editor.SelectionLength > 0
            ? Math.Clamp(_editor.SelectionStart + _editor.SelectionLength - 1, 0, document.TextLength)
            : first.EndOffset;
        var last = document.GetLineByOffset(end);
        for (var number = last.LineNumber; number >= first.LineNumber; number--)
        {
            var line = document.GetLineByNumber(number);
            if (line.Length == 0)
            {
                continue;
            }

            if (outdent)
            {
                var text = document.GetText(line.Offset, line.Length);
                var remove = text.StartsWith('\t') ? 1 : text.Length - text.TrimStart(' ').Length;
                if (remove > 4)
                {
                    remove = 4;
                }

                if (remove > 0)
                {
                    document.Remove(line.Offset, remove);
                }
            }
            else
            {
                document.Insert(line.Offset, "    ");
            }
        }

        var newFirst = document.GetLineByNumber(first.LineNumber);
        var newLast = document.GetLineByNumber(Math.Min(last.LineNumber, document.LineCount));
        _editor.Select(newFirst.Offset, Math.Max(0, newLast.EndOffset - newFirst.Offset));
    }

    private void SelectCurrentLine()
    {
        var line = _editor.Document.GetLineByNumber(_editor.TextArea.Caret.Line);
        _editor.Select(line.Offset, line.Length);
    }

    /// <summary>在光标上方复制整行，原行不动。</summary>
    private void DuplicateLineAbove()
    {
        var document = _editor.Document;
        var line = document.GetLineByNumber(_editor.TextArea.Caret.Line);
        var text = document.GetText(line.Offset, line.Length);
        document.Insert(line.Offset, text + Environment.NewLine);
        _editor.TextArea.Caret.Offset = line.Offset + text.Length;
    }

    private void ReverseSelectedLines()
    {
        var document = _editor.Document;
        if (_editor.SelectionLength == 0)
        {
            SetStatus("先选中要反转的多行");
            return;
        }

        var first = document.GetLineByOffset(_editor.SelectionStart);
        var last = document.GetLineByOffset(Math.Clamp(
            _editor.SelectionStart + _editor.SelectionLength - 1, 0, document.TextLength));
        if (last.LineNumber <= first.LineNumber)
        {
            SetStatus("至少选中两行才能反转");
            return;
        }

        var lines = new List<string>();
        for (var number = first.LineNumber; number <= last.LineNumber; number++)
        {
            var line = document.GetLineByNumber(number);
            lines.Add(document.GetText(line.Offset, line.Length));
        }

        lines.Reverse();
        var replacement = string.Join(Environment.NewLine, lines);
        document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        _editor.Select(first.Offset, replacement.Length);
    }

    private void DeleteBlankLines()
    {
        var text = _editor.Text ?? string.Empty;
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var kept = lines.Where((line, index) => line.Trim().Length > 0 || index == lines.Length - 1).ToList();
        var result = string.Join(Environment.NewLine, kept);
        if (string.Equals(text, result, StringComparison.Ordinal))
        {
            SetStatus("没有空白行");
            return;
        }

        _editor.Text = result;
        SetStatus("已删除空白行");
    }

    /// <summary>光标在括号上或紧邻括号时，跳到匹配的另一半。</summary>
    private void GoToMatchingBracket()
    {
        var text = _editor.Text ?? string.Empty;
        var caret = Math.Clamp(_editor.TextArea.Caret.Offset, 0, Math.Max(0, text.Length - 1));
        var index = -1;
        if (caret < text.Length && IsBracket(text[caret]))
        {
            index = caret;
        }
        else if (caret > 0 && IsBracket(text[caret - 1]))
        {
            index = caret - 1;
        }

        if (index < 0)
        {
            SetStatus("光标不在括号上");
            return;
        }

        var open = text[index] switch
        {
            ')' => '(',
            ']' => '[',
            '}' => '{',
            var value => value,
        };
        var close = open switch { '(' => ')', '[' => ']', '{' => '}', _ => '\0' };
        var forward = text[index] == open;
        var depth = 0;
        for (var offset = index; offset >= 0 && offset < text.Length; offset += forward ? 1 : -1)
        {
            var character = text[offset];
            if (character == open)
            {
                depth += forward ? 1 : -1;
            }
            else if (character == close)
            {
                depth += forward ? -1 : 1;
            }

            if (depth == 0 && offset != index)
            {
                _editor.TextArea.Caret.Offset = offset;
                _editor.Focus();
                SetStatus("已跳到匹配括号");
                return;
            }
        }

        SetStatus("没有找到匹配括号", error: true);
    }

    private static bool IsBracket(char value) => value is '(' or ')' or '[' or ']' or '{' or '}';

    private async Task GoToEditorLineAsync()
    {
        var document = _editor.Document;
        var text = await PromptWindow.ShowAsync(
            this,
            "转到行",
            "行号（1 - " + document.LineCount + "）",
            _editor.TextArea.Caret.Line.ToString(),
            "转到",
            "只移动光标，不修改文本。");
        if (text is null)
        {
            return;
        }

        if (!int.TryParse(text, out var number) || number < 1 || number > document.LineCount)
        {
            SetStatus("行号超出范围：1 - " + document.LineCount, error: true);
            return;
        }

        var line = document.GetLineByNumber(number);
        _editor.Select(line.Offset, line.Length);
        _editor.Focus();
        SetStatus("已定位到第 " + number + " 行");
    }

    private TextRange? CurrentStatementRange()
    {
        var text = _editor.Text ?? string.Empty;
        var caret = _editor.TextArea.Caret.Offset;
        var statements = StatementSplitter.Split(text);
        foreach (var statement in statements)
        {
            if (caret >= statement.Start && caret <= statement.Start + statement.Length)
            {
                return statement;
            }
        }

        return statements.Count > 0 ? statements[^1] : null;
    }

    private void SelectCurrentStatement()
    {
        if (CurrentStatementRange() is not { } range)
        {
            return;
        }

        _editor.Select(range.Start, range.Length);
        _editor.Focus();
        SetStatus("已选中当前语句");
    }

    private async Task CopyCurrentStatementAsync()
    {
        if (CurrentStatementRange() is not { } range)
        {
            return;
        }

        var text = range.Slice(_editor.Text ?? string.Empty);
        var copied = await ClipboardText.SetAsync(this, text);
        SetStatus(copied ? "已复制当前语句" : "复制失败：剪贴板不可用", error: !copied);
    }

    /// <summary>自检：打开结果网格右键菜单，供截图核对入口。</summary>
    internal void DebugOpenResultMenu() => _grid.DebugOpenContextMenu();

    /// <summary>自检：结果网格列宽、排序方向、隐藏列的综合快照。</summary>
    internal string DebugResultGridActions()
    {
        _grid.DebugSelectFirstCell();
        var before = _grid.DebugColumnWidths();
        var copy = _grid.DebugCopySamples();
        _grid.DebugAutoFitColumns();
        var auto = _grid.DebugColumnWidths();
        _grid.DebugResetColumnWidths();
        var reset = _grid.DebugColumnWidths();
        _grid.DebugSortCurrentColumn(descending: true);
        var first = _grid.DebugFirstRow();
        var hit = _grid.DebugHitTestColumns();
        _grid.DebugSelectFirstCell();
        _grid.DebugHideCurrentColumn();
        var visible = _grid.DebugVisibleColumns();
        return "BEFORE=" + before + " AUTO=" + auto + " RESET=" + reset + " DESC_FIRST=" + first + " VISIBLE=" + visible + " HIT=" + hit + " COPY=" + copy;
    }

    /// <summary>自检：逐项跑行操作与语句识别，返回可断言的文本快照。</summary>
    internal string DebugEditorOps()
    {
        var report = new List<string>();
        _editor.Text = "select 1;\nselect 2;\nselect 3;";
        _editor.TextArea.Caret.Offset = _editor.Text.IndexOf("select 2", StringComparison.Ordinal);
        DuplicateCurrentLine();
        report.Add("DUP=" + _editor.Text.Replace("\r", string.Empty).Replace("\n", "|"));
        DeleteCurrentLine();
        report.Add("DEL=" + _editor.Text.Replace("\r", string.Empty).Replace("\n", "|"));
        MoveCurrentLine(up: true);
        report.Add("UP=" + _editor.Text.Replace("\r", string.Empty).Replace("\n", "|"));
        MoveCurrentLine(up: false);
        report.Add("DOWN=" + _editor.Text.Replace("\r", string.Empty).Replace("\n", "|"));
        _editor.SelectAll();
        ToggleLineComment();
        report.Add("COMMENT=" + _editor.Text.Replace("\r", string.Empty).Replace("\n", "|"));
        ToggleLineComment();
        report.Add("UNCOMMENT=" + _editor.Text.Replace("\r", string.Empty).Replace("\n", "|"));

        _editor.Text = "select 1;\nselect 2;";
        _editor.TextArea.Caret.Offset = _editor.Text.IndexOf("select 2", StringComparison.Ordinal);
        var range = CurrentStatementRange();
        if (range is { } found)
        {
            report.Add("STMT=" + found.Start + "," + found.Length + "," + found.Slice(_editor.Text));
        }
        else
        {
            report.Add("STMT=none");
        }

        _editor.Text = "abc";
        _editor.Select(0, 3);
        DuplicateSelectionOrLine();
        report.Add("DUP_SEL=" + _editor.Text);

        _editor.Text = "select 1;";
        _editor.TextArea.Caret.Offset = 0;
        ToggleBlockComment();
        report.Add("BLOCK=" + _editor.Text);
        ToggleBlockComment();
        report.Add("UNBLOCK=" + _editor.Text);

        _editor.Text = "select name";
        _editor.Select(7, 4);
        ToggleCase();
        report.Add("CASE=" + _editor.Text);

        _editor.Text = "select 1" + Environment.NewLine + "from t";
        _editor.TextArea.Caret.Offset = 0;
        JoinLines();
        report.Add("JOIN=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "select 1";
        _editor.TextArea.Caret.Offset = 6;
        SplitLine();
        report.Add("SPLIT=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "b" + Environment.NewLine + "a" + Environment.NewLine + "c";
        _editor.SelectAll();
        SortSelectedLines();
        report.Add("SORT=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a  " + Environment.NewLine + "b\t" + Environment.NewLine;
        TrimTrailingWhitespace();
        report.Add("TRIM=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "select a,b from t";
        _editor.SelectAll();
        FormatSelectionOrStatement();
        report.Add("FORMAT=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + "b";
        _editor.SelectAll();
        IndentSelection(outdent: false);
        report.Add("INDENT=" + _editor.Text.ReplaceLineEndings("|"));
        IndentSelection(outdent: true);
        report.Add("OUTDENT=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + "b";
        _editor.TextArea.Caret.Offset = _editor.Document.GetLineByNumber(2).Offset;
        SelectCurrentLine();
        report.Add("LINE=" + (_editor.SelectedText ?? string.Empty));

        _editor.Text = "a" + Environment.NewLine + "b";
        _editor.TextArea.Caret.Offset = _editor.Document.GetLineByNumber(2).Offset;
        DuplicateLineAbove();
        report.Add("DUP_ABOVE=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + "b" + Environment.NewLine + "c";
        _editor.SelectAll();
        ReverseSelectedLines();
        report.Add("REVERSE=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + Environment.NewLine + "b" + Environment.NewLine + Environment.NewLine + "c";
        DeleteBlankLines();
        report.Add("BLANK=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "select (1 + 2)";
        _editor.TextArea.Caret.Offset = _editor.Text.IndexOf('(');
        GoToMatchingBracket();
        report.Add("BRACKET=" + _editor.TextArea.Caret.Offset + ":" + _editor.Text[_editor.TextArea.Caret.Offset]);
        _editor.TextArea.Caret.Offset = _editor.Text.IndexOf(')');
        GoToMatchingBracket();
        report.Add("BRACKET_BACK=" + _editor.TextArea.Caret.Offset + ":" + _editor.Text[_editor.TextArea.Caret.Offset]);

        _editor.Text = "a" + Environment.NewLine + "b" + Environment.NewLine + "c";
        _editor.SelectAll();
        SortSelectedLines(descending: true);
        report.Add("SORT_DESC=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + "b" + Environment.NewLine + "a" + Environment.NewLine + "c";
        _editor.SelectAll();
        RemoveDuplicateLines();
        report.Add("DEDUP=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + "a" + Environment.NewLine + "b" + Environment.NewLine + "b"
                       + Environment.NewLine + "a";
        _editor.SelectAll();
        RemoveConsecutiveDuplicateLines();
        report.Add("DEDUP_CONSEC=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + "b";
        _editor.SelectAll();
        AppendToSelectedLines(",");
        report.Add("COMMA=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + "b";
        _editor.SelectAll();
        AppendToSelectedLines(";");
        report.Add("SEMI=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + "o'brien";
        _editor.SelectAll();
        QuoteSelectedLines();
        report.Add("QUOTE=" + _editor.Text.ReplaceLineEndings("|"));

        _editor.Text = "a" + Environment.NewLine + "b";
        _editor.TextArea.Caret.Offset = 0;
        InsertLineBelow();
        report.Add("NEW_BELOW=" + _editor.Text.ReplaceLineEndings("|"));
        _editor.Text = "a" + Environment.NewLine + "b";
        _editor.TextArea.Caret.Offset = _editor.Document.GetLineByNumber(2).Offset + 1;
        InsertLineAbove();
        report.Add("NEW_ABOVE=" + _editor.Text.ReplaceLineEndings("|"));
        _editor.Text = "abc";
        _editor.TextArea.Caret.Offset = 1;
        DeleteToLineEnd();
        report.Add("DEL_END=" + _editor.Text);

        _editor.Text = "OrderItem";
        _editor.SelectAll();
        ToSnakeCase();
        report.Add("SNAKE=" + _editor.Text);
        _editor.Text = "orderItem";
        _editor.SelectAll();
        ToUpperSnakeCase();
        report.Add("UPPER_SNAKE=" + _editor.Text);
        _editor.Text = "order_item";
        _editor.SelectAll();
        ToCamelCase();
        report.Add("CAMEL=" + _editor.Text);
        _editor.Text = "o'brien";
        _editor.SelectAll();
        EscapeSqlText();
        report.Add("ESCAPE=" + _editor.Text);
        UnescapeSqlText();
        report.Add("UNESCAPE=" + _editor.Text);
        _editor.Text = "  a" + Environment.NewLine + "    b";
        _editor.SelectAll();
        TrimLeadingWhitespace();
        report.Add("TRIM_LEFT=" + _editor.Text.ReplaceLineEndings("|"));
        _editor.Text = "a" + Environment.NewLine + Environment.NewLine + Environment.NewLine + "b";
        CollapseBlankLines();
        report.Add("COLLAPSE=" + _editor.Text.ReplaceLineEndings("|"));
        _editor.Text = "a\nb";
        ToggleLineEndings();
        report.Add("EOL_CRLF=" + _editor.Text.Contains("\r\n", StringComparison.Ordinal));
        ToggleLineEndings();
        report.Add("EOL_LF=" + !_editor.Text.Contains("\r\n", StringComparison.Ordinal));
        _editor.Text = "\ta";
        _editor.SelectAll();
        TabsToSpaces();
        report.Add("TABS=" + _editor.Text);
        _editor.Text = "    a";
        _editor.SelectAll();
        SpacesToTabs();
        report.Add("SPACES=" + _editor.Text);

        return string.Join(Environment.NewLine, report);
    }

    internal string DebugFindReplace()
    {
        _editor.Text = "select a, A, ab, a1 from t";
        _editor.Select(0, 0);
        _findBox.Text = "a";
        _findCase.IsChecked = false;
        _findRegex.IsChecked = false;
        _findWhole.IsChecked = false;
        ShowFind(replace: true);
        var all = _findMatches.Count;
        _findCase.IsChecked = true;
        var caseSensitive = _findMatches.Count;
        _findWhole.IsChecked = true;
        var whole = _findMatches.Count;
        _findWhole.IsChecked = false;
        _findRegex.IsChecked = true;
        _findBox.Text = "a\\d";
        RefreshFindMatches();
        var regexCount = _findMatches.Count;
        _findRegex.IsChecked = false;
        _findCase.IsChecked = false;
        _findBox.Text = "a";
        RefreshFindMatches();
        _editor.Select(0, 0);
        _findIndex = -1;
        FindNext(forward: true);
        var navFirst = _editor.SelectionStart;
        FindNext(forward: true);
        var navSecond = _editor.SelectionStart;
        FindNext(forward: false);
        var navBack = _editor.SelectionStart;
        _replaceBox.Text = "x";
        ReplaceAllMatches();
        var replaced = _editor.Text;
        _editor.Text = "select a, A, ab, a1 from t";
        _editor.Select(0, 0);
        _findBox.Text = "a";
        _findIndex = -1;
        FindNext(forward: true);
        ReplaceCurrentMatch();
        var replacedOne = _editor.Text;
        _findBar!.IsVisible = true;
        return "ALL=" + all + " CASE=" + caseSensitive + " WHOLE=" + whole + " REGEX=" + regexCount +
               " NAV=" + navFirst + ">" + navSecond + ">" + navBack +
               " ALL_REPLACED=" + replaced + " ONE=" + replacedOne;
    }

    private void FormatSql()
    {
        var text = _editor.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var caret = _editor.TextArea.Caret.Offset;
        var formatted = SqlFormatter.Format(text);
        if (string.Equals(formatted, text, StringComparison.Ordinal))
        {
            SetStatus("已经是排好的样子");
            return;
        }

        _suppressAutoComplete = true;
        _editor.Text = formatted;
        _editor.TextArea.Caret.Offset = Math.Min(caret, formatted.Length);
        _suppressAutoComplete = false;
        SetStatus("已格式化");
    }

    /// <summary>跑结构检查。silent 表示由打字触发，没发现问题时不覆盖状态栏。</summary>
    private void RunDiagnostics(bool silent)
    {
        // 结构没就绪时比对不出来，先撤掉上一轮的标记，别让用户以为还在报错
        if (_schema.TableCount == 0)
        {
            _overlay.Clear();
            if (_session is not null)
            {
                SetStatus("结构加载中，检查暂缓");
            }

            return;
        }

        var diagnostics = SqlDiagnostics.Run(_editor.Text ?? string.Empty, _schema.Tables)
            .Where(diagnostic => diagnostic.Severity == SqlDiagnosticSeverity.Warning
                ? _settings.CheckWarnings
                : _settings.CheckErrors)
            .Where(diagnostic => !IsDismissed(diagnostic))
            .ToArray();
        // 具体原因标在出错位置上（错误锯齿、警告虚线、悬停说明），状态栏只报数量
        _overlay.SetDiagnostics(diagnostics);

        if (diagnostics.Length == 0)
        {
            if (!silent)
            {
                SetStatus("没发现问题");
            }

            return;
        }

        var errors = diagnostics.Count(static d => d.Severity == SqlDiagnosticSeverity.Error);
        var warnings = diagnostics.Length - errors;
        var summary = errors > 0 ? errors + " 处错误" : string.Empty;
        if (warnings > 0)
        {
            summary = summary.Length == 0 ? warnings + " 条提示" : summary + " · " + warnings + " 条提示";
        }

        SetStatus(summary, error: errors > 0);
    }

    /// <summary>提示的稳定标识：同一个词、同一等级就算同一条，重算后仍能认出是它。</summary>
    private static string HintKey(SqlDiagnostic diagnostic) => (int)diagnostic.Severity + "|" + diagnostic.Word;

    private bool IsDismissed(SqlDiagnostic diagnostic) =>
        _activeQuery is { } query && query.DismissedHints.Contains(HintKey(diagnostic));

    /// <summary>Ctrl+Alt+H：关掉光标处的提示，只记在当前文档上。</summary>
    private void DismissHintAtCaret()
    {
        var diagnostic = _overlay.At(_editor.CaretOffset);
        if (diagnostic is null || _activeQuery is not { } query)
        {
            SetStatus("这里没有可关闭的提示");
            return;
        }

        query.DismissedHints.Add(HintKey(diagnostic));
        RunDiagnostics(silent: true);
        SetStatus("已关闭这条提示");
    }

    /// <summary>Alt+Enter：光标处的诊断带有修正建议时直接替换，没有就如实说没有。</summary>
    private void ApplySuggestionAtCaret()
    {
        var diagnostic = _overlay.At(_editor.CaretOffset);
        if (diagnostic?.Suggestion is not { } suggestion)
        {
            SetStatus("这里没有可用的修正建议");
            return;
        }

        var length = Math.Max(diagnostic.Length, 1);
        _editor.Document.Replace(diagnostic.Start, length, suggestion);
        _editor.CaretOffset = diagnostic.Start + suggestion.Length;
        RunDiagnostics(silent: true);
        SetStatus("已改为 " + suggestion);
    }

    private void OnTextEntered(object? sender, TextInputEventArgs e)
    {
        if (_suppressAutoComplete || _schema.TableCount == 0 || _session is null)
        {
            return;
        }

        var text = e.Text;
        if (string.IsNullOrEmpty(text) || text.Length != 1)
        {
            return;
        }

        var ch = text[0];
        var isWord = char.IsLetter(ch) || ch == '_';
        if (!isWord && ch != '.')
        {
            return;
        }

        if (_completion is { IsVisible: true })
        {
            return;
        }

        var document = _editor.Text ?? string.Empty;
        var caret = _editor.TextArea.Caret.Offset;
        if (isWord && PrefixLength(document, caret) < 2)
        {
            return;
        }

        Dispatcher.UIThread.Post(() => _ = CompleteAsync(quiet: true), DispatcherPriority.Background);
    }

    private async Task CompleteAsync(bool quiet = false)
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        var text = _editor.Text ?? string.Empty;
        var caret = _editor.TextArea.Caret.Offset;
        var items = await new SqlCompletionProvider(_schema.Tables)
            .GetAsync(new CompletionRequest(text, caret, null, null), CancellationToken.None);

        if (items.Count == 0)
        {
            if (!quiet)
            {
                SetStatus("没有匹配的候选");
            }

            return;
        }

        _completion?.Close();
        var window = new CompletionWindow(_editor.TextArea);
        foreach (var item in items)
        {
            window.CompletionList.CompletionData.Add(new SqlCompletionData(item));
        }

        window.StartOffset = caret - PrefixLength(text, caret);
        window.EndOffset = caret;
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_completion, window))
            {
                _completion = null;
            }
        };

        _completion = window;
        window.Show();
    }

    private static int PrefixLength(string text, int caret)
    {
        var start = caret;
        while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] is '_' or '$'))
        {
            start--;
        }

        return caret - start;
    }

    private void OpenTable(string container, string table) => _ = OpenTableDocumentAsync(container, table);


    /// <summary>打开 .sql：读进编辑器并记住路径，之后保存写回同一个文件。</summary>
    private async Task OpenFileAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "打开 SQL 文件",
            AllowMultiple = false,
            FileTypeFilter = new[] { SqlFileType() },
        });
        if (files.Count == 0)
        {
            return;
        }

        var path = files[0].TryGetLocalPath();
        if (path is null)
        {
            SetStatus("打开失败：拿不到本地路径", error: true);
            return;
        }

        await LoadFileAsync(path);
    }

    private async Task LoadFileAsync(string path)
    {
        try
        {
            var text = await File.ReadAllTextAsync(path);
            ShowQueryEditor();
            SetSql(text);
            _filePath = path;
            _savedText = text;
            _fileStamp = File.GetLastWriteTimeUtc(path);
            UpdateFileTitle();
            SetStatus("已打开 " + Path.GetFileName(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus("打开失败：" + ex.Message, error: true);
        }
    }

    /// <summary>保存当前编辑器内容；没有路径或另存为时先问路径。</summary>
    private async Task SaveFileAsync(bool saveAs)
    {
        var path = _filePath;
        if (saveAs || path is null)
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "保存 SQL 文件",
                SuggestedFileName = path is null ? "query.sql" : Path.GetFileName(path),
                DefaultExtension = "sql",
                FileTypeChoices = new[] { SqlFileType() },
            });
            if (file is null)
            {
                return;
            }

            path = file.TryGetLocalPath();
        }

        if (path is null)
        {
            SetStatus("保存失败：拿不到本地路径", error: true);
            return;
        }

        try
        {
            var text = _editor.Text ?? string.Empty;
            await File.WriteAllTextAsync(path, text);
            _filePath = path;
            _savedText = text;
            _fileStamp = File.GetLastWriteTimeUtc(path);
            UpdateFileTitle();
            _fileHistory.Snapshot(path, text, DateTimeOffset.Now);
            SetStatus("已保存 " + Path.GetFileName(path)
                      + (_fileHistory.LastWriteError is null ? string.Empty : "（历史快照没写成）"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus("保存失败：" + ex.Message, error: true);
        }
    }

    /// <summary>保存所有已绑定磁盘路径的查询页；未命名页跳过并报数量。</summary>
    private async Task SaveAllAsync()
    {
        StashActiveQuery();
        var saved = 0;
        var failed = 0;
        foreach (var doc in _queryDocs)
        {
            if (doc.FilePath is null)
            {
                continue;
            }

            try
            {
                await File.WriteAllTextAsync(doc.FilePath, doc.Text);
                doc.SavedText = doc.Text;
                doc.FileStamp = File.GetLastWriteTimeUtc(doc.FilePath);
                _fileHistory.Snapshot(doc.FilePath, doc.Text, DateTimeOffset.Now);
                saved++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failed++;
            }
        }

        if (_activeQuery?.FilePath is not null)
        {
            _savedText = _activeQuery.Text;
        }

        UpdateFileTitle();
        var skipped = _queryDocs.Count(static doc => doc.FilePath is null);
        SetStatus("已保存 " + saved + " 个文件"
                  + (skipped > 0 ? "，跳过 " + skipped + " 个未命名页" : string.Empty)
                  + (failed > 0 ? "，失败 " + failed + " 个" : string.Empty),
            error: failed > 0);
    }

    private async Task ReloadFileFromDiskAsync()
    {
        if (_filePath is null)
        {
            SetStatus("当前页没有磁盘文件", error: true);
            return;
        }

        if (HasUnsavedChanges && TopLevel.GetTopLevel(this) is Window owner)
        {
            var confirmed = await DropConfirmWindow.ShowAsync(
                owner,
                "重新载入",
                "放弃未保存的改动并重新读取磁盘？",
                Path.GetFileName(_filePath),
                "重新载入后，编辑器内容会被磁盘上的版本覆盖。");
            if (!confirmed)
            {
                return;
            }
        }

        try
        {
            var text = await File.ReadAllTextAsync(_filePath);
            _editor.Text = text;
            _savedText = text;
            _fileStamp = File.GetLastWriteTimeUtc(_filePath);
            UpdateFileTitle();
            SetStatus("已从磁盘重新载入 " + Path.GetFileName(_filePath));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus("重新载入失败：" + ex.Message, error: true);
        }
    }

    private async Task CopyFilePathAsync()
    {
        if (_filePath is null)
        {
            SetStatus("当前页没有磁盘文件", error: true);
            return;
        }

        var copied = await ClipboardText.SetAsync(this, _filePath);
        SetStatus(copied ? "已复制文件路径" : "复制失败：剪贴板不可用", error: !copied);
    }

    private void RevealFileInExplorer()
    {
        if (_filePath is null || !File.Exists(_filePath))
        {
            SetStatus("当前页没有可定位的磁盘文件", error: true);
            return;
        }

        try
        {
            if (OperatingSystem.IsWindows())
            {
                Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + _filePath + "\"")
                {
                    UseShellExecute = true,
                });
            }
            else if (OperatingSystem.IsMacOS())
            {
                Process.Start(new ProcessStartInfo("open", "-R \"" + _filePath + "\"")
                {
                    UseShellExecute = true,
                });
            }
            else
            {
                Process.Start(new ProcessStartInfo("xdg-open", Path.GetDirectoryName(_filePath) ?? ".")
                {
                    UseShellExecute = true,
                });
            }

            SetStatus("已在文件管理器中定位");
        }
        catch (Exception ex)
        {
            SetStatus("定位失败：" + ex.Message, error: true);
        }
    }

    private void DuplicateCurrentDocument()
    {
        if (_activeQuery is null)
        {
            SetStatus("当前没有查询页", error: true);
            return;
        }

        StashActiveQuery();
        var index = AttachQueryDocument(new QueryDocument
        {
            Title = _activeQuery.Title + " 副本",
            Text = _editor.Text ?? string.Empty,
        });
        ShowDocument(index);
        SetStatus("已复制当前查询页");
    }

    private async Task NewQueryFromClipboardAsync()
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null)
        {
            SetStatus("剪贴板不可用", error: true);
            return;
        }

        string? text;
        try
        {
            text = await clipboard.TryGetTextAsync();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            SetStatus("读取剪贴板失败：" + ex.Message, error: true);
            return;
        }

        if (string.IsNullOrEmpty(text))
        {
            SetStatus("剪贴板里没有文本");
            return;
        }

        CreateQueryFromText(text);
        SetStatus("已从剪贴板新建查询页");
    }

    private void CreateQueryFromText(string text)
    {
        AddQueryTab();
        _editor.Text = text;
        _editor.TextArea.Caret.Offset = text.Length;
    }

    /// <summary>本地历史窗口：当前编辑器内容作为 diff 的“现在”。</summary>
    private async Task ShowFileHistoryAsync()
    {
        if (_filePath is null)
        {
            SetStatus("先保存一次文件，本地历史按文件留快照", error: true);
            return;
        }

        var window = new FileHistoryWindow(
            _fileHistory,
            _filePath,
            () => _editor.Text ?? string.Empty,
            RestoreFileVersionAsync);
        _historyWindow = window;
        await window.ShowDialog(this);
        _historyWindow = null;
    }

    /// <summary>恢复：先把当前内容留一份快照，再写回所选版本并保存。</summary>
    private async Task RestoreFileVersionAsync(string content)
    {
        if (_filePath is null)
        {
            return;
        }

        _fileHistory.Snapshot(_filePath, _editor.Text ?? string.Empty, DateTimeOffset.Now);
        _editor.Text = content;
        await SaveFileAsync(saveAs: false);
        UpdateFileTitle();
        SetStatus("已恢复版本，当前内容也已留档");
    }

    /// <summary>明暗切换：FluentAvalonia 变体与自有配色一起换，选择落盘。</summary>
    private void ToggleTheme()
    {
        var mode = ThemeManager.Toggle(_settings);
        _themeItem.IsChecked = _settings.ThemeMode.Equals("light", StringComparison.OrdinalIgnoreCase);
        SetStatus("已切换到" + mode + "模式");
        _editor.TextArea.TextView.InvalidateVisual();
        InvalidateVisual();
    }

    /// <summary>打开设置窗；保存后字号、行号与检查开关当场生效。</summary>
    private async void ShowSettings()
    {
        try
        {
            await SettingsWindow.ShowAsync(
                this,
                _settings,
                ApplySettings,
                SavedConnections(),
                saved => _ = EditConnectionAsync(saved),
                () => _ = ShowConnectAsync());
        }
        catch (Exception ex)
        {
            SetStatus("打开设置失败：" + ex.Message, error: true);
        }
    }

    private static TimeZoneInfo? ResolveTimeZone(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException)
        {
            return null;
        }
        catch (InvalidTimeZoneException)
        {
            return null;
        }
    }

    private void ApplySettings()
    {
        ResultGridView.RowHeight = _settings.GridRowHeight;
        ResultGridView.CellFontSize = _settings.GridFontSize;
        ResultGridView.DisplayTimeZone = ResolveTimeZone(_profile?.TimeZone ?? _settings.TimeZone);
        ResultGridView.DefaultExportFormat = _settings.ExportFormat;
        _grid.ApplyDensity();
        _editor.FontSize = _settings.EditorFontSize;
        _editor.ShowLineNumbers = _settings.ShowLineNumbers;
        EditorGutterStyle.Apply(_editor);
        _themeItem.IsChecked = _settings.ThemeMode.Equals("light", StringComparison.OrdinalIgnoreCase);
        RunDiagnostics(silent: true);
        _editor.TextArea.TextView.InvalidateVisual();
        InvalidateVisual();
    }

    /// <summary>数据库图表：当前 schema 的表与外键画成一张 ER 图。</summary>
    private async Task ShowDiagramAsync()
    {
        if (_session is null)
        {
            SetStatus("尚未连接");
            return;
        }

        var container = _diagramContainer;
        var window = new DiagramWindow(_session, container, _settings);
        window.TableActivated += (schema, table) => _ = OpenTableDocumentAsync(schema, table);
        _diagramWindow = window;
        await window.ShowDialog(this);
        _diagramWindow = null;
    }

    /// <summary>自检：开图表窗口，截图并报告表数与边数。</summary>
    internal async Task DiagramForTestAsync(string container, string shot)
    {
        if (_session is null)
        {
            Console.WriteLine("ER=NO_SESSION");
            return;
        }

        var window = new DiagramWindow(_session, container, _settings);
        _diagramWindow = window;
        window.Show(this);
        Console.WriteLine(await window.CaptureForTestAsync(shot));
        window.Close();
        _diagramWindow = null;
        await Task.Delay(200);
    }

    /// <summary>窗口重新获得焦点时对一下文件时间戳；有未保存改动就不覆盖。</summary>
    private async Task CheckExternalChangeAsync()
    {
        if (_filePath is null || !File.Exists(_filePath))
        {
            return;
        }

        var stamp = File.GetLastWriteTimeUtc(_filePath);
        if (stamp == _fileStamp)
        {
            return;
        }

        _fileStamp = stamp;
        var current = _editor.Text ?? string.Empty;
        if (!string.Equals(current, _savedText, StringComparison.Ordinal))
        {
            SetStatus("文件已在外部修改；编辑器里有未保存改动，未自动重载", error: true);
            return;
        }

        await LoadFileAsync(_filePath);
        SetStatus("文件已在外部修改，已重新载入");
    }

    private static FilePickerFileType SqlFileType() =>
        new("SQL") { Patterns = new[] { "*.sql" } };

    private void UpdateFileTitle()
    {
        Title = _filePath is null ? "DataSurf" : "DataSurf — " + Path.GetFileName(_filePath);
        if (_activeQuery is { HeaderText: not null })
        {
            RefreshQueryHeader(_activeQuery);
        }
    }

    /// <summary>页签标题：固定标记 + 文件名或页名；缩短开关下超长标题截断。</summary>
    private void RefreshQueryHeader(QueryDocument doc)
    {
        if (doc.HeaderText is not { } label)
        {
            return;
        }

        var title = doc.FilePath is null ? doc.Title : Path.GetFileName(doc.FilePath);
        if (_shortenTabTitles && title.Length > ShortenTabTitleMax)
        {
            title = title[..ShortenTabTitleMax] + "…";
        }

        label.Text = doc.Pinned ? "📌 " + title : title;
    }

    /// <summary>自检用：按路径打开、保存，避免依赖文件选择框。</summary>
    internal async Task OpenFileForTestAsync(string path) => await LoadFileAsync(path);

    internal async Task SaveFileForTestAsync(string path)
    {
        _filePath = path;
        await SaveFileAsync(saveAs: false);
        Console.WriteLine("FILE_SAVE " + path + " " + (File.Exists(path) ? "PASS" : "FAIL"));
    }

    /// <summary>为 true 时编辑器里有没落盘的改动。</summary>
    internal bool HasUnsavedChanges => !string.Equals(_editor.Text ?? string.Empty, _savedText, StringComparison.Ordinal);

    /// <summary>把活动查询页写进恢复日志；没有改动就清掉旧日志。</summary>
    private void SaveRecoverySnapshot()
    {
        if (_activeQuery is not { } doc)
        {
            return;
        }

        if (!HasUnsavedChanges
            || string.Equals(_editor.Text ?? string.Empty, DefaultQueryText, StringComparison.Ordinal))
        {
            SessionRecovery.Clear();
            return;
        }

        SessionRecovery.Save(new RecoverySnapshot(
            doc.Title,
            _editor.Text ?? string.Empty,
            _filePath,
            _savedText,
            Math.Max(0, _editor.TextArea.Caret.Offset)));
    }

    /// <summary>关闭状态下重启时问一次要不要恢复上次未保存的查询。</summary>
    private async Task RestoreRecoveryAsync()
    {
        var snapshot = SessionRecovery.Load();
        if (snapshot is null)
        {
            return;
        }

        if (!_settings.RestoreSession
            || string.IsNullOrWhiteSpace(snapshot.Text)
            || !string.Equals(_editor.Text ?? string.Empty, DefaultQueryText, StringComparison.Ordinal)
            || string.Equals(snapshot.Text, DefaultQueryText, StringComparison.Ordinal))
        {
            SessionRecovery.Clear();
            return;
        }

        var lines = snapshot.Text.Split('\n');
        var preview = string.Join("\n", lines.Take(6)) + (lines.Length > 6 ? "\n…" : string.Empty);
        var restore = await RecoveryWindow.ShowAsync(
            this,
            "上次退出时有未保存的查询（" + snapshot.Text.Length + " 字），要恢复吗？",
            preview);
        if (!restore)
        {
            SessionRecovery.Clear();
            return;
        }

        _editor.Text = snapshot.Text;
        _savedText = snapshot.SavedText;
        _filePath = snapshot.FilePath;
        _fileStamp = snapshot.FilePath is { } path && File.Exists(path) ? File.GetLastWriteTime(path) : default;
        if (_activeQuery is { } doc)
        {
            doc.Text = snapshot.Text;
            doc.SavedText = snapshot.SavedText;
            doc.FilePath = snapshot.FilePath;
            doc.FileStamp = _fileStamp;
        }

        UpdateFileTitle();
        _editor.TextArea.Caret.Offset = Math.Clamp(snapshot.Caret, 0, snapshot.Text.Length);
        SessionRecovery.Clear();
        SetStatus("已恢复上次未保存的查询");
    }

    /// <summary>自检：写三次不同内容再开历史窗口，验证列表、diff 与恢复按钮。</summary>
    internal async Task FileHistoryForTestAsync(string path)
    {
        _editor.Text = "-- v1\nselect 1;\n";
        await SaveFileForTestAsync(path);
        _editor.Text = "-- v1\nselect 1;\nselect 2;\n";
        await SaveFileForTestAsync(path);
        _editor.Text = "-- v1\nselect 1;\nselect 2;\nselect 3;\n";
        await SaveFileForTestAsync(path);
        _editor.Text = "-- v1\nselect 1;\nselect 3;\n";

        var window = new FileHistoryWindow(
            _fileHistory,
            path,
            () => _editor.Text ?? string.Empty,
            content =>
            {
                _editor.Text = content;
                return Task.CompletedTask;
            });
        _historyWindow = window;
        window.Show(this);
        await Task.Delay(400);
        window.SelectForTest(0);
        Console.WriteLine("FHIST_WINDOW=" + window.Title + " " + window.Bounds.Width + "x" + window.Bounds.Height);
        if (Environment.GetEnvironmentVariable("DS_UI_FHIST_SHOT") is { Length: > 0 } shot)
        {
            var width = (int)Math.Max(window.Bounds.Width, 320);
            var height = (int)Math.Max(window.Bounds.Height, 240);
            using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
            bitmap.Render(window);
            bitmap.Save(shot, PngBitmapEncoderOptions.Default);
            Console.WriteLine("FHIST_SHOT=" + shot);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_FHIST_RESTORE") == "1")
        {
            var versions = _fileHistory.List(path);
            var oldest = _fileHistory.Read(path, versions[^1].Id) ?? string.Empty;
            window.Close();
            await RestoreFileVersionAsync(oldest);
            var restored = File.ReadAllText(path);
            Console.WriteLine("FHIST_RESTORE=" + (restored == oldest ? "PASS" : "FAIL")
                              + " VERSIONS=" + _fileHistory.List(path).Count);
        }
    }

    /// <summary>生产连接：状态栏挂红标，执行前的危险语句由管线拦下。</summary>
    private bool IsProduction =>
        string.Equals(_environment, "production", StringComparison.OrdinalIgnoreCase);

    /// <summary>Redis 不认参数绑定，面板也不该出现。</summary>
    private bool SupportsParameters =>
        _session is not null
        && (_session.Descriptor.Id.Contains("postgres", StringComparison.OrdinalIgnoreCase)
            || _session.Descriptor.Id.Contains("sqlite", StringComparison.OrdinalIgnoreCase));

    /// <summary>执行前预检：判得出危险就写一行警告，但不拦执行（生产环境由管线拦）。</summary>
    private void WarnRisk(string sql)
    {
        var (risk, reason) = SqlRisk.Classify(sql);
        if (risk == StatementRisk.None || string.IsNullOrEmpty(reason))
        {
            return;
        }

        AppendOutput("警告：" + reason);
        SetStatus("危险语句：" + reason, error: true);
    }

    /// <summary>大纲开关；打开时按当前文本立刻建一次条目。</summary>
    private void ToggleOutlinePanel()
    {
        if (_showOutline.IsChecked == true)
        {
            _outline.ShowPanel();
            _outline.Update(_editor.Text ?? string.Empty);
        }
        else
        {
            _outline.HidePanel();
        }
    }

    /// <summary>大纲点选：切回编辑器，选中那条语句。</summary>
    private void JumpToStatement(int start, int length)
    {
        ShowQueryEditor();
        var document = _editor.Document;
        var from = Math.Clamp(start, 0, document.TextLength);
        var to = Math.Clamp(start + length, from, document.TextLength);
        _editor.Select(from, to - from);
        _editor.TextArea.Caret.Offset = from;
        _editor.Focus();
        SetStatus("第 " + (document.GetLineByOffset(from).LineNumber) + " 行");
    }

    /// <summary>自检用：打开大纲并打印条目数。</summary>
    internal void ShowOutlineForTest()
    {
        _showOutline.IsChecked = true;
        ToggleOutlinePanel();
        Console.WriteLine("OUTLINE count=" + _outline.Count);
    }

    /// <summary>
    /// 全局搜索的索引：已展开的对象、已开的文档、常用命令。
    /// 没展开的层不进索引，避免为了搜索去拉整库结构。
    /// </summary>
    private void OpenSearch()
    {
        var entries = new List<SearchEntry>();

        foreach (var reference in _tree.LoadedObjects())
        {
            var target = reference;
            entries.Add(new SearchEntry("对象", target.Name, target.Container + " · " + target.Kind, () =>
            {
                if (target.Kind.Equals("table", StringComparison.OrdinalIgnoreCase)
                    || target.Kind.Equals("view", StringComparison.OrdinalIgnoreCase))
                {
                    OpenTable(target.Container, target.Name);
                }
                else
                {
                    ShowDefinition(target);
                }
            }));
        }

        // 之前选过“搜索全部模式”时，把隐藏模式里的对象一并放进候选
        entries.AddRange(_extraSearchEntries);

        if (_hiddenSchemas.Count > 0 && _extraSearchEntries.Count == 0 && _session is not null)
        {
            entries.Add(new SearchEntry(
                "命令",
                "搜索全部模式",
                "包含 " + _hiddenSchemas.Count + " 个已隐藏的模式",
                () => _ = LoadHiddenSchemasIntoSearchAsync()));
        }

        entries.Add(new SearchEntry("文档", "查询编辑器", "编辑器", ShowQueryEditor));
        for (var i = 0; i < _tableDocs.Count; i++)
        {
            var doc = _tableDocs[i];
            entries.Add(new SearchEntry("文档", doc.Key, "表数据", () => ShowDocument(_docOrder.IndexOf(doc))));
        }

        entries.Add(new SearchEntry("命令", "新建查询", "新开一页", () => AddQueryTab()));
        entries.Add(new SearchEntry("命令", "执行", "F5", () => _ = ExecuteAsync()));
        entries.Add(new SearchEntry("命令", "执行脚本", "遇错中断", () => _ = ExecuteScriptAsync()));
        entries.Add(new SearchEntry("命令", "执行计划", "当前语句", () => _ = ExplainAsync()));
        entries.Add(new SearchEntry("命令", "格式化 SQL", "Ctrl+Alt+L", FormatSql));
        entries.Add(new SearchEntry("命令", "复制选中或当前行", "Ctrl+D", DuplicateSelectionOrLine));
        entries.Add(new SearchEntry("命令", "删除当前行", "Ctrl+Shift+K", DeleteCurrentLine));
        entries.Add(new SearchEntry("命令", "上移当前行", "Alt+Up", () => MoveCurrentLine(up: true)));
        entries.Add(new SearchEntry("命令", "下移当前行", "Alt+Down", () => MoveCurrentLine(up: false)));
        entries.Add(new SearchEntry("命令", "切换行注释", "Ctrl+/", ToggleLineComment));
        entries.Add(new SearchEntry("命令", "插入当前时间", "SQL 注释", InsertTimestamp));
        entries.Add(new SearchEntry("命令", "转到编辑器行", "Ctrl+L", () => _ = GoToEditorLineAsync()));
        entries.Add(new SearchEntry("命令", "选中当前语句", "编辑器", SelectCurrentStatement));
        entries.Add(new SearchEntry("命令", "复制当前语句", "编辑器", () => _ = CopyCurrentStatementAsync()));
        entries.Add(new SearchEntry("命令", "关闭其他页", "页签", CloseOtherDocuments));
        entries.Add(new SearchEntry("命令", "关闭全部页", "页签", CloseAllDocuments));
        entries.Add(new SearchEntry("命令", "恢复关闭的查询页", "Ctrl+Shift+T", ReopenClosedDocument));
        entries.Add(new SearchEntry("命令", "导航后退", "Alt+Left", NavigateBack));
        entries.Add(new SearchEntry("命令", "导航前进", "Alt+Right", NavigateForward));
        entries.Add(new SearchEntry("命令", "导航历史", "窗口", ShowNavigationHistory));
        entries.Add(new SearchEntry("命令", "上次编辑位置", "导航", GoToLastEdit));
        entries.Add(new SearchEntry("命令", "切换书签", "F11", ToggleBookmark));
        entries.Add(new SearchEntry("命令", "下一个书签", "Ctrl+F11", () => GoToAdjacentBookmark(true)));
        entries.Add(new SearchEntry("命令", "上一个书签", "Ctrl+Shift+F11", () => GoToAdjacentBookmark(false)));
        entries.Add(new SearchEntry("命令", "书签列表", "窗口", ShowBookmarks));
        entries.Add(new SearchEntry("命令", "重命名页签", "页签", () => _ = RenameCurrentDocumentAsync()));
        entries.Add(new SearchEntry("命令", "页签移到最前", "页签", () => MoveCurrentDocumentToEdge(false)));
        entries.Add(new SearchEntry("命令", "页签移到最后", "页签", () => MoveCurrentDocumentToEdge(true)));
        entries.Add(new SearchEntry("命令", "当前列值分布", "结果", ShowFrequencyWindow));
        entries.Add(new SearchEntry("命令", "转置结果", "结果", ShowTransposeWindow));
        entries.Add(new SearchEntry("命令", "跳到下一个 NULL", "结果", () => ActiveGrid.GoToAdjacentNull(true, false)));
        entries.Add(new SearchEntry("命令", "跳到下一个非 NULL", "结果", () => ActiveGrid.GoToAdjacentNull(true, true)));
        entries.Add(new SearchEntry("命令", "下一个页签", "Ctrl+Tab", () => CycleDocument(1)));
        entries.Add(new SearchEntry("命令", "重命名页签", "页签", () => _ = RenameActiveTabAsync()));
        entries.Add(new SearchEntry("命令", "上一个页签", "Ctrl+Shift+Tab", () => CycleDocument(-1)));
        entries.Add(new SearchEntry("命令", "关闭右侧页签", "页签", CloseDocumentsToRight));
        entries.Add(new SearchEntry("命令", "关闭左侧页签", "页签", CloseDocumentsToLeft));
        entries.Add(new SearchEntry("命令", "关闭未修改页签", "页签", CloseUnmodifiedDocuments));
        entries.Add(new SearchEntry("命令", "固定页签", "页签", TogglePinnedDocument));
        entries.Add(new SearchEntry("命令", "复制页签标题", "页签", () => _ = CopyTabTitleAsync()));
        entries.Add(new SearchEntry("命令", "显示或隐藏行号", "视图", ToggleLineNumbers));
        entries.Add(new SearchEntry("命令", "高亮当前行", "视图", ToggleCurrentLineHighlight));
        entries.Add(new SearchEntry("命令", "复制当前行", "Ctrl+C", () => _ = CopyCurrentLineAsync()));
        entries.Add(new SearchEntry("命令", "切换块注释", "Ctrl+Shift+/", ToggleBlockComment));
        entries.Add(new SearchEntry("命令", "格式化当前语句", "Ctrl+Alt+Shift+L", FormatSelectionOrStatement));
        entries.Add(new SearchEntry("命令", "切换大小写", "Ctrl+Shift+U", ToggleCase));
        entries.Add(new SearchEntry("命令", "合并行", "Ctrl+Shift+J", JoinLines));
        entries.Add(new SearchEntry("命令", "在光标处断行", "文本操作", SplitLine));
        entries.Add(new SearchEntry("命令", "查找", "Ctrl+F", () => ShowFind(replace: false)));
        entries.Add(new SearchEntry("命令", "替换", "Ctrl+H", () => ShowFind(replace: true)));
        entries.Add(new SearchEntry("命令", "查找下一个", "F3", () => FindNext(forward: true)));
        entries.Add(new SearchEntry("命令", "查找上一个", "Shift+F3", () => FindNext(forward: false)));
        entries.Add(new SearchEntry("命令", "转 snake_case", "文本操作", ToSnakeCase));
        entries.Add(new SearchEntry("命令", "转 camelCase", "文本操作", ToCamelCase));
        entries.Add(new SearchEntry("命令", "转 UPPER_SNAKE", "文本操作", ToUpperSnakeCase));
        entries.Add(new SearchEntry("命令", "转义 SQL 单引号", "文本操作", EscapeSqlText));
        entries.Add(new SearchEntry("命令", "还原 SQL 单引号", "文本操作", UnescapeSqlText));
        entries.Add(new SearchEntry("命令", "清理选中行缩进", "文本操作", TrimLeadingWhitespace));
        entries.Add(new SearchEntry("命令", "压缩连续空行", "文本操作", CollapseBlankLines));
        entries.Add(new SearchEntry("命令", "切换 LF / CRLF", "文本操作", ToggleLineEndings));
        entries.Add(new SearchEntry("命令", "Tab 转空格", "文本操作", TabsToSpaces));
        entries.Add(new SearchEntry("命令", "空格转 Tab", "文本操作", SpacesToTabs));
        entries.Add(new SearchEntry("命令", "按字母排序选中行", "文本操作", () => SortSelectedLines()));
        entries.Add(new SearchEntry("命令", "反转选中行", "文本操作", ReverseSelectedLines));
        entries.Add(new SearchEntry("命令", "删除空白行", "文本操作", DeleteBlankLines));
        entries.Add(new SearchEntry("命令", "增加缩进", "Ctrl+]", () => IndentSelection(outdent: false)));
        entries.Add(new SearchEntry("命令", "减少缩进", "Ctrl+[", () => IndentSelection(outdent: true)));
        entries.Add(new SearchEntry("命令", "选中当前行", "Alt+L", SelectCurrentLine));
        entries.Add(new SearchEntry("命令", "向上复制当前行", "文本操作", DuplicateLineAbove));
        entries.Add(new SearchEntry("命令", "跳到匹配括号", "Ctrl+Shift+M", GoToMatchingBracket));
        entries.Add(new SearchEntry("命令", "清理行尾空白", "文本操作", TrimTrailingWhitespace));
        entries.Add(new SearchEntry("命令", "全部保存", "文件", () => _ = SaveAllAsync()));
        entries.Add(new SearchEntry("命令", "从磁盘重新载入", "文件", () => _ = ReloadFileFromDiskAsync()));
        entries.Add(new SearchEntry("命令", "复制文件路径", "文件", () => _ = CopyFilePathAsync()));
        entries.Add(new SearchEntry("命令", "在文件管理器中显示", "文件", RevealFileInExplorer));
        entries.Add(new SearchEntry("命令", "复制当前查询页", "文件", DuplicateCurrentDocument));
        entries.Add(new SearchEntry("命令", "从剪贴板新建查询页", "文件", () => _ = NewQueryFromClipboardAsync()));
        entries.Add(new SearchEntry("命令", "聚合视图", "统计当前列", () =>
        {
            ToggleAggregation();
        }));
        entries.Add(new SearchEntry("命令", "转到行", "Ctrl+G", () => _ = GoToRowAsync()));
        entries.Add(new SearchEntry("命令", "隐藏空列", "当前结果", () =>
        {
            var hidden = _grid.HideEmptyColumns();
            SetStatus(hidden > 0 ? "已隐藏 " + hidden + " 个空列" : "没有全空列可隐藏");
        }));
        entries.Add(new SearchEntry("命令", "显示全部列", "当前结果", _grid.ShowAllColumns));
        entries.Add(new SearchEntry("命令", "导出 CSV", "当前结果", () => _ = ExportAsync("csv")));
        entries.Add(new SearchEntry("命令", "导出 Excel", "当前结果", () => _ = ExportAsync("xlsx")));
        entries.Add(new SearchEntry("命令", "导出 JSON", "当前结果", () => _ = ExportAsync("json")));
        entries.Add(new SearchEntry("命令", "导出 INSERT", "当前结果", () => _ = ExportAsync("insert")));
        entries.Add(new SearchEntry("命令", "连接数据源", "连接", () => _ = ShowConnectAsync()));
        entries.Add(new SearchEntry("命令", "断开连接", "连接", () => _ = DisconnectAsync()));
        entries.Add(new SearchEntry("命令", "重新载入结构", "结构树", () => _ = ReloadTreeAsync()));
        entries.Add(new SearchEntry("命令", "全部展开", "结构树", () => _tree.SetExpanded(true)));
        entries.Add(new SearchEntry("命令", "全部折叠", "结构树", () => _tree.SetExpanded(false)));
        entries.Add(new SearchEntry("命令", "对象详情", "右侧面板", () =>
        {
            _showObjectDetail.IsChecked = true;
            ToggleObjectPanel();
        }));
        entries.Add(new SearchEntry("命令", "执行历史", "右侧面板", () =>
        {
            _showHistory.IsChecked = true;
            ToggleHistoryPanel();
        }));
        entries.Add(new SearchEntry("命令", "会话与锁", "窗口", () => _ = SessionsWindow.ShowAsync(this, _session, _connectionName)));
        entries.Add(new SearchEntry("命令", "数据库目录", "函数、设置、排序规则、类型", () =>
        {
            if (_session is { } live)
            {
                CatalogWindow.ShowFor(live, this, InsertTextAtCaret);
            }
        }));
        entries.Add(new SearchEntry("命令", "退出", "关闭窗口", Close));

        _search.SetEntries(entries);
        _search.Open();
    }

    /// <summary>把被隐藏模式里的对象补进搜索候选，标注它们不在当前视图。</summary>
    private async Task LoadHiddenSchemasIntoSearchAsync()
    {
        if (_session is null)
        {
            return;
        }

        foreach (var schema in _hiddenSchemas)
        {
            IReadOnlyList<DbObject> objects;
            try
            {
                objects = await _session.GetObjectsAsync(schema, CancellationToken.None);
            }
            catch (ProviderException ex)
            {
                SetStatus("读取隐藏模式失败：" + ex.Message, error: true);
                continue;
            }

            foreach (var item in objects)
            {
                var target = item;
                _extraSearchEntries.Add(new SearchEntry(
                    "对象（隐藏）",
                    target.Name,
                    target.Schema + " · " + target.Kind + " · 不在当前视图",
                    () =>
                    {
                        if (target.Kind.Equals("table", StringComparison.OrdinalIgnoreCase)
                            || target.Kind.Equals("view", StringComparison.OrdinalIgnoreCase))
                        {
                            OpenTable(target.Schema, target.Name);
                        }
                        else
                        {
                            ShowDefinition(new ObjectRef(target.Schema, target.Name, target.Kind));
                        }
                    }));
            }
        }

        SetStatus("已补入隐藏模式的 " + _extraSearchEntries.Count + " 个对象");
        OpenSearch();
    }

    /// <summary>重新拉一遍结构树，连接和页签都不动。</summary>
    private async Task ReloadTreeAsync()
    {
        if (_session is null)
        {
            SetStatus("尚未连接");
            return;
        }

        await _tree.LoadAsync(_session, _connectionName, SavedConnections(), _hiddenSchemas, hidden => _ = ApplyHiddenSchemasAsync(hidden));
        SyncTreeConnectionStates();
        _diagramContainer = _tree.CurrentContainer;
        SetStatus("结构已重新载入");
    }

    /// <summary>按连接名取被隐藏的模式。</summary>
    private IReadOnlyList<string> HiddenSchemasFor(string connectionName) =>
        _settings.HiddenSchemas.TryGetValue(connectionName, out var hidden) ? hidden : Array.Empty<string>();

    /// <summary>隐藏/恢复模式：写回设置再重拉树，重启后仍然生效。</summary>
    private async Task ApplyHiddenSchemasAsync(IReadOnlyList<string> hidden)
    {
        _hiddenSchemas = hidden;
        PersistHiddenSchemas(_connectionName, hidden);
        if (_session is not null)
        {
            if (_tree.SavedNodeForTest(_connectionName) is { } node)
            {
                await _tree.LoadConnectionAsync(_session, node, hidden);
            }
            else
            {
                await _tree.LoadAsync(_session, _connectionName, SavedConnections(), _hiddenSchemas, value => _ = ApplyHiddenSchemasAsync(value));
            }

            SyncTreeConnectionStates();
        }

        SetStatus(hidden.Count == 0 ? "已显示全部模式" : "已隐藏 " + hidden.Count + " 个模式");
    }

    /// <summary>树里展开/双击一条已保存的连接：已有会话就直接展开，没有就新开一条，不动其它连接。</summary>
    private async Task ConnectSavedAsync(SavedConnection saved, TreeViewItem? node)
    {
        var profile = ConnectionStore.Default.ToProfile(saved.Name);

        // 已经有一条连接时，展开别的连接只往那棵子树里填，不再重建整棵树。
        if (_session is not null && node is not null
            && !saved.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase))
        {
            _tree.SetConnectionState(saved.Name, TreeConnectionState.Connecting);
            try
            {
                if (!_openSessions.TryGetValue(saved.Name, out var session))
                {
                    session = await OpenWithTimeoutAsync(profile);
                    _openSessions[saved.Name] = session;
                    _openProfiles[saved.Name] = profile;
                }

                await _tree.LoadConnectionAsync(session, node, HiddenSchemasFor(saved.Name));
                _tree.SetConnectionState(saved.Name, TreeConnectionState.Connected);
                await ActivateTreeConnectionAsync(saved.Name, session, profile);
            }
            catch (ProviderException ex)
            {
                _tree.SetConnectionState(saved.Name, TreeConnectionState.Failed);
                SetStatus("连接失败：" + ex.Message, error: true);
            }

            return;
        }

        try
        {
            await ConnectAsync(profile);
        }
        catch (ProviderException ex)
        {
            SetStatus("连接失败：" + ex.Message, error: true);
        }
    }

    /// <summary>树里切到另一条已经展开的连接，只换当前会话，不重画树。</summary>
    private async Task ActivateTreeConnectionAsync(string name, IDbSession session, ConnectionProfile profile)
    {
        _session = session;
        _profile = profile;
        _connectionName = name;
        _hiddenSchemas = HiddenSchemasFor(name);
        _tunneled = session as DataSurf.Core.Tunneling.TunneledSession;
        _reconnect.IsVisible = false;
        _environment = profile.Environment;
        _envBadge.IsVisible = IsProduction;
        _sessionId = Guid.NewGuid().ToString("N");
        _sessionStarted = DateTimeOffset.Now;
        _pipeline = new ExecutionPipeline(
            _environment,
            audit: AuditStore.Default,
            connectionName: name,
            sessionId: _sessionId);
        _tabTitle.Text = DatabaseName(profile) + " [" + name + "]";
        _tabBrand.Content = ProviderBrand.View(session.Descriptor.Id, 14);
        _databaseNames = Array.Empty<string>();
        _databaseListLoaded = false;
        _schemaNames = Array.Empty<string>();
        _currentSchema = "public";
        SetDatabaseContext(profile);
        ResultGridView.DisplayTimeZone = ResolveTimeZone(profile.TimeZone ?? _settings.TimeZone);
        _tree.SetConnectionState(name, TreeConnectionState.Connected);
        SetStatus("已切换到 " + name);

        try
        {
            var container = await PickContainerAsync(session);
            _currentSchema = container;
            UpdateDatabaseChipTip();
            _schema = await SchemaSnapshot.LoadAsync(session, container, 500, CancellationToken.None);
            _breadcrumb.Text = name + " / " + DatabaseName(profile) + " / " + container;
            _infoLabel.Text = _schema.TableCount + " 表 / " + _schema.ColumnCount + " 列";
            _ = RefreshDatabaseListAsync();
        }
        catch (ProviderException)
        {
            // 结构快照失败不影响已经展开的树
        }
    }

    /// <summary>把文本插到光标处；没有页签就先开一个。</summary>
    private void InsertTextAtCaret(string text)
    {
        if (_docOrder.Count == 0)
        {
            AddQueryTab();
        }

        var length = (_editor.Text ?? string.Empty).Length;
        var caret = Math.Clamp(_editor.CaretOffset, 0, length);
        _editor.Document.Insert(caret, text);
        _editor.CaretOffset = caret + text.Length;
        _editor.Focus();
    }

    /// <summary>Create/Modify 对话框的“在查询控制台中打开”：开新页并整段放入预览 SQL。</summary>
    private void OpenSqlInConsole(string sql)
    {
        AddQueryTab();
        _editor.Document.Replace(0, _editor.Document.TextLength, sql);
        _editor.CaretOffset = 0;
        _editor.Focus();
    }

    /// <summary>树重建后把当前所有活着的会话重新点亮，非活动连接保持绿点。</summary>
    private void SyncTreeConnectionStates()
    {
        foreach (var name in _openSessions.Keys)
        {
            _tree.SetConnectionState(name, TreeConnectionState.Connected);
        }

        if (_session is not null)
        {
            _tree.SetConnectionState(_connectionName, TreeConnectionState.Connected);
        }
    }

    /// <summary>已保存的连接列表；读不出来就当空，不让列表错误影响主界面。</summary>
    private static IReadOnlyList<SavedConnection> SavedConnections()
    {
        try
        {
            return ConnectionStore.Default.List();
        }
        catch (Exception)
        {
            return Array.Empty<SavedConnection>();
        }
    }

    /// <summary>
    /// 连接成功后落一条记录：同名视为同一条，只更新连接串，不重复堆。
    /// 密码由 ConnectionStore 拆出来单独存，connections.json 里不留明文。
    /// </summary>
    private static void RememberConnection(ConnectionProfile profile)
    {
        try
        {
            var store = ConnectionStore.Default;
            var existing = store.Find(profile.Name);
            store.Save(
                ToSaved(profile, existing?.Id ?? string.Empty),
                sshPassword: profile.Tunnel?.Password,
                proxyPassword: profile.Proxy?.Password,
                saveDatabasePassword: profile.SavePassword);
        }
        catch (Exception ex)
        {
            Console.WriteLine("SAVE_CONN=" + ex.Message);
        }
    }

    /// <summary>自检用：写入树内搜索词，打印命中数。</summary>
    internal void TreeFilterForTest(string text)
    {
        var hits = _tree.ApplyFilter(text);
        Console.WriteLine("TREE_FILTER=" + text + " hits=" + hits);
    }

    /// <summary>自检用：新建查询页并写入一段文本，返回页签序号。</summary>
    internal int AddQueryTabForTest(string text)
    {
        var index = AddQueryTab();
        if (!string.IsNullOrEmpty(text))
        {
            SetSql(text);
        }

        return index;
    }

    /// <summary>调试用：当前页签总数。</summary>
    internal int DocumentTabCount => _docOrder.Count;

    /// <summary>自检用：切一次明暗，截图核对两套配色在运行时的效果。</summary>
    internal void ToggleThemeForTest() => ToggleTheme();

    /// <summary>自检用：切到结果区的某一页，截图核对页签选中态。</summary>
    internal void ShowResultTabForTest(string tab) =>
        ShowResultTab(tab.Equals("output", StringComparison.OrdinalIgnoreCase)
            ? ResultTab.Output
            : tab.Equals("plan", StringComparison.OrdinalIgnoreCase)
                ? ResultTab.Plan
                : ResultTab.Data);

    /// <summary>自检用：造一个连接对话框但不连，用来截图核对字段布局。</summary>
    internal ConnectDialog CreateConnectDialogForTest(string provider) =>
        new(_providers, provider, existingNames: SavedConnections().Select(static c => c.Name).ToArray());

    /// <summary>自检用：按已保存连接造一个编辑对话框，检查回填与布局。</summary>
    internal ConnectDialog? CreateEditDialogForTest(
        string connectionName,
        IReadOnlyList<string>? schemas = null)
    {
        var saved = SavedConnections().FirstOrDefault(
            connection => connection.Name.Equals(connectionName, StringComparison.OrdinalIgnoreCase));
        if (saved is null)
        {
            return null;
        }

        var profile = ConnectionStore.Default.ToProfile(saved.Name);
        var names = SavedConnections()
            .Where(connection => !connection.Id.Equals(saved.Id, StringComparison.OrdinalIgnoreCase))
            .Select(static connection => connection.Name)
            .ToArray();
        return new ConnectDialog(
            _providers,
            profile.ProviderId,
            profile,
            names,
            "编辑数据源",
            "保存",
            schemas,
            schemas is null ? null : new[] { "pg_catalog" });
    }

    /// <summary>自检用：按库里的真实 schema 造一个选择窗，不写设置。</summary>
    internal async Task<Window?> CreateSchemaPickerForTestAsync(string connectionName)
    {
        var saved = SavedConnections().FirstOrDefault(
            connection => connection.Name.Equals(connectionName, StringComparison.OrdinalIgnoreCase));
        if (saved is null)
        {
            return null;
        }

        var session = saved.Name.Equals(_connectionName, StringComparison.OrdinalIgnoreCase)
            ? _session
            : _openSessions.GetValueOrDefault(saved.Name);
        var temporary = session is null;
        if (session is null)
        {
            var profile = ConnectionStore.Default.ToProfile(saved.Name);
            session = await _host.OpenAsync(profile, CancellationToken.None);
        }
        try
        {
            var containers = await session.GetContainersAsync(CancellationToken.None);
            var all = containers
                .Where(static container => !container.Name.StartsWith("pg_toast", StringComparison.OrdinalIgnoreCase))
                .Select(static container => container.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var window = SchemaPickerWindow.ForTest(saved.Name, all, HiddenSchemasFor(saved.Name));
            window.Show(this);
            return window;
        }
        finally
        {
            if (temporary)
            {
                await session.DisposeAsync();
            }
        }
    }

    /// <summary>自检用：给当前表数据页写入筛选词。</summary>
    internal void FilterTableForTest(string text)
    {
        var table = CurrentTableDoc;
        if (table is null)
        {
            Console.WriteLine("FILTER none");
            return;
        }

        table.SetFilterForTest(text);
        Console.WriteLine("FILTER text=" + text);
    }

    /// <summary>自检用：打开搜索并写入查询词，可选直接执行第一条。</summary>
    internal void SearchForTest(string query, bool activate)
    {
        OpenSearch();
        var count = _search.SetQueryForTest(query);
        Console.WriteLine("SEARCH q=" + query + " count=" + count);
        if (activate && count > 0)
        {
            _search.ActivateForTest();
        }
    }

    /// <summary>自检用：打印当前表数据页选中行还原出的 INSERT 或 UPDATE 文本，并写一次剪贴板。</summary>
    internal async Task CopyRowForTestAsync(bool asUpdate)
    {
        var document = CurrentTableDoc;
        if (document is null)
        {
            Console.WriteLine("COPY_SQL none");
            return;
        }

        var result = document.Result;
        if (result is null || result.Rows.Count == 0)
        {
            Console.WriteLine("COPY_SQL none");
            return;
        }

        var row = document.SelectedRowIndex < 0 ? 0 : document.SelectedRowIndex;
        var sql = asUpdate
            ? CopyAsSql.Update(document.Schema, document.Table, result, row, document.KeyColumns)
            : CopyAsSql.Insert(document.Schema, document.Table, result, row);
        Console.WriteLine("COPY_SQL " + sql);

        var (message, error) = await document.CopyAsync(asUpdate);
        Console.WriteLine("COPY_CLIP " + (error ? "FAIL " : "PASS ") + message);
    }

    /// <summary>右键"生成 SELECT"：把限定表名的查询接在文档末尾，不执行。</summary>
    private void GenerateSelect(ObjectRef reference)
    {
        if (_session is null)
        {
            SetStatus("尚未连接");
            return;
        }

        ShowQueryEditor();
        var dialect = _session?.Dialect ?? SqlDialects.For("postgres");
        var qualified = dialect.Quote(reference.Container) + "." + dialect.Quote(reference.Name);
        var sql = dialect.Page("select * from " + qualified, 500, 0) + ";";
        var document = _editor.Document;
        var offset = document.TextLength;
        var prefix = offset == 0 ? string.Empty : Environment.NewLine + Environment.NewLine;
        document.Insert(offset, prefix + sql);
        _editor.TextArea.Caret.Offset = document.TextLength;
        _editor.Focus();
        SetStatus("已生成查询：" + reference.Name);
    }

    /// <summary>右键"查看 DDL"：右侧对象详情直接切到 DDL 页。</summary>
    private async void ShowDefinition(ObjectRef reference)
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("尚未连接");
            return;
        }

        _showObjectDetail.IsChecked = true;
        _objectPanel.IsVisible = true;
        await _objectPanel.ShowAsync(session, reference.Container, reference.Name, reference.Kind);
        await _objectPanel.ShowDdlAsync();
    }

    /// <summary>
    /// 双击表/视图：开的是这张表的数据页，不是把 select 语句塞进编辑器。
    /// 同一张表已经开着就切过去，重复双击不会叠出一堆一样的页签。
    /// </summary>
    private async Task<TableDocument?> OpenTableDocumentAsync(
        string container,
        string table,
        string? keyColumn = null,
        object? keyValue = null)
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("尚未连接");
            return null;
        }

        SharedObjectHistory.Instance.Record(new ObjectTarget(container, table));

        var key = string.IsNullOrEmpty(container) ? table : container + "." + table;
        var existing = _tableDocs.FindIndex(doc => string.Equals(doc.Key, key, StringComparison.Ordinal));
        if (existing >= 0)
        {
            ShowDocument(_docOrder.IndexOf(_tableDocs[existing]));
            if (keyColumn is not null)
            {
                _tableDocs[existing].FilterToKey(keyColumn, keyValue);
            }

            return _tableDocs[existing];
        }

        var document = new TableDocument(session, container, table, _settings.DefaultRowLimit);
        document.StatusSink = message => SetStatus(message);
        document.ForeignKeyJumpRequested += (foreignKey, value) => _ = JumpToForeignKeyAsync(foreignKey, value);
        document.SqlRequested += sql => _ = RunSqlInNewTabAsync(sql);
        document.ExportRequested += (format, result) => _ = ExportAsync(format, result);
        document.DdlRequested += () => _ = ShowTableDdlAsync(container, table);
        _tableDocs.Add(document);
        _docOrder.Add(document);
        _docHost.Children.Add(document);

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Icons.View("table", 13, Palette.Muted),
                new TextBlock
                {
                    Text = table,
                    FontSize = 12,
                    Foreground = Palette.TextStrong,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            },
        };

        var index = _docTabs.Add(header, closable: true);
        _docTabs.Select(index, raise: false);
        ShowDocument(index);
        SetStatus("正在读取 " + key);
        await document.ReloadAsync();
        SetStatus("已打开 " + key + " · " + document.RowSummary);
        if (keyColumn is not null)
        {
            document.FilterToKey(keyColumn, keyValue);
        }

        return document;
    }

    /// <summary>外键跳转：打开被引用的表并只留被引用的行。</summary>
    private async Task JumpToForeignKeyAsync(ForeignKeyInfo foreignKey, object? value)
    {
        SetStatus("外键跳转 " + foreignKey.RefContainer + "." + foreignKey.RefTable
                  + " · " + foreignKey.RefColumn + " = " + value);
        await OpenTableDocumentAsync(foreignKey.RefContainer, foreignKey.RefTable, foreignKey.RefColumn, value);
    }

    /// <summary>无人值守复核用：等价于在左树里双击一张表。</summary>
    internal Task<TableDocument?> OpenTableDocumentForTestAsync(string schema, string table) =>
        OpenTableDocumentAsync(schema, table);

    /// <summary>Ctrl+Q：光标处的对象名能对上已载入的对象就出浮层，对不上不猜。</summary>
    private async Task ShowQuickDocAsync()
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("尚未连接");
            return;
        }

        var word = CaretWord();
        if (word.Length == 0)
        {
            SetStatus("光标不在对象名上");
            return;
        }

        var name = word.Contains('.', StringComparison.Ordinal) ? word[(word.LastIndexOf('.') + 1)..] : word;
        var target = _tree.LoadedObjects()
            .FirstOrDefault(item => item.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
                                    && (item.Kind == "table" || item.Kind == "view"));
        if (target is null)
        {
            var column = await ResolveColumnAsync(session, word);
            if (column is { } found)
            {
                SetStatus("列文档 " + found.Table.Name + "." + found.Column);
                await _quickDoc.ShowColumnAsync(session, found.Table.Container, found.Table.Name, found.Column);
                return;
            }

            SetStatus("没有名为 " + word + " 的表、视图或列");
            return;
        }

        SetStatus("对象文档 " + target.Name);
        await _quickDoc.ShowAsync(session, target.Container, target.Name, target.Kind);
    }

    /// <summary>列名只在当前语句提到的表里找，找不到不猜。</summary>
    private async Task<(ObjectRef Table, string Column)?> ResolveColumnAsync(IDbSession session, string word)
    {
        var tableHint = string.Empty;
        var column = word;
        if (word.Contains('.', StringComparison.Ordinal))
        {
            var parts = word.Split('.');
            tableHint = parts[^2].Trim('"');
            column = parts[^1];
        }

        var statement = StatementAtCaret(_editor.Text ?? string.Empty, _editor.TextArea.Caret.Offset);
        var mentioned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (System.Text.RegularExpressions.Match match in
                 System.Text.RegularExpressions.Regex.Matches(
                     statement,
                     @"\b(?:from|join)\s+([A-Za-z_][\w$]*(?:\.[A-Za-z_][\w$]*)?)",
                     System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            mentioned.Add(match.Groups[1].Value);
            var dot = match.Groups[1].Value.LastIndexOf('.');
            if (dot > 0)
            {
                mentioned.Add(match.Groups[1].Value[(dot + 1)..]);
            }
        }

        var candidates = _tree.LoadedObjects()
            .Where(item => item.Kind is "table" or "view")
            .Where(item => tableHint.Length > 0
                ? item.Name.Equals(tableHint, StringComparison.OrdinalIgnoreCase)
                : mentioned.Contains(item.Name))
            .Take(4)
            .ToArray();

        foreach (var table in candidates)
        {
            try
            {
                var columns = await session.GetColumnsAsync(table.Container, table.Name, CancellationToken.None);
                if (columns.Any(item => item.Name.Equals(column, StringComparison.OrdinalIgnoreCase)))
                {
                    return (table, column);
                }
            }
            catch (ProviderException)
            {
                // 单张表读不到列就换下一张
            }
        }

        return null;
    }

    /// <summary>光标所在的标识符，含 schema 点号。</summary>
    private string CaretWord()
    {
        var text = _editor.Text ?? string.Empty;
        var offset = Math.Clamp(_editor.TextArea.Caret.Offset, 0, text.Length);
        var start = offset;
        while (start > 0 && IsWordChar(text[start - 1]))
        {
            start--;
        }

        var end = offset;
        while (end < text.Length && IsWordChar(text[end]))
        {
            end++;
        }

        return text[start..end];
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c is '_' or '$' or '.';

    private async Task CopyQualifiedNameAsync(string text)
    {
        var copied = await ClipboardText.SetAsync(this, text);
        SetStatus(copied ? "已复制 " + text : "复制失败", error: !copied);
    }

    /// <summary>无人值守复核用：写入 SQL 并把光标停在某个标识符上再按 Ctrl+Q。</summary>
    internal async Task QuickDocForTestAsync(string schema, string table)
    {
        _editor.Text = "select * from " + schema + "." + table + ";";
        var offset = _editor.Text.Length - 1;
        _editor.TextArea.Caret.Offset = offset;
        _editor.Focus();
        await ShowQuickDocAsync();
        await Task.Delay(500);
        Console.WriteLine("QDOC=" + _quickDoc.IsVisible + " TITLE=" + _quickDoc.ObjectName + " COLUMN=" + _quickDoc.ColumnName);
    }

    /// <summary>自检：光标停在列名上按 Ctrl+Q。</summary>
    internal async Task ColumnDocForTestAsync(string schema, string table, string column)
    {
        _editor.Text = "select " + column + " from " + schema + "." + table + ";";
        _editor.TextArea.Caret.Offset = 8;
        _editor.Focus();
        await ShowQuickDocAsync();
        await Task.Delay(500);
        Console.WriteLine("COLQDOC=" + _quickDoc.IsVisible + " COLUMN=" + _quickDoc.ColumnName + " TITLE=" + _quickDoc.ObjectName);
    }

    /// <summary>无人值守复核用：打开表，改一格，返回可编辑状态。</summary>
    internal async Task TableEditForTestAsync(string schema, string table, int row, int column, string value)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("TABLE_EDIT=NO_DOC");
            return;
        }

        Console.WriteLine("TABLE_EDIT " + document.DebugEditCell(row, column, value));
    }

    /// <summary>无人值守复核用：复制查询页与从剪贴板新建。</summary>
    internal async Task<string> DebugWorkspaceAsync()
    {
        var before = _queryDocs.Count;
        DuplicateCurrentDocument();
        var afterDup = _queryDocs.Count;
        var duplicatedTitle = _activeQuery?.Title;
        var clipboardWrite = await ClipboardText.SetAsync(this, "select 42 as answer");
        await NewQueryFromClipboardAsync();
        var clipboardText = _editor.Text;
        return "TABS=" + before + "->" + afterDup + " DUP_TITLE=" + duplicatedTitle +
               " CLIP_WRITE=" + (clipboardWrite ? "PASS" : "FAIL") +
               " CLIP=" + clipboardText.ReplaceLineEndings("|");
    }

    /// <summary>无人值守复核用：表数据页的 25 种扩展复制格式。</summary>
    internal async Task<string> DebugExtendedFormatsAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        return document is null ? "NO_DOC" : document.DebugExtendedFormats();
    }

    /// <summary>无人值守复核用：表数据页的列冻结/移动/排序/设 NULL/撤销。</summary>
    internal async Task TableGridOpsForTestAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("TABLE_GRID=NO_DOC");
            return;
        }

        Console.WriteLine("TABLE_GRID " + document.DebugGridColumnOps());
        Console.WriteLine("TABLE_EDITOPS " + document.DebugEditableOps());
    }

    /// <summary>无人值守复核用：打开表数据页并翻一页。</summary>
    internal async Task PageForTestAsync(string schema, string table, int direction)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("PAGE=NO_DOC");
            return;
        }

        Console.WriteLine(await document.DebugPageAsync(direction));
    }

    /// <summary>无人值守复核用：打开表数据页并跳到指定页。</summary>
    internal async Task PageToForTestAsync(string schema, string table, int page)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("GOTOPAGE=NO_DOC");
            return;
        }

        Console.WriteLine(await document.DebugPageToAsync(page));
    }

    /// <summary>无人值守复核用：统计表数据页当前筛选下的总行数。</summary>
    internal async Task CountForTestAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("COUNT=NO_DOC");
            return;
        }

        Console.WriteLine(await document.DebugCountAsync());
    }

    /// <summary>无人值守复核用：跳到表数据页最后一页。</summary>
    internal async Task LastPageForTestAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("LASTPAGE=NO_DOC");
            return;
        }

        Console.WriteLine(await document.DebugLastPageAsync());
    }

    /// <summary>无人值守复核用：打印表数据页最近一次执行的 SQL。</summary>
    internal async Task TableSqlForTestAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("TABLESQL=NO_DOC");
            return;
        }

        Console.WriteLine("TABLESQL " + document.LastSqlForTest);
    }

    /// <summary>无人值守复核用：把表数据页的改动提交回库。</summary>
    internal async Task TableCommitForTestAsync()
    {
        var document = CurrentTableDoc;
        if (document is null)
        {
            Console.WriteLine("TABLE_COMMIT=NO_DOC");
            return;
        }

        var ok = await document.DebugCommitAsync();
        Console.WriteLine("TABLE_COMMIT=" + (ok ? "PASS" : "FAIL"));
    }

    /// <summary>无人值守复核用：打开表并套一个服务端 WHERE。</summary>
    internal async Task WhereForTestAsync(string schema, string table, string where)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("WHERE=NO_DOC");
            return;
        }

        await document.SetWhereForTestAsync(where);
    }

    /// <summary>无人值守复核用：打开表并把某一列当外键双击。</summary>
    internal async Task ForeignKeyForTestAsync(string schema, string table, string column)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("FK=NO_DOC");
            return;
        }

        var index = -1;
        var result = document.Result;
        if (result is not null)
        {
            for (var i = 0; i < result.Columns.Count; i++)
            {
                if (result.Columns[i].Name.Equals(column, StringComparison.OrdinalIgnoreCase))
                {
                    index = i;
                    break;
                }
            }
        }

        Console.WriteLine("FK_KEYS=" + document.ForeignKeysForTest.Count + " FK_COLUMN=" + index);
        if (index >= 0)
        {
            document.ActivateCellForTest(index);
        }

        await Task.Delay(600);
        Console.WriteLine("FK_STATUS=" + StatusText);
    }

    /// <summary>文档页切换：按 _docOrder 里的顺序显示查询编辑器或某个数据页。</summary>
    private void ShowDocument(int index)
    {
        if (index < 0 || index >= _docOrder.Count)
        {
            return;
        }

        _docTabs.Select(index, raise: false);
        if (_emptyDoc is not null)
        {
            _emptyDoc.IsVisible = false;
        }

        var doc = _docOrder[index];
        var query = doc is QueryDocument;

        if (query && !ReferenceEquals(doc, _activeQuery))
        {
            StashActiveQuery();
            LoadQueryDocument((QueryDocument)doc);
        }
        else if (!query)
        {
            StashActiveQuery();
        }

        if (_queryDoc is not null)
        {
            _queryDoc.IsVisible = query;
        }

        for (var i = 0; i < _docOrder.Count; i++)
        {
            if (_docOrder[i] is TableDocument table)
            {
                table.IsVisible = i == index;
            }
        }

        // 结果区只在查询页显示；表数据页要占满整高，不能留着查询结果那条 320px 的空槽。
        if (_resultPanel is not null)
        {
            _resultPanel.IsVisible = query;
        }

        if (_resultSplitter is not null)
        {
            _resultSplitter.IsVisible = query && !_resultCollapsed;
        }

        ApplyResultLayout();

        if (query)
        {
            _editor.Focus();
        }
    }

    /// <summary>把编辑器当前内容写回它所属的查询页。</summary>
    private void StashActiveQuery()
    {
        if (_activeQuery is null)
        {
            return;
        }

        _activeQuery.Text = _editor.Text ?? string.Empty;
        _activeQuery.FilePath = _filePath;
        _activeQuery.SavedText = _savedText;
        _activeQuery.FileStamp = _fileStamp;
    }

    /// <summary>把某个查询页的内容装进编辑器。</summary>
    private void LoadQueryDocument(QueryDocument doc)
    {
        _activeQuery = doc;
        _filePath = doc.FilePath;
        _savedText = doc.SavedText;
        _fileStamp = doc.FileStamp;
        _editor.Text = doc.Text;
        UpdateFileTitle();
    }

    /// <summary>新建一个空白查询页并切过去。</summary>
    private int AddQueryTab()
    {
        var doc = new QueryDocument { Title = "查询 " + (_queryDocs.Count + 1) };
        var index = AttachQueryDocument(doc);
        _editor.Text = string.Empty;
        _editor.Focus();
        return index;
    }

    /// <summary>把查询文档挂到页签条并切过去，恢复关闭页与新建共用。</summary>
    private int AttachQueryDocument(QueryDocument doc)
    {
        StashActiveQuery();

        var text = new TextBlock
        {
            Text = doc.Title,
            FontSize = 12,
            Foreground = Palette.TextStrong,
            VerticalAlignment = VerticalAlignment.Center,
        };
        doc.HeaderText = text;
        RefreshQueryHeader(doc);

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { text },
        };

        _queryDocs.Add(doc);
        _docOrder.Add(doc);
        var index = _docTabs.Add(header, closable: true);
        ShowDocument(index);
        return index;
    }

    /// <summary>关页时留一份快照，Ctrl+Shift+T 可以按后进先出恢复。</summary>
    private void RememberClosedDocument(QueryDocument query)
    {
        _closedDocuments.Insert(0, new QueryDocument
        {
            Title = query.Title,
            Text = query.Text,
            FilePath = query.FilePath,
            SavedText = query.SavedText,
            FileStamp = query.FileStamp,
        });
        if (_closedDocuments.Count > 10)
        {
            _closedDocuments.RemoveAt(_closedDocuments.Count - 1);
        }
    }

    private void ReopenClosedDocument()
    {
        if (_closedDocuments.Count == 0)
        {
            SetStatus("没有可恢复的查询页");
            return;
        }

        var closed = _closedDocuments[0];
        _closedDocuments.RemoveAt(0);
        var index = AttachQueryDocument(new QueryDocument
        {
            Title = closed.Title,
            Text = closed.Text,
            FilePath = closed.FilePath,
            SavedText = closed.SavedText,
            FileStamp = closed.FileStamp,
        });
        ShowDocument(index);
        SetStatus("已恢复 " + closed.Title);
    }

    private void CycleDocument(int delta)
    {
        if (_docOrder.Count < 2)
        {
            return;
        }

        var next = (_docTabs.SelectedIndex + delta + _docOrder.Count) % _docOrder.Count;
        ShowDocument(next);
    }

    private void TrackNavigationPoint()
    {
        if (_navRestoring || _activeQuery is null)
        {
            return;
        }

        var offset = _editor.TextArea.Caret.Offset;
        var line = _editor.TextArea.Caret.Line;
        if (offset == _navGuardOffset && line == _navGuardLine)
        {
            return;
        }

        _navGuardOffset = -1;
        _navGuardLine = -1;
        if (_navIndex >= 0 && _navIndex < _navPoints.Count)
        {
            var last = _navPoints[_navIndex];
            if (ReferenceEquals(last.Doc, _activeQuery) && last.Line == line)
            {
                return;
            }
        }

        if (_navIndex < _navPoints.Count - 1)
        {
            _navPoints.RemoveRange(_navIndex + 1, _navPoints.Count - _navIndex - 1);
        }

        _navPoints.Add((_activeQuery, line, _editor.TextArea.Caret.Column));
        if (_navPoints.Count > 100)
        {
            _navPoints.RemoveAt(0);
        }

        _navIndex = _navPoints.Count - 1;
    }

    private void NavigateBack()
    {
        // 对象历史优先：刚在结构树或对象检索里跳过去，后退应该先回到上一个对象，
        // 对象历史走完了再退回编辑器光标位置。
        if (SharedObjectHistory.Instance.GoBack(out ObjectTarget? target) && target is not null)
        {
            _ = OpenTableDocumentAsync(target.Schema, target.Name);
            SetStatus("对象导航后退：" + target.Qualified);
            return;
        }

        if (_navIndex <= 0)
        {
            SetStatus("没有更早的导航位置");
            return;
        }

        _navIndex--;
        ApplyNavigationPoint(_navPoints[_navIndex]);
    }

    private void NavigateForward()
    {
        if (SharedObjectHistory.Instance.GoForward(out ObjectTarget? target) && target is not null)
        {
            _ = OpenTableDocumentAsync(target.Schema, target.Name);
            SetStatus("对象导航前进：" + target.Qualified);
            return;
        }

        if (_navIndex < 0 || _navIndex >= _navPoints.Count - 1)
        {
            SetStatus("没有更晚的导航位置");
            return;
        }

        _navIndex++;
        ApplyNavigationPoint(_navPoints[_navIndex]);
    }

    private void ApplyNavigationPoint((QueryDocument Doc, int Line, int Column) point)
    {
        var index = _docOrder.IndexOf(point.Doc);
        if (index < 0)
        {
            return;
        }

        if (_docTabs.SelectedIndex != index)
        {
            ShowDocument(index);
        }

        _navRestoring = true;
        try
        {
            var line = Math.Clamp(point.Line, 1, _editor.Document.LineCount);
            _editor.TextArea.Caret.Line = line;
            _editor.TextArea.Caret.Column = Math.Clamp(point.Column, 1,
                _editor.Document.GetLineByNumber(line).Length + 1);
            _navGuardOffset = _editor.TextArea.Caret.Offset;
            _navGuardLine = _editor.TextArea.Caret.Line;
            _editor.TextArea.Caret.BringCaretToView();
            _editor.Focus();
        }
        finally
        {
            _navRestoring = false;
        }

        SetStatus(DocumentTitle(point.Doc) + " · 第 " + point.Line + " 行");
    }

    private void ShowNavigationHistory()
    {
        var text = _navPoints.Count == 0
            ? "还没有导航记录。在编辑器里移动光标或切换页签后会自动记录。"
            : string.Join(Environment.NewLine, _navPoints.Select((point, index) =>
                (index == _navIndex ? "→ " : "  ") + DocumentTitle(point.Doc) + " : 第 " + point.Line + " 行"));
        _ = new InfoWindow("导航历史", _navPoints.Count + " 个位置", text).ShowDialog(this);
    }

    private void ClearNavigationHistory()
    {
        _navPoints.Clear();
        _navIndex = -1;
        SetStatus("导航历史已清除");
    }

    private void GoToLastEdit()
    {
        if (_lastEdit is not { } edit)
        {
            SetStatus("还没有编辑记录");
            return;
        }

        if (edit.Doc is not null)
        {
            var index = _docOrder.IndexOf(edit.Doc);
            if (index >= 0 && _docTabs.SelectedIndex != index)
            {
                ShowDocument(index);
            }
        }

        _navRestoring = true;
        try
        {
            _editor.TextArea.Caret.Offset = Math.Clamp(edit.Offset, 0, _editor.Document.TextLength);
            _navGuardOffset = _editor.TextArea.Caret.Offset;
            _navGuardLine = _editor.TextArea.Caret.Line;
            _editor.TextArea.Caret.BringCaretToView();
            _editor.Focus();
        }
        finally
        {
            _navRestoring = false;
        }

        SetStatus("已回到上次编辑位置");
    }

    private HashSet<int> ActiveBookmarks()
    {
        if (_activeQuery is null)
        {
            return new HashSet<int>();
        }

        if (!_bookmarks.TryGetValue(_activeQuery, out var lines))
        {
            lines = new HashSet<int>();
            _bookmarks[_activeQuery] = lines;
        }

        return lines;
    }

    private void ToggleBookmark()
    {
        if (_activeQuery is null)
        {
            SetStatus("表数据页不能加书签", error: true);
            return;
        }

        var line = _editor.TextArea.Caret.Line;
        var lines = ActiveBookmarks();
        var added = lines.Add(line);
        if (!added)
        {
            lines.Remove(line);
        }

        RefreshBookmarks();
        SetStatus(added ? "已加书签：第 " + line + " 行" : "已移除书签：第 " + line + " 行");
    }

    private void RefreshBookmarks()
    {
        _bookmarkColorizer.SetLines(ActiveBookmarkLines());
        _bookmarkMargin.InvalidateVisual();
        _editor.TextArea.TextView.InvalidateVisual();
    }

    private void GoToAdjacentBookmark(bool forward)
    {
        var lines = ActiveBookmarks();
        if (lines.Count == 0)
        {
            SetStatus("当前页没有书签");
            return;
        }

        var current = _editor.TextArea.Caret.Line;
        var ordered = lines.OrderBy(item => item).ToList();
        var target = forward
            ? ordered.FirstOrDefault(item => item > current, ordered[0])
            : ordered.LastOrDefault(item => item < current, ordered[^1]);
        _editor.TextArea.Caret.Line = target;
        _editor.TextArea.Caret.Column = 1;
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();
        SetStatus("书签：第 " + target + " 行");
    }

    private void ClearBookmarks()
    {
        if (_activeQuery is not null)
        {
            _bookmarks.Remove(_activeQuery);
        }

        RefreshBookmarks();
        SetStatus("当前页书签已清除");
    }

    private Dictionary<int, int> ActiveSlots()
    {
        if (_activeQuery is null)
        {
            return new Dictionary<int, int>();
        }

        if (!_bookmarkSlots.TryGetValue(_activeQuery, out var slots))
        {
            slots = new Dictionary<int, int>();
            _bookmarkSlots[_activeQuery] = slots;
        }

        return slots;
    }

    private IReadOnlyCollection<int> ActiveBookmarkLines()
    {
        var lines = new HashSet<int>(ActiveBookmarks());
        foreach (var line in ActiveSlots().Values)
        {
            lines.Add(line);
        }

        foreach (var line in ActiveLetterSlots().Values)
        {
            lines.Add(line);
        }

        return lines;
    }

    private void SetBookmarkSlot(int slot)
    {
        if (_activeQuery is null)
        {
            SetStatus("表数据页不能加书签", error: true);
            return;
        }

        ActiveSlots()[slot] = _editor.TextArea.Caret.Line;
        RefreshBookmarks();
        SetStatus("书签 " + slot + " → 第 " + _editor.TextArea.Caret.Line + " 行");
    }

    private void GoToBookmarkSlot(int slot)
    {
        if (!ActiveSlots().TryGetValue(slot, out var line))
        {
            SetStatus("书签 " + slot + " 未设置");
            return;
        }

        _editor.TextArea.Caret.Line = Math.Clamp(line, 1, _editor.Document.LineCount);
        _editor.TextArea.Caret.Column = 1;
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();
        SetStatus("跳到书签 " + slot);
    }

    private void ClearBookmarkSlots()
    {
        if (_activeQuery is not null)
        {
            _bookmarkSlots.Remove(_activeQuery);
        }

        RefreshBookmarks();
        SetStatus("编号书签已清除");
    }

    private void ShowBookmarkSlots()
    {
        var slots = ActiveSlots().OrderBy(pair => pair.Key).ToList();
        var text = slots.Count == 0
            ? "还没有编号书签。按 Ctrl+Shift+1 到 Ctrl+Shift+9 设置。"
            : string.Join(Environment.NewLine, slots.Select(pair =>
                "Ctrl+" + pair.Key + "  →  第 " + pair.Value + " 行  " +
                _editor.Document.GetText(_editor.Document.GetLineByNumber(
                    Math.Clamp(pair.Value, 1, _editor.Document.LineCount))).Trim()));
        _ = new InfoWindow("编号书签", slots.Count + " 个", text).ShowDialog(this);
    }

    private void ShowBookmarks()
    {
        var lines = ActiveBookmarks().OrderBy(item => item).ToList();
        var text = lines.Count == 0
            ? "当前页没有书签。按 F11 在当前行加书签。"
            : string.Join(Environment.NewLine, lines.Select(line =>
                "第 " + line + " 行  " + _editor.Document.GetText(_editor.Document.GetLineByNumber(line)).Trim()));
        _ = new InfoWindow("书签", lines.Count + " 个书签", text).ShowDialog(this);
    }

    private void GoToAdjacentBlankLine(bool forward)
    {
        var document = _editor.Document;
        if (document.LineCount == 0)
        {
            return;
        }

        var line = _editor.TextArea.Caret.Line;
        for (var step = 1; step <= document.LineCount; step++)
        {
            var number = forward
                ? (line + step - 1) % document.LineCount + 1
                : (line - step - 1 + document.LineCount * 2) % document.LineCount + 1;
            if (_editor.Document.GetText(_editor.Document.GetLineByNumber(number)).Trim().Length == 0)
            {
                _editor.TextArea.Caret.Line = number;
                _editor.TextArea.Caret.Column = 1;
                _editor.TextArea.Caret.BringCaretToView();
                _editor.Focus();
                SetStatus("空行：第 " + number + " 行");
                return;
            }
        }

        SetStatus("没有空行");
    }

    private void GoToAdjacentStatement(bool forward)
    {
        var text = _editor.Text ?? string.Empty;
        var range = CurrentStatementRange();
        if (forward)
        {
            var from = range?.End ?? _editor.TextArea.Caret.Offset;
            var semi = text.IndexOf(';', Math.Clamp(from, 0, text.Length));
            if (semi < 0)
            {
                SetStatus("已经是最后一条语句");
                return;
            }

            var start = semi + 1;
            while (start < text.Length && char.IsWhiteSpace(text[start]))
            {
                start++;
            }

            MoveCaretTo(start);
            SetStatus("下一条语句");
        }
        else
        {
            var from = range?.Start ?? _editor.TextArea.Caret.Offset;
            var semi = text.LastIndexOf(';', Math.Max(0, from - 1));
            if (semi < 0)
            {
                SetStatus("已经是第一条语句");
                return;
            }

            var previous = text.LastIndexOf(';', Math.Max(0, semi - 1));
            var start = previous + 1;
            while (start < text.Length && char.IsWhiteSpace(text[start]))
            {
                start++;
            }

            MoveCaretTo(start);
            SetStatus("上一条语句");
        }
    }

    private void GoToDocumentEdge(bool last)
    {
        var document = _editor.Document;
        var line = last ? document.LineCount : 1;
        _editor.TextArea.Caret.Line = line;
        _editor.TextArea.Caret.Column = last
            ? Math.Max(1, document.GetLineByNumber(line).Length + 1)
            : 1;
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();
    }

    private (int Start, int Length) CurrentWordRange()
    {
        var text = _editor.Text ?? string.Empty;
        var caret = Math.Clamp(_editor.TextArea.Caret.Offset, 0, text.Length);
        var start = caret;
        var end = caret;
        while (start > 0 && IsWordChar(text[start - 1]))
        {
            start--;
        }

        while (end < text.Length && IsWordChar(text[end]))
        {
            end++;
        }

        return (start, Math.Max(1, end - start));
    }

    private void SelectCurrentWord()
    {
        var (start, length) = CurrentWordRange();
        _editor.Select(start, length);
        _editor.Focus();
    }

    private void ExpandSelection()
    {
        var selection = _editor.TextArea.Selection;
        var current = selection.IsEmpty
            ? (Start: -1, Length: 0)
            : (Start: selection.SurroundingSegment.Offset, Length: selection.SurroundingSegment.Length);
        if (_selectionPath.Count == 0
            || current.Start != _selectionPath[^1].Start
            || current.Length != _selectionPath[^1].Length)
        {
            _selectionPath.Clear();
            if (!selection.IsEmpty)
            {
                _selectionPath.Add(current);
            }
        }

        var baseRange = _selectionPath.Count > 0 ? _selectionPath[^1] : CurrentWordRange();
        var next = NextSelectionRange(baseRange);
        if (next.Length <= baseRange.Length && next.Length < _editor.Document.TextLength)
        {
            next = (0, _editor.Document.TextLength);
        }

        if (next == baseRange && _selectionPath.Count > 0)
        {
            SetStatus("已经选到整篇");
            return;
        }

        _selectionPath.Add(next);
        _editor.Select(next.Start, next.Length);
        _editor.TextArea.Caret.Offset = next.Start + next.Length;
        SetStatus("已扩大选区");
    }

    private (int Start, int Length) NextSelectionRange((int Start, int Length) range)
    {
        var document = _editor.Document;
        var line = document.GetLineByOffset(Math.Clamp(range.Start, 0, document.TextLength));
        var lineRange = (Start: line.Offset, Length: line.Length);
        var statement = CurrentStatementRange();
        if (statement is { } found)
        {
            if (range.Start == found.Start && range.Length == found.Length)
            {
                return (0, document.TextLength);
            }

            if (range.Start == lineRange.Start && range.Length >= lineRange.Length)
            {
                return (found.Start, found.Length);
            }
        }

        if (range.Start >= lineRange.Start && range.Start + range.Length <= line.Offset + line.Length)
        {
            return lineRange;
        }

        return (0, document.TextLength);
    }

    private void ShrinkSelection()
    {
        if (_selectionPath.Count == 0)
        {
            SetStatus("没有可缩小的选区");
            return;
        }

        _selectionPath.RemoveAt(_selectionPath.Count - 1);
        if (_selectionPath.Count == 0)
        {
            _editor.Select(_editor.TextArea.Caret.Offset, 0);
        }
        else
        {
            var range = _selectionPath[^1];
            _editor.Select(range.Start, range.Length);
            _editor.TextArea.Caret.Offset = range.Start + range.Length;
        }

        _editor.Focus();
    }

    private void GoToAdjacentOccurrence(bool forward)
    {
        var selection = _editor.TextArea.Selection;
        var needle = selection.IsEmpty ? CurrentWordText() : selection.GetText();
        if (string.IsNullOrEmpty(needle))
        {
            SetStatus("先选中要查找的文本");
            return;
        }

        var text = _editor.Text ?? string.Empty;
        var anchor = selection.IsEmpty
            ? _editor.TextArea.Caret.Offset
            : (forward ? selection.SurroundingSegment.Offset + selection.SurroundingSegment.Length : selection.SurroundingSegment.Offset);
        var index = forward
            ? text.IndexOf(needle, Math.Clamp(anchor, 0, text.Length), StringComparison.Ordinal)
            : text.LastIndexOf(needle, Math.Clamp(anchor - 1, 0, Math.Max(0, text.Length - 1)), StringComparison.Ordinal);
        if (index < 0)
        {
            index = forward
                ? text.IndexOf(needle, 0, StringComparison.Ordinal)
                : text.LastIndexOf(needle, Math.Max(0, text.Length - 1), StringComparison.Ordinal);
        }

        if (index < 0)
        {
            SetStatus("没有其他匹配");
            return;
        }

        _editor.Select(index, needle.Length);
        _editor.TextArea.Caret.Offset = index + needle.Length;
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();
    }

    private string CurrentWordText()
    {
        var (start, length) = CurrentWordRange();
        var text = _editor.Text ?? string.Empty;
        return start >= 0 && start + length <= text.Length ? text.Substring(start, length) : string.Empty;
    }

    private void MoveCaretTo(int offset)
    {
        _editor.TextArea.Caret.Offset = Math.Clamp(offset, 0, _editor.Document.TextLength);
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();
    }

    private ResultGridView ActiveGrid
    {
        get
        {
            var index = _docTabs.SelectedIndex;
            return index >= 0 && index < _docOrder.Count && _docOrder[index] is TableDocument table
                ? table.Grid
                : _grid;
        }
    }

    private void ShowFrequencyWindow()
    {
        var text = ActiveGrid.FrequencyText();
        if (text.Length == 0)
        {
            SetStatus("先定位到有结果的列");
            return;
        }

        var column = ActiveGrid.CurrentOutputColumn;
        var result = ActiveGrid.Result;
        var name = result is not null && column >= 0 && column < result.Columns.Count
            ? result.Columns[column].Name
            : "当前列";
        _ = new InfoWindow("值分布 · " + name, "按出现次数排序", text).ShowDialog(this);
    }

    private async Task CopyFrequencyAsync()
    {
        var text = ActiveGrid.FrequencyText();
        if (text.Length == 0)
        {
            SetStatus("先定位到有结果的列");
            return;
        }

        var copied = await ClipboardText.SetAsync(this, text);
        SetStatus(copied ? "已复制值分布" : "复制失败：剪贴板不可用", error: !copied);
    }

    private void ShowTransposeWindow()
    {
        var text = ActiveGrid.TransposeText();
        if (text.Length == 0)
        {
            SetStatus("没有可转置的结果");
            return;
        }

        _ = new InfoWindow("转置结果", "列变成行，最多 200 行", text).ShowDialog(this);
    }

    private async Task CopyTransposeAsync()
    {
        var text = ActiveGrid.TransposeText();
        if (text.Length == 0)
        {
            SetStatus("没有可转置的结果");
            return;
        }

        var copied = await ClipboardText.SetAsync(this, text);
        SetStatus(copied ? "已复制转置 TSV" : "复制失败：剪贴板不可用", error: !copied);
    }

    private async Task CopyGridTextAsync(string text, string success)
    {
        if (text.Length == 0)
        {
            SetStatus("当前列没有可复制的内容");
            return;
        }

        var copied = await ClipboardText.SetAsync(this, text);
        SetStatus(copied ? success : "复制失败：剪贴板不可用", error: !copied);
    }

    private async Task FindInGridAsync()
    {
        if (ActiveGrid.TotalRowCount == 0)
        {
            SetStatus("当前没有结果可查找", error: true);
            return;
        }

        var needle = await PromptWindow.ShowAsync(
            this,
            "在结果中查找",
            "按单元格文本查找，不区分大小写",
            _lastGridFind,
            "查找",
            "从当前单元格之后开始，命中即选中；不会过滤结果。");
        if (needle is null)
        {
            return;
        }

        _lastGridFind = needle;
        FindNextInGrid();
    }

    private void FindNextInGrid()
    {
        if (_lastGridFind.Length == 0)
        {
            SetStatus("先输入要查找的文本", error: true);
            return;
        }

        SetStatus(ActiveGrid.FindNext(_lastGridFind, forward: true)
            ? "已定位：" + _lastGridFind
            : "未找到：" + _lastGridFind, error: false);
    }

    internal string DebugRenameColumn(string alias)
    {
        ActiveGrid.RenameColumn(0, alias);
        return "RENAMECOL " + ActiveGrid.DisplayColumnNameAt(0) + " RAW=" + ActiveGrid.ColumnNameAt(0);
    }

    internal string DebugGroupSummary() => ActiveGrid.DebugGroupSummary();

    internal string DebugMultiSort() => ActiveGrid.DebugMultiSort();

    internal string DebugTreeTable() => ActiveGrid.DebugTreeTable();

    internal string DebugGridActions() => ActiveGrid.DebugGridActions();

    internal string DebugRenameTab(string name)
    {
        if (_activeQuery is null)
        {
            return "RENAMETAB no_query";
        }

        _activeQuery.Title = name;
        if (_activeQuery.HeaderText is { } label)
        {
            label.Text = name;
        }

        return "RENAMETAB " + _activeQuery.Title + " header=" + (_activeQuery.HeaderText?.Text ?? "-");
    }

    internal string DebugHideOtherColumns() => ActiveGrid.DebugHideOtherColumns();

    internal async Task<string> DebugUsagesAsync(string schema, string table)
    {
        if (_session is null)
        {
            return "USAGE 尚未连接";
        }

        var result = await _session.ExecuteAsync(
            DataSurf.Core.Schema.SchemaUsage.FindingsSql(schema, table),
            CancellationToken.None);
        var rows = result.Rows
            .Select(static row => (
                Kind: Convert.ToString(row.Length > 0 ? row[0] : null) ?? string.Empty,
                Name: Convert.ToString(row.Length > 1 ? row[1] : null) ?? string.Empty))
            .ToArray();
        return "USAGE count=" + rows.Length + " first=" + (rows.Length == 0 ? "-" : rows[0].Name);
    }

    internal async Task<string> DebugInsertTemplateAsync(string schema, string table)
    {
        if (_session is null)
        {
            return "INSERT 尚未连接";
        }

        var columns = await _session.GetColumnsAsync(schema, table, CancellationToken.None);
        var sql = DataSurf.Core.Schema.InsertTemplateGenerator.Create(schema, table, columns);
        return "INSERT len=" + sql.Length + " head=" + sql.Split('\n')[0];
    }

    internal async Task<string> DebugDdlAsync(string schema, string table)
    {
        if (_session is null)
        {
            return "DDL 尚未连接";
        }

        var columns = await _session.GetColumnsAsync(schema, table, CancellationToken.None);
        var ddl = DataSurf.Core.Schema.TableDdlGenerator.CreateTable(schema, table, columns, _session.Dialect);
        return "DDL lines=" + ddl.Split('\n').Length
                             + " columns=" + columns.Count
                             + " pk=" + columns.Count(static column => column.IsPrimaryKey)
                             + " head=" + ddl.Split('\n')[0];
    }

    internal async Task<string> DebugTransactionAsync()
    {
        if (_session is null)
        {
            return "TX 尚未连接";
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token = timeout.Token;
        await _session.ExecuteAsync("create table if not exists ds_tx_probe(v int)", token);
        await _session.ExecuteAsync("delete from ds_tx_probe", token);
        await _session.BeginAsync(token);
        var began = _session.InTransaction;
        await _session.ExecuteAsync("insert into ds_tx_probe values (1)", token);
        await _session.RollbackAsync(token);
        var afterRollback = _session.InTransaction;
        var rows = await _session.ExecuteAsync("select count(*) from ds_tx_probe", token);
        var remaining = rows.Rows.Count > 0 && rows.Rows[0].Length > 0
            ? System.Convert.ToString(rows.Rows[0][0], System.Globalization.CultureInfo.InvariantCulture)
            : "?";
        await _session.ExecuteAsync("drop table if exists ds_tx_probe", token);
        return "TX began=" + (began ? 1 : 0) + " after=" + (afterRollback ? 1 : 0) + " remaining=" + remaining;
    }

    private async Task RunSqlInNewTabAsync(string sql)
    {
        AddQueryTab();
        SetSql(sql);
        SetStatus("已生成反向引用查询，执行中");
        await ExecuteAsync();
    }

    /// <summary>重命名当前查询页签；表页签名称跟表走，不在这里改。</summary>
    private async Task RenameActiveTabAsync()
    {
        if (_activeQuery is null)
        {
            SetStatus(CurrentTableDoc is null ? "没有活动页签" : "表页签名称跟表名走，不能单独改名", error: true);
            return;
        }

        var name = await PromptWindow.ShowAsync(
            this,
            "重命名页签",
            "页签名称",
            _activeQuery.Title,
            "确定",
            "只改页签显示名，不影响文件与 SQL。");
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        _activeQuery.Title = name.Trim();
        if (_activeQuery.HeaderText is { } label)
        {
            label.Text = _activeQuery.Title;
        }

        SetStatus("页签已重命名为 " + _activeQuery.Title);
    }

    internal void ShowCellTextInEditor(string text) => ShowTextInEditor("单元格", text);

    internal string DebugShowInEditor(string column, string text)
    {
        ShowTextInEditor(column, text);
        return "EDITOROPEN tabs=" + _docOrder.Count + " len=" + _editor.Document.TextLength;
    }

    internal string DebugHistory()
    {
        var original = _editor.Text ?? string.Empty;
        NavigateHistory(-1);
        var first = _editor.Text ?? string.Empty;
        NavigateHistory(-1);
        var second = _editor.Text ?? string.Empty;
        NavigateHistory(1);
        var back = _editor.Text ?? string.Empty;
        NavigateHistory(1);
        var draft = _editor.Text ?? string.Empty;
        var result = "HISTORY count=" + (_historyBrowser?.Count ?? 0)
                                    + " first=" + first.Length
                                    + " second=" + second.Length
                                    + " back=" + back.Length
                                    + " draft=" + draft.Length
                                    + " restored=" + (draft == original ? 1 : 0);
        _editor.Document.Replace(0, _editor.Document.TextLength, original);
        return result;
    }

    /// <summary>在当前控制台里上下翻查询历史；翻到最新再往下回到翻之前的草稿。</summary>
    private void NavigateHistory(int direction)
    {
        var entries = _history.Snapshot()
            .Where(entry => string.IsNullOrEmpty(_connectionName)
                            || entry.Connection.Equals(_connectionName, StringComparison.OrdinalIgnoreCase))
            .Select(static entry => entry.Sql)
            .ToArray();
        if (entries.Length == 0)
        {
            entries = _history.Snapshot().Select(static entry => entry.Sql).ToArray();
        }

        if (entries.Length == 0)
        {
            SetStatus("当前连接没有查询历史", error: true);
            return;
        }

        if (_historyBrowser is null || (_historyBrowser.AtDraft && direction < 0))
        {
            _historyBrowser = new QueryHistoryBrowser(entries);
        }

        var moved = direction < 0
            ? _historyBrowser.Previous(_editor.Text ?? string.Empty)
            : _historyBrowser.Next();
        if (!moved)
        {
            SetStatus(direction < 0 ? "已经到最早一条历史语句" : "已经在最新草稿");
            return;
        }

        var sql = _historyBrowser.Current;
        _editor.Document.Replace(0, _editor.Document.TextLength, sql);
        _editor.TextArea.Caret.Offset = sql.Length;
        SetStatus(_historyBrowser.AtDraft
            ? "已回到翻历史前的草稿"
            : "历史 " + _historyBrowser.Position + " / " + _historyBrowser.Count);
    }

    private async Task CompareCurrentCellAsync(string column, string text)
    {
        var clipboard = await ClipboardText.TryGetAsync(this) ?? string.Empty;
        CellCompareWindow.ShowFor(column, text, clipboard, this);
    }

    private async Task RenameGridColumnAsync(int index, string current)
    {
        var name = await PromptWindow.ShowAsync(
            this,
            "重命名列",
            "列头显示名称",
            current,
            "确定",
            "只改列头显示，不改结果列、排序与 SQL；留空恢复原名。");
        if (name is null)
        {
            return;
        }

        ActiveGrid.RenameColumn(index, name);
    }

    /// <summary>把单元格值放进一个新查询页，只做文本承载，不自动执行。</summary>
    private void ShowTextInEditor(string column, string text)
    {
        AddQueryTab();
        _editor.Document.Text = text;
        _editor.TextArea.Caret.Offset = 0;
        _editor.Focus();
        SetStatus("已在编辑器中打开 " + column + " · " + text.Length + " 字符");
    }

    private void ShowCurrentCell()
    {
        if (!ActiveGrid.TryGetCurrentCell(out var column, out var value))
        {
            SetStatus("先选中一个单元格", error: true);
            return;
        }

        CellTextWindow.ShowFor(column, ActiveGrid.CurrentRowNumber, value?.ToString() ?? string.Empty, this);
    }

    private async Task SaveCurrentCellAsync()
    {
        if (!ActiveGrid.TryGetCurrentCell(out var column, out var value))
        {
            SetStatus("先选中一个单元格", error: true);
            return;
        }

        var binary = value as byte[];
        var safe = string.Concat(column.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = binary is null ? "单元格另存为" : "LOB 另存为",
            SuggestedFileName = (string.IsNullOrWhiteSpace(safe) ? "cell" : safe) + (binary is null ? ".txt" : ".bin"),
            DefaultExtension = binary is null ? "txt" : "bin",
            FileTypeChoices = binary is null
                ? new[]
                {
                    new FilePickerFileType("文本") { Patterns = new[] { "*.txt" } },
                    new FilePickerFileType("全部文件") { Patterns = new[] { "*" } },
                }
                : new[]
                {
                    new FilePickerFileType("二进制") { Patterns = new[] { "*.bin", "*.dat" } },
                    new FilePickerFileType("全部文件") { Patterns = new[] { "*" } },
                },
        });
        if (file is null)
        {
            return;
        }

        await using var stream = await file.OpenWriteAsync();
        if (binary is not null)
        {
            await stream.WriteAsync(binary);
            SetStatus("已保存 LOB 到 " + file.Name + " · " + binary.Length + " 字节");
            return;
        }

        var text = value?.ToString() ?? string.Empty;
        await using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false));
        await writer.WriteAsync(text);
        SetStatus("已保存单元格到 " + file.Name + " · " + text.Length + " 字符");
    }

    private void ShowEditDmlPreview()
    {
        var (count, text) = BuildEditDmlPreview();
        if (text.StartsWith("错误：", StringComparison.Ordinal))
        {
            SetStatus(text[3..], error: true);
            return;
        }

        new InfoWindow(
            "预览 DML",
            count + " 条 UPDATE · 尚未执行",
            count == 0 ? "没有待提交的修改" : text).ShowDialog(this);
    }

    private (int Count, string Text) BuildEditDmlPreview()
    {
        if (_session is null || !ActiveGrid.HasEdits)
        {
            return (0, "错误：没有待提交的修改");
        }

        if (_tableColumns.Count == 0 && ActiveGrid.TargetColumns.Count == 0)
        {
            return (0, "错误：没有读到目标表结构，无法生成 UPDATE");
        }

        var targetColumns = ActiveGrid.TargetColumns.Count > 0 ? ActiveGrid.TargetColumns : _tableColumns;
        var targetSchema = ActiveGrid.TargetColumns.Count > 0 ? ActiveGrid.TargetSchema : _targetSchema;
        var targetTable = ActiveGrid.TargetColumns.Count > 0 ? ActiveGrid.TargetTable : _targetTable;

        var result = ActiveGrid.Result;
        if (result is null)
        {
            return (0, "错误：当前没有结果");
        }

        var names = result.Columns.Select(static column => column.Name).ToArray();
        var lines = new List<string>();
        try
        {
            foreach (var (row, cells) in ActiveGrid.PendingEdits())
            {
                var normalChanges = new List<CellChange>();
                var defaultColumns = new List<string>();
                foreach (var (column, value) in cells)
                {
                    if (column < 0 || column >= names.Length)
                    {
                        continue;
                    }

                    if (value is DefaultCellValue)
                    {
                        defaultColumns.Add(names[column]);
                    }
                    else
                    {
                        normalChanges.Add(new CellChange(names[column], value));
                    }
                }

                if (normalChanges.Count == 0 && defaultColumns.Count == 0)
                {
                    continue;
                }

                var originals = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < names.Length && i < row.Length; i++)
                {
                    originals[names[i]] = row[i];
                }

                var parameters = new List<object?>();
                string sql;
                if (normalChanges.Count > 0)
                {
                    var plan = UpdatePlanner.PlanWithDefaults(targetSchema, targetTable, targetColumns, originals, normalChanges, defaultColumns);
                    sql = plan.Sql;
                    parameters = plan.Parameters.ToList();
                }
                else
                {
                    var defaultPlan = BuildDefaultUpdateSql(targetSchema, targetTable, targetColumns, originals, defaultColumns);
                    sql = defaultPlan.Sql;
                }

                lines.Add(sql);
                lines.Add("-- 参数：" + string.Join(", ", parameters.Select(static parameter => parameter?.ToString() ?? "NULL")));
            }
        }
        catch (ProviderException error)
        {
            return (0, "错误：" + error.Message);
        }

        return (lines.Count / 2, string.Join(Environment.NewLine + Environment.NewLine, lines));
    }

    /// <summary>整行都置默认值时的预览 UPDATE：标识符与主键条件复用 planner 的方言口径，值关键字 DEFAULT 为标准 SQL。</summary>
    private static (string Sql, IReadOnlyList<object?> Parameters) BuildDefaultUpdateSql(
        string schema,
        string table,
        IReadOnlyList<ColumnInfo> columns,
        IReadOnlyDictionary<string, object?> originals,
        IReadOnlyList<string> defaultColumns)
    {
        var assignments = defaultColumns
            .Select(static column => UpdatePlanner.Quote(column) + " = DEFAULT");
        var keys = columns.Where(static column => column.IsPrimaryKey).ToArray();
        var conditions = new List<string>();
        var parameters = new List<object?>();
        foreach (var key in keys)
        {
            if (!originals.TryGetValue(key.Name, out var keyValue) || keyValue is null)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "缺少主键值：" + key.Name + "，无法定位要修改的行");
            }

            parameters.Add(keyValue);
            conditions.Add(UpdatePlanner.Quote(key.Name) + " = @p" + parameters.Count);
        }

        var sql = "update " + UpdatePlanner.Qualified(schema, table)
            + " set " + string.Join(", ", assignments)
            + " where " + string.Join(" and ", conditions);
        return (sql, parameters);
    }

    /// <summary>重新执行产生当前结果的 SQL，重载后还原列顺序、别名、取值筛选与按列条件。</summary>
    private async Task ReloadCurrentResultAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (string.IsNullOrWhiteSpace(_lastSql))
        {
            SetStatus("当前没有可重新执行的结果查询", error: true);
            return;
        }

        var grid = ActiveGrid;
        var order = grid.DisplayColumnNames.ToList();
        var aliases = grid.AliasEntries().ToList();
        var valueFilters = grid.SnapshotValueFilters();
        var conditions = grid.SnapshotColumnConditions();
        var filtersEnabled = grid.FiltersEnabled;

        await RerunAsync(_lastSql);

        grid.ReorderByNames(order);
        foreach (var (index, alias) in aliases)
        {
            grid.RenameColumn(index, alias);
        }

        foreach (var (index, allowed) in valueFilters)
        {
            grid.SetValueFilter(index, allowed);
        }

        foreach (var (index, condition) in conditions)
        {
            grid.SetColumnCondition(index, condition);
        }

        grid.FiltersEnabled = filtersEnabled;
        SetStatus("已重新执行结果查询，保留列顺序 / 别名 / 筛选");
    }

    /// <summary>弹输入框给当前列录本地包含条件；空串清除该列条件。</summary>
    private async Task PromptColumnConditionAsync(int index)
    {
        var grid = ActiveGrid;
        if (index < 0)
        {
            SetStatus("先选中一列", error: true);
            return;
        }

        var name = grid.ColumnNameAt(index);
        var current = grid.SnapshotColumnConditions().FirstOrDefault(pair => pair.Index == index).Condition;
        var text = await PromptWindow.ShowAsync(
            this,
            "按列条件筛选",
            "列 " + name + " 包含（忽略大小写）",
            current ?? string.Empty,
            "筛选",
            "留空则清除该列条件");
        grid.SetColumnCondition(index, text);
    }

    /// <summary>把当前单元格改成指定值后打开 DML 预览；不直接写库。</summary>
    private void PreviewSetCurrentCellAsync(object? value)
    {
        var grid = ActiveGrid;
        var row = grid.SelectedRowIndex;
        var column = grid.CurrentOutputColumn;
        if (row < 0 || row >= grid.LoadedRowCount || column < 0)
        {
            SetStatus("先选中一个单元格", error: true);
            return;
        }

        grid.SetCellValue(row, column, value);
        ShowEditDmlPreview();
    }

    /// <summary>先提交待保存的单元格修改，再在事务进行中时提交并结束事务态。</summary>
    private async Task SubmitAndCommitAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (_grid.HasEdits)
        {
            await CommitEditsAsync();
        }

        if (_session.InTransaction)
        {
            await RunTransactionAsync("已提交并结束事务", static (session, token) => session.CommitAsync(token));
            SetStatus("修改已提交，事务已结束");
        }
        else
        {
            SetStatus("没有进行中的事务，待保存的修改已提交");
        }
    }

    /// <summary>把结果集查询塞进编辑器并立即执行。</summary>
    private async Task OpenAndExecuteResultSetQueryAsync()
    {
        if (string.IsNullOrWhiteSpace(_lastSql))
        {
            SetStatus("当前没有结果查询", error: true);
            return;
        }

        SetSql(_lastSql);
        ShowQueryEditor();
        await ExecuteAsync();
    }

    /// <summary>在编辑器里定位并选中结果集对应的查询语句，滚动到可见位置。</summary>
    private void HighlightResultSetQuery()
    {
        if (string.IsNullOrWhiteSpace(_lastSql))
        {
            SetStatus("当前没有结果查询", error: true);
            return;
        }

        var text = _editor.Text ?? string.Empty;
        var target = _lastSql.Trim();
        var offset = text.IndexOf(target, StringComparison.OrdinalIgnoreCase);
        if (offset < 0)
        {
            SetStatus("编辑器里找不到对应的结果查询", error: true);
            return;
        }

        _editor.Select(offset, target.Length);
        _editor.TextArea.Caret.Offset = offset;
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();
        SetStatus("已高亮编辑器中的结果查询");
    }

    /// <summary>自检：重新执行结果查询。</summary>
    internal Task DebugReloadResultAsync() => ReloadCurrentResultAsync();

    /// <summary>自检：提交修改并结束事务。</summary>
    internal Task DebugSubmitAndCommitAsync() => SubmitAndCommitAsync();

    /// <summary>自检：在编辑器打开并执行结果查询。</summary>
    internal Task DebugOpenExecuteResultSetQueryAsync() => OpenAndExecuteResultSetQueryAsync();

    /// <summary>自检：高亮编辑器中的结果查询。</summary>
    internal void DebugHighlightResultSetQuery() => HighlightResultSetQuery();

    /// <summary>自检：取当前待提交改动的 DML 预览文本。</summary>
    internal string DebugBuildDmlPreview() => BuildEditDmlPreview().Text;

    internal string DebugDmlPreview(int row, int column, string value)
    {
        ActiveGrid.SetCellValue(row, column, value);
        var (count, text) = BuildEditDmlPreview();
        ActiveGrid.ClearEdits();
        var first = text.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
        return "COUNT=" + count + " HAS_SET=" + (first.Contains("SET", StringComparison.OrdinalIgnoreCase) ? "1" : "0") +
               " HAS_WHERE=" + (first.Contains("WHERE", StringComparison.OrdinalIgnoreCase) ? "1" : "0") +
               " LEN=" + text.Length;
    }

    private void GoToFirstDocument()
    {
        if (_docOrder.Count > 0)
        {
            ShowDocument(0);
        }
    }

    private void GoToLastDocument()
    {
        if (_docOrder.Count > 0)
        {
            ShowDocument(_docOrder.Count - 1);
        }
    }

    private void GoToDocumentNumber(int number)
    {
        if (number >= 1 && number <= _docOrder.Count)
        {
            ShowDocument(number - 1);
        }
    }

    private void CycleModifiedDocument(int delta)
    {
        if (_docOrder.Count < 2)
        {
            return;
        }

        var start = _docTabs.SelectedIndex;
        for (var step = 1; step <= _docOrder.Count; step++)
        {
            var index = (start + delta * step + _docOrder.Count * 2) % _docOrder.Count;
            if (IsDocumentModified(_docOrder[index]))
            {
                ShowDocument(index);
                return;
            }
        }

        SetStatus("没有其他修改过的页");
    }

    private void MoveCurrentDocument(int delta)
    {
        var from = _docTabs.SelectedIndex;
        var to = from + delta;
        if (from < 0 || to < 0 || to >= _docOrder.Count)
        {
            return;
        }

        var doc = _docOrder[from];
        _docOrder.RemoveAt(from);
        _docOrder.Insert(to, doc);
        _docTabs.Move(from, to);
        ShowDocument(to);
    }

    private async Task RenameCurrentDocumentAsync()
    {
        if (_activeQuery is not { } doc)
        {
            SetStatus("当前页签不能重命名", error: true);
            return;
        }

        var title = await PromptWindow.ShowAsync(this, "重命名页签", "页签标题", doc.Title, "重命名");
        if (string.IsNullOrWhiteSpace(title))
        {
            return;
        }

        doc.Title = title.Trim();
        RefreshQueryHeader(doc);
        SetStatus("页签已重命名");
    }

    private void MoveCurrentDocumentToEdge(bool last)
    {
        var from = _docTabs.SelectedIndex;
        if (from < 0 || _docOrder.Count == 0)
        {
            return;
        }

        MoveCurrentDocument(last ? _docOrder.Count - 1 - from : -from);
    }

    private void PinAllDocuments(bool pinned)
    {
        var count = 0;
        foreach (var doc in _docOrder.OfType<QueryDocument>())
        {
            if (doc.Pinned != pinned)
            {
                doc.Pinned = pinned;
                RefreshQueryHeader(doc);
                count++;
            }
        }

        SetStatus(count == 0 ? "没有需要变更的页签" : (pinned ? "已固定 " : "已取消固定 ") + count + " 个页签");
    }

    private void CloseDuplicateDocuments()
    {
        var firstIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < _docOrder.Count; index++)
        {
            var title = DocumentTitle(_docOrder[index]);
            if (title.Length > 0)
            {
                firstIndex.TryAdd(title, index);
            }
        }

        var active = _activeQuery;
        var closed = 0;
        for (var index = _docOrder.Count - 1; index >= 0; index--)
        {
            var doc = _docOrder[index];
            var title = DocumentTitle(doc);
            if (title.Length == 0
                || ReferenceEquals(doc, active)
                || doc is QueryDocument { Pinned: true }
                || IsDocumentModified(doc)
                || !firstIndex.TryGetValue(title, out var first)
                || first == index)
            {
                continue;
            }

            CloseDocument(index);
            closed++;
        }

        SetStatus(closed == 0 ? "没有可关闭的重复页" : "已关闭 " + closed + " 个重复页");
    }

    private static string DocumentTitle(object doc) => doc switch
    {
        QueryDocument query => query.Title,
        TableDocument table => table.Table,
        _ => string.Empty,
    };

    private void SortDocumentsByTitle()
    {
        if (_docOrder.Count < 2)
        {
            return;
        }

        var ordered = _docOrder
            .Select((doc, index) => (Doc: doc, Index: index, Title: DocumentTitle(doc)))
            .OrderBy(item => item.Title, StringComparer.OrdinalIgnoreCase)
            .Select(static item => item.Doc)
            .ToList();
        for (var target = 0; target < ordered.Count; target++)
        {
            var current = _docOrder.IndexOf(ordered[target]);
            if (current != target)
            {
                MoveDocument(current, target);
            }
        }

        var active = _activeQuery is not null ? _docOrder.IndexOf(_activeQuery) : 0;
        ShowDocument(Math.Clamp(active, 0, _docOrder.Count - 1));
        SetStatus("已按标题排序页签");
    }

    private void MoveDocument(int from, int to)
    {
        if (from < 0 || from >= _docOrder.Count || to < 0 || to >= _docOrder.Count || from == to)
        {
            return;
        }

        var doc = _docOrder[from];
        _docOrder.RemoveAt(from);
        _docOrder.Insert(to, doc);
        _docTabs.Move(from, to);
    }

    private void CloseDocumentsToRight()
    {
        var current = _docTabs.SelectedIndex;
        if (current < 0 || current >= _docOrder.Count - 1)
        {
            return;
        }

        for (var index = _docOrder.Count - 1; index > current; index--)
        {
            CloseDocument(index);
        }

        ShowDocument(current);
    }

    private void CloseDocumentsToLeft()
    {
        var current = _docTabs.SelectedIndex;
        if (current <= 0)
        {
            return;
        }

        for (var index = current - 1; index >= 0; index--)
        {
            if (_docOrder[index] is not QueryDocument { Pinned: true })
            {
                CloseDocument(index);
            }
        }

        var active = _activeQuery is not null ? _docOrder.IndexOf(_activeQuery) : _docTabs.SelectedIndex;
        ShowDocument(Math.Clamp(active, 0, _docOrder.Count - 1));
    }

    /// <summary>关闭除当前页外所有未修改的页，未命名空白页也算未修改。</summary>
    private void CloseUnmodifiedDocuments()
    {
        var keep = _activeQuery ?? (_docTabs.SelectedIndex >= 0 && _docTabs.SelectedIndex < _docOrder.Count
            ? _docOrder[_docTabs.SelectedIndex]
            : null);
        var closed = 0;
        for (var index = _docOrder.Count - 1; index >= 0; index--)
        {
            var doc = _docOrder[index];
            if (ReferenceEquals(doc, keep) || doc is QueryDocument { Pinned: true } || IsDocumentModified(doc))
            {
                continue;
            }

            CloseDocument(index);
            closed++;
        }

        SetStatus(closed == 0 ? "没有可关闭的未修改页" : "已关闭 " + closed + " 个未修改页");
    }

    private bool IsDocumentModified(object document)
    {
        if (document is not QueryDocument query)
        {
            return true;
        }

        if (ReferenceEquals(query, _activeQuery))
        {
            return HasUnsavedChanges;
        }

        return !string.Equals(query.Text, query.SavedText, StringComparison.Ordinal);
    }

    private void TogglePinnedDocument()
    {
        if (_activeQuery is not { } doc)
        {
            SetStatus("当前页签不可固定");
            return;
        }

        doc.Pinned = !doc.Pinned;
        RefreshQueryHeader(doc);
        SetStatus(doc.Pinned ? "已固定页签" : "已取消固定");
    }

    private async Task CopyTabTitleAsync()
    {
        var title = _activeQuery?.Title
                    ?? (_docTabs.SelectedIndex >= 0 && _docTabs.SelectedIndex < _docOrder.Count
                        ? _docOrder[_docTabs.SelectedIndex] switch
                        {
                            QueryDocument query => query.Title,
                            TableDocument table => table.Table,
                            _ => string.Empty,
                        }
                        : string.Empty);
        if (string.IsNullOrEmpty(title))
        {
            SetStatus("当前没有页签");
            return;
        }

        var copied = await ClipboardText.SetAsync(this, title);
        SetStatus(copied ? "已复制页签标题" : "复制失败：剪贴板不可用", error: !copied);
    }

    private void ZoomEditor(double delta)
    {
        _settings.EditorFontSize = Math.Clamp(_settings.EditorFontSize + delta, 9, 32);
        _editor.FontSize = _settings.EditorFontSize;
        _settings.Save();
        SetStatus("编辑器字号 " + _settings.EditorFontSize.ToString("0"));
    }

    private void ResetEditorZoom()
    {
        _settings.EditorFontSize = 13;
        _editor.FontSize = _settings.EditorFontSize;
        _settings.Save();
        SetStatus("编辑器字号已重置为 13");
    }

    private void ToggleLineNumbers()
    {
        _settings.ShowLineNumbers = !_settings.ShowLineNumbers;
        _editor.ShowLineNumbers = _settings.ShowLineNumbers;
        _settings.Save();
        SetStatus(_settings.ShowLineNumbers ? "已显示行号" : "已隐藏行号");
    }

    private void ToggleCurrentLineHighlight()
    {
        _editor.Options.HighlightCurrentLine = !_editor.Options.HighlightCurrentLine;
        _editor.TextArea.TextView.InvalidateVisual();
        SetStatus(_editor.Options.HighlightCurrentLine ? "已高亮当前行" : "已取消当前行高亮");
    }

    /// <summary>自检：固定页签、关闭未修改、关闭左侧与关闭全部。</summary>
    internal string DebugTabPolicies()
    {
        AddQueryTab();
        AddQueryTab();
        TogglePinnedDocument();
        var pinnedTitle = _activeQuery?.HeaderText?.Text ?? string.Empty;
        var before = _docOrder.Count;
        CloseUnmodifiedDocuments();
        var afterUnmodified = _docOrder.Count;
        CloseAllDocuments();
        var afterAll = _docOrder.Count;
        TogglePinnedDocument();
        CloseAllDocuments();
        var afterUnpin = _docOrder.Count;
        AddQueryTab();
        return "BEFORE=" + before + " PINNED=" + pinnedTitle + " UNMODIFIED=" + afterUnmodified +
               " ALL_KEEP_PIN=" + afterAll + " UNPIN_ALL=" + afterUnpin;
    }

    /// <summary>自检：导航历史、书签、语句/空行跳转、扩选与同词跳转。</summary>
    internal string DebugNavigation()
    {
        _editor.Text = "select alpha;\n\nselect beta;\nselect alpha;";
        _editor.TextArea.Caret.Offset = 0;
        _editor.TextArea.Caret.Line = 3;
        _editor.TextArea.Caret.Line = 4;
        NavigateBack();
        var back1 = _editor.TextArea.Caret.Line;
        NavigateBack();
        var back2 = _editor.TextArea.Caret.Line;
        NavigateForward();
        var forward = _editor.TextArea.Caret.Line;

        _editor.TextArea.Caret.Line = 2;
        _editor.TextArea.Caret.Column = 1;
        ToggleBookmark();
        var bookmarks = ActiveBookmarks().Count;
        GoToAdjacentBookmark(forward: true);
        var bookmarkLine = _editor.TextArea.Caret.Line;
        ClearBookmarks();
        var afterClear = ActiveBookmarks().Count;
        SetBookmarkSlot(1);
        var slotLine = ActiveSlots()[1];
        GoToBookmarkSlot(1);
        var slotJump = _editor.TextArea.Caret.Line;
        ClearBookmarkSlots();
        var slotAfter = ActiveSlots().Count;

        _editor.TextArea.Caret.Line = 1;
        _editor.TextArea.Caret.Column = 1;
        GoToAdjacentBlankLine(forward: true);
        var blank = _editor.TextArea.Caret.Line;
        _editor.TextArea.Caret.Offset = 0;
        GoToAdjacentStatement(forward: true);
        var statement = _editor.TextArea.Caret.Offset;

        _editor.TextArea.Caret.Offset = 7;
        SelectCurrentWord();
        var word = _editor.TextArea.Selection.GetText();
        _selectionPath.Clear();
        ExpandSelection();
        var expand1 = _editor.TextArea.Selection.SurroundingSegment.Length;
        ExpandSelection();
        var expand2 = _editor.TextArea.Selection.SurroundingSegment.Length;
        _editor.Select(0, 0);
        _editor.TextArea.Caret.Line = 3;
        _editor.TextArea.Caret.Column = 1;
        ToggleBookmark();
        _editor.Focus();
        return "BACK=" + back1 + "/" + back2 + " FWD=" + forward +
               " BOOK=" + bookmarks + "/" + bookmarkLine + "/" + afterClear +
               " SLOT=" + slotLine + "/" + slotJump + "/" + slotAfter +
               " BLANK=" + blank + " STMT=" + statement +
               " WORD=" + word + " EXPAND=" + expand1 + "<" + expand2;
    }

    /// <summary>自检：网格高级操作 40 项。</summary>
    internal async Task<string> DebugGridMoreAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            return "NO_DOC";
        }

        var grid = document.Grid;
        grid.SelectCell(0, 0);
        foreach (var width in new double[] { 60, 80, 100, 120, 150, 180, 220, 300 })
        {
            grid.SetColumnWidth(width);
        }

        foreach (var height in new double[] { 20, 22, 24, 26, 30, 34 })
        {
            grid.SetRowHeight(height);
        }

        var hidden = grid.HideEmptyColumns();
        grid.ShowAllColumns();
        grid.SetColumnVisible(grid.CurrentOutputColumn, false);
        grid.SetColumnVisible(grid.CurrentOutputColumn, true);
        grid.ClearLocalView();
        grid.ClearLocalSort();
        grid.RefreshAggregation();
        grid.Undo();
        grid.Redo();
        grid.SelectAllInColumn(grid.CurrentOutputColumn);
        if (grid.TryGetCurrentCell(out var column, out var value))
        {
            grid.FilterToValue(column, value);
        }

        for (var index = 0; index < 32; index++)
        {
            grid.SetValueFilter(index, null);
        }

        grid.ClearLocalView();
        grid.GoToFirstRow();
        var first = grid.CurrentCoordinateText();
        grid.GoToLastRow();
        grid.GoToPreviousRow();
        grid.GoToNextRow();
        grid.GoToFirstColumn();
        grid.GoToLastColumn();
        grid.GoToPreviousColumn();
        grid.GoToNextColumn();
        var cell = grid.CurrentCellText();
        var row = grid.CurrentRowText();
        var col = grid.CurrentColumnText();
        var names = grid.ColumnNamesText();
        var selected = grid.SelectedRowNumbersText();
        var coordinate = grid.CurrentCoordinateText();
        return "WIDTH=8 HEIGHT=6 HIDDEN=" + hidden +
               " NAV=" + first + "/" + coordinate +
               " COPY=" + cell.Length + "/" + row.Length + "/" + col.Length + "/" + names.Length + "/" + selected.Length;
    }

    /// <summary>自检：结果查找、记录视图取值、列名与类型复制。</summary>
    internal async Task<string> DebugReferencingAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            return "REFERENCING NO_DOC";
        }

        document.Grid.SelectCell(0, 0);
        return await document.DebugReferencingAsync();
    }

    internal async Task<string> DebugGridViewAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            return "NO_DOC";
        }

        var grid = document.Grid;
        grid.SelectCell(0, 0);
        var needle = grid.CurrentCellText();
        var found = grid.FindNext(needle, forward: true);
        var values = grid.CurrentRowValues();
        var typed = grid.ColumnNamesAndTypesText().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        var missing = grid.FindNext("__datasurf_no_such_value__", forward: true);
        grid.GoToPage(1);
        var page = grid.PageStatus();
        var pin = grid.PinCurrentColumn();
        grid.UnpinAllColumns();
        var cellText = grid.CurrentCellText();
        return "GRIDVIEW FIND=" + (found ? "1" : "0") +
               " ROW=" + values.Count + "/" + grid.ColumnCount +
               " TYPES=" + typed.Length +
               " HEAD=" + (values.Count > 0 ? values[0].Column : "-") +
               " MISS=" + (missing ? "1" : "0") +
               " PAGE=" + grid.CurrentPage + "/" + grid.PageCount +
               " PIN=" + (pin ? "1" : "0") +
               " CELL=" + cellText.Length +
               " STATUS=" + page;
    }

    /// <summary>自检：网格批量操作。</summary>
    internal async Task<string> DebugGridBulkAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            return "NO_DOC";
        }

        document.Grid.SelectCell(0, 0);
        return document.Grid.DebugBulkGrid();
    }

    /// <summary>自检：当前列值分布、转置与唯一值。</summary>
    internal async Task<string> DebugGridAnalyticsAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            return "NO_DOC";
        }

        var grid = document.Grid;
        grid.SelectCell(0, 0);
        var frequency = grid.CurrentColumnFrequency();
        var transpose = grid.TransposeText().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var unique = grid.UniqueValuesText().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return "FREQ=" + frequency.Count + " TOP=" + frequency[0].Value + ":" + frequency[0].Count +
               " TRANS=" + transpose.Length + " HEAD=" + transpose[0].Trim() +
               " UNIQUE=" + unique.Length;
    }

    /// <summary>自检：43 个 SQL 模板逐个插入，确认 $0 被移除且正文非空。</summary>
    internal string DebugKeywords()
    {
        var all = SqlKeywordCatalog.All;
        var duplicates = all.GroupBy(static keyword => keyword.Name).Count(group => group.Count() > 1);
        var categories = all.Select(static keyword => keyword.Category).Distinct().Count();
        var completion = new SqlCompletionProvider(_schema.Tables)
            .GetAsync(new CompletionRequest("select gr", 9, null, null), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var matched = completion.Count(item => item.Kind == "keyword");
        return "KEYWORDS=" + all.Count + " DUP=" + duplicates + " CATS=" + categories + " GR=" + matched;
    }

    /// <summary>自检：服务器目录四类条目数量与筛选结果。</summary>
    internal async Task<string> DebugCatalogAsync()
    {
        if (_session is null)
        {
            return "NO_SESSION";
        }

        var catalog = await DatabaseCatalog.LoadPostgresAsync(_session, CancellationToken.None);
        var st = DatabaseCatalog.Filter(catalog.Functions, "st_").Count;
        var timeout = DatabaseCatalog.Filter(catalog.Settings, "timeout").Count;
        var icu = DatabaseCatalog.Filter(catalog.Collations, "icu").Count;
        var enumTypes = DatabaseCatalog.Filter(catalog.Types, "enum").Count;
        return "FUNCS=" + catalog.Functions.Count +
               " SETTINGS=" + catalog.Settings.Count +
               " COLLATIONS=" + catalog.Collations.Count +
               " TYPES=" + catalog.Types.Count +
               " TOTAL=" + catalog.Total +
               " FILTER_ST=" + st +
               " FILTER_TIMEOUT=" + timeout +
               " FILTER_ICU=" + icu +
               " FILTER_ENUM=" + enumTypes;
    }

    internal string DebugFunctions()
    {
        var all = SqlFunctionCatalog.All.Concat(SqlFunctionCatalogMore.All).ToArray();
        var duplicates = all.GroupBy(static function => function.Name).Count(group => group.Count() > 1);
        var categories = all.Select(static function => function.Category).Distinct().Count();
        var postgis = all.Count(static function => function.Name.StartsWith("ST_", StringComparison.Ordinal));
        var completion = new SqlCompletionProvider(_schema.Tables)
            .GetAsync(new CompletionRequest("select st_", 10, null, null), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var matched = completion.Count(item => item.Kind == "function");
        return "FUNCS=" + all.Length + " NEW=" + SqlFunctionCatalogMore.All.Count + " DUP=" + duplicates +
               " CATS=" + categories + " ST=" + postgis + " MATCH=" + matched;
    }

    internal string DebugSqlTemplates()
    {
        var ok = 0;
        foreach (var template in SqlTemplates.All)
        {
            _editor.Text = string.Empty;
            InsertSqlTemplate(template);
            if (_editor.Text is { Length: > 0 } text && !text.Contains("$0", StringComparison.Ordinal))
            {
                ok++;
            }
        }

        _editor.Text = string.Empty;
        var duplicates = SqlTemplates.All.GroupBy(static template => template.Title).Count(group => group.Count() > 1);
        return "TEMPLATES=" + ok + "/" + SqlTemplates.All.Count + " DUP=" + duplicates;
    }

    /// <summary>自检：页签批量导航、移动、排序与字号。</summary>
    internal string DebugBulkTabs()
    {
        AddQueryTab();
        AddQueryTab();
        AddQueryTab();
        AddQueryTab();
        var total = _docOrder.Count;
        var numbers = 0;
        for (var number = 1; number <= 9; number++)
        {
            GoToDocumentNumber(number);
            if (number > total || _docTabs.SelectedIndex == number - 1)
            {
                numbers++;
            }
        }

        GoToFirstDocument();
        var first = _docTabs.SelectedIndex;
        GoToLastDocument();
        var last = _docTabs.SelectedIndex;
        GoToDocumentNumber(2);
        var second = _docTabs.SelectedIndex;
        MoveCurrentDocument(1);
        var moved = _docTabs.SelectedIndex;
        SortDocumentsByTitle();
        var sorted = string.Join("|", _docOrder.Select(DocumentTitle));
        CloseDuplicateDocuments();
        var deduped = _docOrder.Count;
        var beforeZoom = _settings.EditorFontSize;
        ZoomEditor(1);
        ZoomEditor(-1);
        ResetEditorZoom();
        return "NUMBERS=" + numbers + "/9 TOTAL=" + total + " FIRST=" + first + " LAST=" + last + " SECOND=" + second +
               " MOVED=" + moved + " SORTED=" + sorted + " DEDUP=" + deduped +
               " ZOOM=" + beforeZoom + "/" + _settings.EditorFontSize;
    }

    /// <summary>关页签：数据页连控件一起撤掉；最后一个也允许关，关完显示空态。</summary>
    private void CloseDocument(int index)
    {
        if (index < 0 || index >= _docOrder.Count)
        {
            return;
        }

        var doc = _docOrder[index];
        if (doc is QueryDocument query)
        {
            if (ReferenceEquals(query, _activeQuery))
            {
                StashActiveQuery();
                _activeQuery = null;
            }

            RememberClosedDocument(query);
            _queryDocs.Remove(query);
        }
        else if (doc is TableDocument table)
        {
            _tableDocs.Remove(table);
            _docHost.Children.Remove(table);
        }

        _docOrder.RemoveAt(index);
        _docTabs.Remove(index);

        if (_docOrder.Count == 0)
        {
            ShowEmptyState();
            return;
        }

        ShowDocument(Math.Clamp(index, 0, _docOrder.Count - 1));
    }

    /// <summary>关闭除当前页之外的所有页；当前页保持不动。</summary>
    private void CloseOtherDocuments()
    {
        var keepIndex = _activeQuery is not null ? _docOrder.IndexOf(_activeQuery) : _docTabs.SelectedIndex;
        if (keepIndex < 0 || keepIndex >= _docOrder.Count || _docOrder.Count <= 1)
        {
            return;
        }

        var keep = _docOrder[keepIndex];
        for (var index = _docOrder.Count - 1; index >= 0; index--)
        {
            if (!ReferenceEquals(_docOrder[index], keep) && _docOrder[index] is not QueryDocument { Pinned: true })
            {
                CloseDocument(index);
            }
        }

        var newIndex = _docOrder.IndexOf(keep);
        if (newIndex >= 0)
        {
            ShowDocument(newIndex);
        }
    }

    /// <summary>关闭全部文档，留下空态。</summary>
    private void CloseAllDocuments()
    {
        while (true)
        {
            var index = -1;
            for (var candidate = _docOrder.Count - 1; candidate >= 0; candidate--)
            {
                if (_docOrder[candidate] is not QueryDocument { Pinned: true })
                {
                    index = candidate;
                    break;
                }
            }

            if (index < 0)
            {
                break;
            }

            CloseDocument(index);
        }
    }

    /// <summary>自检：开三个查询页，关闭其他页后只留当前页，再全部关闭。</summary>
    internal string DebugCloseTabs()
    {
        AddQueryTab();
        AddQueryTab();
        var before = _docOrder.Count;
        CloseOtherDocuments();
        var afterOther = _docOrder.Count;
        CloseAllDocuments();
        var afterAll = _docOrder.Count;
        AddQueryTab();
        return "BEFORE=" + before + " OTHER=" + afterOther + " ALL=" + afterAll;
    }

    /// <summary>自检：页签循环、关闭右侧、关到空后恢复。</summary>
    internal string DebugTabNavigation()
    {
        AddQueryTab();
        AddQueryTab();
        var before = _docOrder.Count;
        ShowDocument(0);
        CycleDocument(1);
        var next = _docTabs.SelectedIndex;
        ShowDocument(0);
        CloseDocumentsToRight();
        var right = _docOrder.Count;
        CloseDocument(0);
        var all = _docOrder.Count;
        ReopenClosedDocument();
        var reopened = _docOrder.Count;
        return "BEFORE=" + before + " NEXT=" + next + " RIGHT=" + right + " ALL=" + all + " REOPEN=" + reopened;
    }

    /// <summary>一个页签都不剩时，把编辑器和结果区都收起来，只留空态提示。</summary>
    private void ShowEmptyState()
    {
        if (_queryDoc is not null)
        {
            _queryDoc.IsVisible = false;
        }

        foreach (var table in _tableDocs)
        {
            table.IsVisible = false;
        }

        if (_resultPanel is not null)
        {
            _resultPanel.IsVisible = false;
        }

        if (_resultSplitter is not null)
        {
            _resultSplitter.IsVisible = false;
        }

        if (_emptyDoc is not null)
        {
            _emptyDoc.IsVisible = true;
        }

        SetStatus("没有打开的查询");
    }

    /// <summary>切回当前查询页；一个页签都没有时开一个新的。</summary>
    private void ShowQueryEditor()
    {
        if (_docOrder.Count == 0)
        {
            AddQueryTab();
            return;
        }

        var index = _activeQuery is null ? 0 : _docOrder.IndexOf(_activeQuery);
        ShowDocument(index < 0 ? 0 : index);
    }

    /// <summary>当前页签对应的数据页，不是数据页则为空。</summary>
    private TableDocument? CurrentTableDoc
    {
        get
        {
            var index = _docTabs.SelectedIndex;
            return index >= 0 && index < _docOrder.Count ? _docOrder[index] as TableDocument : null;
        }
    }

    /// <summary>视图菜单里的“对象详情”开关：关掉只是隐藏，选中的对象还留着。</summary>
    /// <summary>历史面板开关；菜单勾选项是与面板同一条状态。</summary>
    /// <summary>比较基准：最近一次显式固定的结果，换结果不覆盖。</summary>
    private QueryResult? _baselineResult;
    private string _baselineLabel = string.Empty;

    /// <summary>把当前结果固定为比较基准。</summary>
    private void CaptureBaseline()
    {
        var result = _grid.Result;
        if (result is null || result.Columns.Count == 0)
        {
            SetStatus("当前没有可固定的结果", error: true);
            return;
        }

        _baselineResult = result;
        _baselineLabel = result.Rows.Count + " 行 · " + DateTime.Now.ToString("HH:mm:ss");
        SetStatus("已设为比较基准：" + _baselineLabel);
    }

    /// <summary>当前结果与基准比行级差异；只读窗口，没有执行入口。</summary>
    private void CompareWithBaseline()
    {
        var current = _grid.Result;
        if (_baselineResult is null)
        {
            SetStatus("先「设为比较基准」再比较", error: true);
            return;
        }

        if (current is null)
        {
            SetStatus("当前没有结果", error: true);
            return;
        }

        var keys = current.Columns.Where(static column => column.IsPrimaryKey).Select(static column => column.Name).ToArray();
        var diff = DataSurf.Core.Results.ResultSetDiff.Compare(_baselineResult, current, keys);
        new ResultCompareWindow(diff, _baselineLabel, current.Rows.Count + " 行 · 当前").Show(this);
        SetStatus("比较完成：" + diff.Rows.Count + " 处差异");
    }

    /// <summary>把审计导出成 CSV，写完在状态栏给出落点。</summary>
    private async Task ExportAuditAsync(string path)
    {
        try
        {
            var text = AuditStore.ToCsv(AuditStore.Default.Read("write", 100_000));
            await File.WriteAllTextAsync(path, text, new System.Text.UTF8Encoding(true));
            SetStatus("审计已导出：" + path);
        }
        catch (Exception ex)
        {
            SetStatus("导出失败：" + ex.Message);
        }
    }

    /// <summary>连接收尾时落一条会话摘要，记录这次会话跑了多少语句。</summary>
    private void WriteSessionSummary()
    {
        if (string.IsNullOrEmpty(_sessionId))
        {
            return;
        }

        try
        {
            AuditStore.Default.Append(new AuditEntry(
                Guid.NewGuid().ToString("N"),
                DateTimeOffset.Now,
                "session",
                _connectionName,
                Environment.UserName,
                _sessionId,
                "statements=" + (_pipeline?.StatementCount ?? 0),
                0,
                _pipeline?.StatementCount ?? 0,
                "ok",
                false,
                "started=" + _sessionStarted.ToString("O")));
        }
        catch (AuditUnavailableException)
        {
            // 会话摘要写不进去不影响已经完成的执行
        }
        finally
        {
            _sessionId = string.Empty;
        }
    }

    /// <summary>自检：非模态打开导入窗口，返回窗口方便截图。</summary>
    internal async Task<Window?> DebugShowImportAsync(string schema, string table, string path)
    {
        if (_session is null)
        {
            return null;
        }

        var columns = await _session.GetColumnsAsync(schema, table, CancellationToken.None);
        var window = new ImportWindow(_session, schema, table, columns, path);
        window.Show(this);
        return window;
    }

    /// <summary>自检：打开结构比较窗口。</summary>
    internal Window DebugShowSchemaCompare() =>
        new SchemaCompareWindow(_host, text =>
        {
            AddQueryTab();
            _editor.Document.Replace(0, _editor.Document.TextLength, text);
        });

    /// <summary>运行自定义动作：把 {schema}/{table} 换成本次上下文，再走同一条执行管道。</summary>
    private async Task RunActionAsync(DataSurf.Core.Actions.CustomAction action, ObjectRef? reference)
    {
        var sql = action.Sql;
        if (reference is not null)
        {
            sql = sql.Replace("{schema}", reference.Container, StringComparison.OrdinalIgnoreCase)
                .Replace("{table}", reference.Name, StringComparison.OrdinalIgnoreCase);
        }

        AddQueryTab();
        _editor.Document.Replace(0, _editor.Document.TextLength, sql);
        _editor.Focus();
        SetStatus("执行动作：" + action.Name);
        await ExecuteAsync();
    }

    /// <summary>自检：打开动作管理窗口。</summary>
    internal Window DebugShowActions() =>
        new ActionsWindow(DataSurf.Core.Actions.CustomActionStore.Default, action => RunActionAsync(action, null));

    /// <summary>右键“修改表结构”：结构编辑器，提交成功后刷新树与详情。</summary>
    private async Task ShowSchemaEditorAsync(ObjectRef reference)
    {
        if (_session is null || _session.ReadOnly)
        {
            SetStatus("连接为只读，不能改结构", error: true);
            return;
        }

        try
        {
            var changed = await TableEditorWindow.ShowModifyAsync(
                this,
                _session,
                reference.Container,
                reference.Name,
                OpenSqlInConsole);
            if (changed)
            {
                await ReloadTreeAsync();
                await ShowObjectDetailAsync(reference.Container, reference.Name);
                SetStatus("结构已更新：" + reference.Name);
            }
        }
        catch (ProviderException ex)
        {
            SetStatus("打开结构编辑器失败：" + ex.Message, error: true);
        }
    }

    /// <summary>自检：渲染结构编辑器。</summary>
    internal async Task<Window?> DebugShowSchemaEditorAsync(string schema, string table)
    {
        if (_session is null)
        {
            return null;
        }

        var window = await TableEditorWindow.CreateForDebugAsync(_session, false, schema, table);
        window.Show(this);
        return window;
    }

    /// <summary>自检：新建表对话框。</summary>
    internal async Task<Window?> DebugShowCreateTableAsync(string schema)
    {
        if (_session is null)
        {
            return null;
        }

        var window = await TableEditorWindow.CreateForDebugAsync(_session, true, schema, string.Empty);
        window.Show(this);
        return window;
    }

    /// <summary>自检：触发器对话框。</summary>
    internal async Task<Window?> DebugShowTriggerEditorAsync(bool create, string schema, string trigger)
    {
        if (_session is null)
        {
            return null;
        }

        var window = TriggerEditorWindow.CreateForDebug(_session, create, schema, trigger);
        await window.InitializeForDebugAsync();
        window.Show(this);
        return window;
    }

    /// <summary>自检：模式对话框。</summary>
    internal async Task<Window?> DebugShowSchemaDialogAsync(bool create, string schema)
    {
        if (_session is null)
        {
            return null;
        }

        var window = SchemaEditorWindow.CreateForDebug(_session, create, schema);
        await window.InitializeForDebugAsync();
        window.Show(this);
        return window;
    }

    /// <summary>自检：函数/过程对话框。</summary>
    internal async Task<Window?> DebugShowRoutineEditorAsync(bool create, bool procedure, string schema, string name)
    {
        if (_session is null)
        {
            return null;
        }

        var window = RoutineEditorWindow.CreateForDebug(_session, create, procedure, schema, name);
        await window.InitializeForDebugAsync();
        window.Show(this);
        return window;
    }

    /// <summary>自检：序列对话框。</summary>
    internal async Task<Window?> DebugShowSequenceEditorAsync(bool create, string schema, string sequence)
    {
        if (_session is null)
        {
            return null;
        }

        var window = SequenceEditorWindow.CreateForDebug(_session, create, schema, sequence);
        await window.InitializeForDebugAsync();
        window.Show(this);
        return window;
    }

    /// <summary>自检：切换对象详情页签。</summary>
    internal void ShowDetailTabForDebug(string tab) => _objectPanel.ShowDetailTabForDebug(tab);

    /// <summary>自检：类型/域对话框。</summary>
    internal async Task<Window?> DebugShowTypeEditorAsync(bool create, string schema, string name, string kind)
    {
        if (_session is null)
        {
            return null;
        }

        var window = TypeEditorWindow.CreateForDebug(_session, create, schema, create ? null : name, kind);
        await window.InitializeForDebugAsync();
        window.Show(this);
        return window;
    }

    /// <summary>自检：角色编辑器。</summary>
    internal async Task<Window?> DebugShowRoleEditorAsync(bool create, string role)
    {
        if (_session is null)
        {
            return null;
        }

        var window = RoleEditorWindow.CreateForDebug(_session, create, role);
        await window.InitializeForDebugAsync();
        window.Show(this);
        return window;
    }

    /// <summary>自检：角色管理窗口。</summary>
    internal async Task<Window?> DebugShowRoleManagerAsync()
    {
        if (_session is null)
        {
            return null;
        }

        var window = RoleManagerWindow.CreateForDebug(_session);
        await window.LoadForDebugAsync();
        window.Show(this);
        return window;
    }

    /// <summary>自检：折叠结果区。</summary>
    internal void DebugToggleResultCollapsed() => ToggleResultCollapsed();

    /// <summary>自检：打开聚合条并把当前单元格定到第一列。</summary>
    internal void DebugToggleAggregation()
    {
        if (!_aggregateEnabled)
        {
            ToggleAggregation();
        }

        _grid.SelectAllInColumn(0);
    }

    internal void DebugKeywordCase(bool upper) => ChangeKeywordCase(upper);

    internal Task DebugExplainAnalyzeAsync() => ExplainAnalyzeAsync();

    internal Task DebugCopyQualifiedNameAsync() => CopyQualifiedNameAtCaretAsync();

    /// <summary>自检：数据源属性对话框。</summary>
    internal async Task DebugEditConnectionAsync(string name)
    {
        var saved = SavedConnections()
            .FirstOrDefault(connection => connection.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (saved is null)
        {
            Console.WriteLine("CONN_EDIT=NOT_FOUND " + name);
            return;
        }

        await EditConnectionAsync(saved);
    }

    /// <summary>自检：数据库属性对话框。</summary>
    internal async Task<Window?> DebugShowDatabaseEditorAsync(bool create, string database)
    {
        if (_session is null)
        {
            return null;
        }

        var window = await DatabaseEditorWindow.CreateForDebugAsync(_session, create, database);
        window.Show(this);
        return window;
    }

    /// <summary>自检：视图编辑器。</summary>
    internal async Task<Window?> DebugShowViewEditorAsync(bool create, string schema, string view)
    {
        if (_session is null)
        {
            return null;
        }

        var window = await ViewEditorWindow.CreateForDebugAsync(_session, create, schema, view);
        window.Show(this);
        return window;
    }

    /// <summary>右键“导入数据”：先取目标列，再交给导入窗口。</summary>
    private async Task ShowImportAsync(ObjectRef reference)
    {
        if (_session is null)
        {
            SetStatus("尚未连接");
            return;
        }

        if (_session.ReadOnly)
        {
            SetStatus("连接为只读，不能导入数据", error: true);
            return;
        }

        try
        {
            var columns = await _session.GetColumnsAsync(reference.Container, reference.Name, CancellationToken.None);
            var window = new ImportWindow(_session, reference.Container, reference.Name, columns);
            await window.ShowDialog(this);
            await ReloadTreeAsync();
        }
        catch (ProviderException ex)
        {
            SetStatus("导入失败：" + ex.Message, error: true);
        }
    }

    /// <summary>把定义放进新查询页，不执行。</summary>
    private void OpenDdlInTab(string ddl)
    {
        AddQueryTab();
        _editor.Document.Replace(0, _editor.Document.TextLength, ddl);
        _editor.TextArea.Caret.Offset = _editor.Document.TextLength;
        _editor.Focus();
        SetStatus("定义已放入新标签页");
    }

    /// <summary>打开大对象查看器；不是大字段就提示，不硬撑。</summary>
    internal void ShowLargeObject(string column, object? value)
    {
        byte[]? bytes = value switch
        {
            byte[] raw => raw,
            string text when text.Length > 64 * 1024 => System.Text.Encoding.UTF8.GetBytes(text),
            _ => null,
        };

        if (bytes is null)
        {
            SetStatus("这个单元格不是大字段（超过 64 KB 或二进制才有查看器）", error: true);
            return;
        }

        var window = new LargeObjectWindow(column, bytes, value is string);
        _largeObjectWindow = window;
        window.Show(this);
    }

    private Window? _largeObjectWindow;

    /// <summary>自检：造一段大文本打开查看器。</summary>
    internal void ShowLargeObjectForTest()
    {
        var text = new string('a', 200) + "\n" + new string('b', 100);
        ShowLargeObject("note", System.Text.Encoding.UTF8.GetBytes(text));
    }

    internal Window? LargeObjectWindowForTest() => _largeObjectWindow;

    /// <summary>自检：造两份计划打开对比窗口。</summary>
    internal void ShowPlanCompareForTest()
    {
        _previousPlan = ("select * from users where status='active'",
            "Seq Scan on users  (cost=0.00..1.10 rows=10 width=40)\n  Filter: (status = 'active'::text)\n  Buffers: shared hit=1");
        _lastPlan = ("select * from users where id=1",
            "Index Scan using users_pkey on users  (cost=0.00..8.30 rows=1 width=40)\n  Index Cond: (id = 1)\n  Buffers: shared hit=3");
        ComparePlans();
    }

    internal string PlanCompareSummaryForTest()
    {
        if (_previousPlan is not { } left || _lastPlan is not { } right)
        {
            return "none";
        }

        var lines = PlanCompareWindow.Build(left.Text, right.Text);
        return "both=" + lines.Count(line => line.Side == PlanSide.Both)
               + " left=" + lines.Count(line => line.Side == PlanSide.Left)
               + " right=" + lines.Count(line => line.Side == PlanSide.Right);
    }

    internal Window? PlanCompareWindowForTest() => _planCompareWindow;

    /// <summary>自检：造两个结果集比较，验证差异分类与只读窗口。</summary>
    internal Task RunCompareForTestAsync()
    {
        ColumnInfo[] columns =
        [
            new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true),
            new ColumnInfo("name", "text", true, 1),
        ];
        var left = new QueryResult(
            columns,
            new List<object?[]>
            {
                new object?[] { 1L, "alice" },
                new object?[] { 2L, "bob" },
                new object?[] { 3L, "carol" },
            },
            3,
            TimeSpan.Zero,
            null);
        var right = new QueryResult(
            columns,
            new List<object?[]>
            {
                new object?[] { 1L, "alice2" },
                new object?[] { 3L, "carol" },
                new object?[] { 4L, "dave" },
            },
            3,
            TimeSpan.Zero,
            null);

        _lastCompare = DataSurf.Core.Results.ResultSetDiff.Compare(left, right, new[] { "id" });
        _compareWindow = new ResultCompareWindow(_lastCompare, "基准 3 行", "当前 3 行");
        _compareWindow.Show(this);
        return Task.CompletedTask;
    }

    /// <summary>自检：比较窗口本身，供渲染截图。</summary>
    internal Window? CompareWindowForTest() => _compareWindow;

    private Window? _compareWindow;

    internal string CompareSummaryForTest()
    {
        if (_lastCompare is null)
        {
            return "none";
        }

        var counts = Enum.GetValues<DataSurf.Core.Results.DiffKind>()
            .Select(kind => kind + "=" + _lastCompare.Rows.Count(row => row.Kind == kind));
        return _lastCompare.Strategy + " rows=" + _lastCompare.Rows.Count + " " + string.Join(",", counts);
    }

    private DataSurf.Core.Results.DiffResult? _lastCompare;

    /// <summary>自检：打开审计侧栏。</summary>
    internal void ShowAuditForTest()
    {
        _showAudit.IsChecked = true;
        _auditPanel.ShowPanel();
    }

    /// <summary>自检：审计侧栏当前条数。</summary>
    internal int AuditRowCountForTest() => _auditPanel.RowCount;

    private void ToggleHistoryPanel()
    {
        if (_showHistory.IsChecked == true)
        {
            _historyPanel.ShowPanel();
        }
        else
        {
            _historyPanel.HidePanel();
        }
    }

    /// <summary>双击历史条目：语句回编辑器，光标落在末尾，不执行。</summary>
    private void OpenHistoryEntry(HistoryEntry entry)
    {
        ShowQueryEditor();
        SetSql(entry.Sql);
        _editor.TextArea.Caret.Offset = _editor.Text?.Length ?? 0;
        _editor.Focus();
        SetStatus("已从历史放回：" + Preview(entry.Sql));
    }

    /// <summary>自检用：展开第一个表节点的右键菜单，可顺带触发"生成 SELECT"。</summary>
    internal async Task OpenTreeMenuForTestAsync()
    {
        if (_tree.FindFirstObjectNode() is null)
        {
            _tree.SetExpanded(true);
            await Task.Delay(1200);
        }

        var node = _tree.FindFirstObjectNode();
        if (node?.ContextMenu is not { } menu)
        {
            Console.WriteLine("TREE_MENU node=none");
            return;
        }

        var headers = string.Join("|", menu.Items.OfType<MenuItem>().Select(item => item.Header));
        Console.WriteLine($"TREE_MENU items={menu.Items.Count} headers={headers}");

        if (Environment.GetEnvironmentVariable("DS_UI_TREE_SELECT") == "1")
        {
            if (node.Tag is ObjectRef reference)
            {
                GenerateSelect(reference);
            }

            return;
        }

        menu.Open(node);
    }

    /// <summary>自检用：打开历史面板。</summary>
    internal void ShowHistoryForTest()
    {
        _showHistory.IsChecked = true;
        ToggleHistoryPanel();
        Console.WriteLine("HISTORY count=" + _history.Count);
    }

    /// <summary>执行成功后记一条历史；写入失败只提示一次，不影响执行。</summary>
    private void RecordHistory(string sql, TimeSpan elapsed, int rows)
    {
        _history.Add(HistoryEntry.Success(ConnectionName, ProviderId, sql, elapsed, rows));
        AfterHistoryWrite();
    }

    /// <summary>执行失败后记一条带错误的记录。</summary>
    private void RecordHistoryFailure(string sql, string error)
    {
        _history.Add(HistoryEntry.Failure(ConnectionName, ProviderId, sql, TimeSpan.Zero, error));
        AfterHistoryWrite();
    }

    private void AfterHistoryWrite()
    {
        if (_historyPanel.IsOpen)
        {
            _historyPanel.Refresh();
        }

        if (_history.LastWriteError is { Length: > 0 } error)
        {
            SetStatus("历史写入失败：" + error, error: true);
        }
    }

    private string ConnectionName => _session?.Descriptor.DisplayName ?? "未连接";

    private string ProviderId => _session?.Descriptor.Id ?? string.Empty;

    /// <summary>结果的行数：有结果集取行数，否则取影响行数。</summary>
    private static int ResultRowCount(QueryResult result) =>
        result.Rows.Count > 0 ? result.Rows.Count : result.AffectedRows;

    /// <summary>当前要执行的语句：有选区取选区，否则取光标所在的一条。</summary>
    private string CurrentStatement()
    {
        var selection = _editor.TextArea.Selection;
        if (!selection.IsEmpty)
        {
            return selection.GetText();
        }

        return StatementAtCaret(_editor.Text ?? string.Empty, _editor.TextArea.Caret.Offset);
    }

    private void ToggleObjectPanel()
    {
        var show = _showObjectDetail.IsChecked == true;
        _objectPanel.IsVisible = show;
        if (show)
        {
            OnTreeSelectionChanged();
        }
    }

    private async void OnTreeSelectionChanged()
    {
        var selected = _tree.View.SelectedItem as TreeViewItem;
        if (selected?.Tag is SchemaRef schema)
        {
            await SwitchSchemaAsync(schema.Name);
            return;
        }

        var session = _session;
        if (_showObjectDetail.IsChecked != true || session is null)
        {
            return;
        }

        if (_tree.View.SelectedItem is not TreeViewItem node || node.Tag is not ObjectRef reference)
        {
            return;
        }

        try
        {
            await _objectPanel.ShowAsync(session, reference.Container, reference.Name, reference.Kind);
        }
        catch (Exception ex)
        {
            SetStatus("读取对象详情失败：" + ex.Message, error: true);
        }
    }

    private void UpdateEditBar()
    {
        var count = _grid.EditCount;
        _editSummary.Text = count == 0 ? string.Empty : count + " 项待提交";
        _editSummary.IsVisible = count > 0;
        _commitEditsButton.IsVisible = count > 0;
        _revertEditsButton.IsVisible = count > 0;
    }

    /// <summary>
    /// 提交所有改动。每一行一条参数化 UPDATE，值不拼进 SQL；
    /// 主键从表结构里取，没有主键的表压根不会进入可编辑状态。
    /// </summary>
    private async Task CommitEditsAsync()
    {
        if (_session is null || !_grid.HasEdits)
        {
            return;
        }

        if (_tableColumns.Count == 0)
        {
            SetStatus("没有读到目标表结构，无法生成 UPDATE", error: true);
            return;
        }

        var result = _grid.Result;
        if (result is null)
        {
            return;
        }

        var names = result.Columns.Select(static column => column.Name).ToArray();
        var affected = 0;
        try
        {
            var sqlite = _session.Descriptor.Id.Equals("sqlite", StringComparison.OrdinalIgnoreCase);
            // 提交前先预检：SQLite 不支持 UPDATE ... SET col = DEFAULT。先扫一遍全部待提交改动，
            // 只要含默认列就直接拒绝，保证一条 UPDATE 都不发，避免前面行已落库的半提交。
            if (sqlite)
            {
                foreach (var (_, cells) in _grid.PendingEdits())
                {
                    if (cells.Any(static pair => pair.Value is DefaultCellValue))
                    {
                        throw new ProviderException(
                            ProviderErrorKind.Unknown,
                            "SQLite 不支持把列置为 DEFAULT，已保留待提交改动");
                    }
                }
            }

            foreach (var (row, cells) in _grid.PendingEdits())
            {
                var normalChanges = new List<CellChange>();
                var defaultColumns = new List<string>();
                foreach (var (column, value) in cells)
                {
                    if (column < 0 || column >= names.Length)
                    {
                        continue;
                    }

                    if (value is DefaultCellValue)
                    {
                        defaultColumns.Add(names[column]);
                    }
                    else
                    {
                        normalChanges.Add(new CellChange(names[column], value));
                    }
                }

                if (normalChanges.Count == 0 && defaultColumns.Count == 0)
                {
                    continue;
                }

                var originals = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < names.Length && i < row.Length; i++)
                {
                    originals[names[i]] = row[i];
                }

                string sql;
                IReadOnlyList<object?> parameters;
                if (normalChanges.Count > 0)
                {
                    var plan = UpdatePlanner.PlanWithDefaults(_targetSchema, _targetTable, _tableColumns, originals, normalChanges, defaultColumns);
                    sql = plan.Sql;
                    parameters = plan.Parameters;
                }
                else
                {
                    var defaultPlan = BuildDefaultUpdateSql(_targetSchema, _targetTable, _tableColumns, originals, defaultColumns);
                    sql = defaultPlan.Sql;
                    parameters = defaultPlan.Parameters;
                }

                var outcome = await _session.ExecuteWithParametersAsync(
                    sql,
                    parameters,
                    DataSurf.Abstractions.SqlParameterStyle.Named,
                    CancellationToken.None);
                affected += Math.Max(0, outcome.AffectedRows);
                AppendOutput("UPDATE：" + Preview(sql));
            }

            _grid.ClearEdits();
            UpdateEditBar();
            SetStatus("已提交 " + affected + " 行修改");

            if (!string.IsNullOrWhiteSpace(_lastSql))
            {
                await RerunAsync(_lastSql);
            }
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("提交失败：" + ex.Message);
        }
    }

    /// <summary>提交之后按原语句重跑一遍，界面上的值就是库里的值。</summary>
    private async Task RerunAsync(string sql)
    {
        if (_session is null)
        {
            return;
        }

        try
        {
            var outcome = await _pipeline.RunAsync(_session, sql, CancellationToken.None);
            ApplyResult(outcome.Result);
        }
        catch (ProviderException ex)
        {
            SetStatus("重新查询失败：" + ex.Message, error: true);
        }
    }

    /// <summary>
    /// 结果是不是某张表、这张表有没有主键：两个条件都满足才允许就地改。
    /// 目标表从刚执行的 from 子句里取，取不到就用左树双击进来的那张。
    /// </summary>
    private async Task RefreshEditabilityAsync(string sql)
    {
        _grid.Editable = false;
        _tableColumns = Array.Empty<ColumnInfo>();

        var session = _session;
        if (session is null)
        {
            return;
        }

        var (schema, table) = ResolveTargetTable(sql);
        if (table.Length == 0)
        {
            return;
        }

        try
        {
            var columns = await session.GetColumnsAsync(schema, table, CancellationToken.None);
            var keys = columns.Where(static column => column.IsPrimaryKey).ToArray();
            var result = _grid.Result;
            if (keys.Length == 0 || result is null)
            {
                return;
            }

            var visible = result.Columns.Select(static column => column.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (keys.Any(key => !visible.Contains(key.Name)))
            {
                // 结果里没有主键列，就没法定位行；这种查询保持只读
                return;
            }

            _tableColumns = columns;
            _targetSchema = schema;
            _targetTable = table;
            _grid.Editable = !session.ReadOnly;
        }
        catch (ProviderException)
        {
            // 结构读不到就是不可编辑，不是错误路径
        }
    }

    /// <summary>从 from 子句取第一张表；没有 from 就退回左树里最后打开的那张。</summary>
    private (string Schema, string Table) ResolveTargetTable(string sql)
    {
        var match = System.Text.RegularExpressions.Regex.Match(
            sql,
            @"\bfrom\s+(""?[\w$]+""?(?:\s*\.\s*""?[\w$]+""?)?)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        if (match.Success)
        {
            var parts = match.Groups[1].Value.Replace("\"", string.Empty)
                .Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return parts.Length == 2 ? (parts[0], parts[1]) : (GuessSchema(), parts[0]);
        }

        return (_targetSchema.Length > 0 ? _targetSchema : GuessSchema(), _targetTable);
    }

    internal void SetSql(string sql)
    {
        _suppressAutoComplete = true;
        _editor.Text = sql;
        _editor.TextArea.Caret.Offset = sql.Length;
        _suppressAutoComplete = false;
    }

    internal void CheckVisible() => RunDiagnostics(silent: false);

    /// <summary>自检：直接打开某个表的对象详情，验证右侧面板的取数与排版。</summary>
    internal async Task ShowObjectDetailAsync(string schema, string table)
    {
        if (_session is null)
        {
            return;
        }

        _showObjectDetail.IsChecked = true;
        _objectPanel.IsVisible = true;
        var kind = _tree.LoadedObjects()
            .FirstOrDefault(o => o.Name == table && o.Container == schema)?.Kind ?? "table";
        await _objectPanel.ShowAsync(_session, schema, table, kind);
    }

    /// <summary>自检：直接切到 DDL 页，验证重建标注与动作按钮。</summary>
    internal Task DebugShowDdlAsync() => _objectPanel.ShowDdlAsync();

    /// <summary>表数据页的 DDL 按钮：打开右侧对象详情并直接切到 DDL。</summary>
    private async Task ShowTableDdlAsync(string schema, string table)
    {
        if (_session is null)
        {
            return;
        }

        _showObjectDetail.IsChecked = true;
        _objectPanel.IsVisible = true;
        await _objectPanel.ShowAsync(_session, schema, table, "table");
        await _objectPanel.ShowDdlAsync();
    }

    /// <summary>自检：假装改了一格，检查绿色角标与待提交条。</summary>
    internal void DebugEditCell(int row, int column, string value)
    {
        _grid.SetCellValue(row, column, value);
        UpdateEditBar();
    }

    /// <summary>自检：把待提交的改动真的写回库，验证 UpdatePlanner 这条路能跑通。</summary>
    internal async Task<bool> DebugCommitAsync()
    {
        if (!_grid.HasEdits)
        {
            return false;
        }

        await CommitEditsAsync();
        return !_grid.HasEdits;
    }

    /// <summary>自检用：弹出第一条诊断的就地提示。</summary>
    internal void ShowDiagnosticTip() => _overlay.ShowFirst();

    /// <summary>自检用：把第一条带建议的诊断就地改掉，返回改完的 SQL。</summary>
    internal string ApplyFirstSuggestionForTest()
    {
        var text = _editor.Text ?? string.Empty;
        var first = SqlDiagnostics.Run(text, _schema.Tables)
            .FirstOrDefault(static diagnostic => diagnostic.Suggestion is not null);
        if (first is null)
        {
            return text;
        }

        _editor.CaretOffset = first.Start + 1;
        ApplySuggestionAtCaret();
        return _editor.Text ?? string.Empty;
    }

    /// <summary>自检用：关掉第一条提示，返回还剩几条。</summary>
    internal string DismissFirstHintForTest()
    {
        var first = SqlDiagnostics.Run(_editor.Text ?? string.Empty, _schema.Tables)
            .FirstOrDefault(diagnostic => !IsDismissed(diagnostic));
        if (first is null)
        {
            return "none";
        }

        _editor.CaretOffset = first.Start + 1;
        DismissHintAtCaret();
        return SqlDiagnostics.Run(_editor.Text ?? string.Empty, _schema.Tables)
            .Count(diagnostic => !IsDismissed(diagnostic))
            .ToString();
    }

    /// <summary>自检用：整棵树展开，等下层的异步加载完成再截图。</summary>
    internal void ExpandTreeForTest() => _tree.SetExpanded(true);

    /// <summary>自检用：把隐藏模式补进搜索并查一个词。</summary>
    internal async Task SearchHiddenForTestAsync(string query)
    {
        await LoadHiddenSchemasIntoSearchAsync();
        var count = _search.SetQueryForTest(query ?? string.Empty);
        Console.WriteLine("SEARCH_ALL extra=" + _extraSearchEntries.Count + " count=" + count);
    }

    /// <summary>自检用：隐藏一个模式并回写设置。</summary>
    internal Task HideSchemaForTestAsync(string schema) =>
        ApplyHiddenSchemasAsync(_hiddenSchemas.Append(schema).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());

    internal Task ShowAllSchemasForTestAsync() => ApplyHiddenSchemasAsync(Array.Empty<string>());

    internal string HiddenSchemasForTest() => string.Join(",", _hiddenSchemas);

    /// <summary>自检用：关掉全部页签，验证空态。</summary>
    internal void CloseAllDocumentsForTest()
    {
        while (_docOrder.Count > 0)
        {
            CloseDocument(_docOrder.Count - 1);
        }

        Console.WriteLine("DOCS=0 EMPTY=" + (_emptyDoc?.IsVisible == true));
    }

    /// <summary>自检用：已保存连接的名字，确认换连接后旧的还在。</summary>
    internal string SavedConnectionNamesForTest() =>
        string.Join("|", SavedConnections().Select(static c => c.Name + ":" + c.ProviderId));

    internal async Task ConnectSavedForTestAsync(string name)
    {
        var saved = SavedConnections().FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (saved is not null)
        {
            await ConnectSavedAsync(saved, _tree.SavedNodeForTest(saved.Name));
        }
    }

    internal async Task<string> BeginTransactionForTestAsync()
    {
        if (_session is null)
        {
            return "NO_SESSION";
        }

        try
        {
            await _session.BeginAsync(CancellationToken.None);
            UpdateTransactionBar();
            return "OK";
        }
        catch (Exception ex)
        {
            return "ERR " + ex.Message;
        }
    }

    internal async Task RollbackForTestAsync()
    {
        if (_session is null)
        {
            return;
        }

        try
        {
            await _session.RollbackAsync(CancellationToken.None);
        }
        finally
        {
            UpdateTransactionBar();
        }
    }

    internal Task ReconnectForTestAsync() => ReconnectTunnelAsync();

    internal string StatusForTest => _status.Text ?? string.Empty;

    internal bool ReconnectVisibleForTest => _reconnect.IsVisible;

    internal async Task<string> RunSqlForTestAsync(string sql)
    {
        if (_session is null)
        {
            return "NO_SESSION";
        }

        try
        {
            var result = await _session.ExecuteAsync(sql, CancellationToken.None);
            return "OK rows=" + result.Rows.Count;
        }
        catch (Exception ex)
        {
            return "ERR " + ex.Message;
        }
    }

    /// <summary>自检用：单独渲染设置窗。</summary>
    internal Window CreateSettingsForTest() => new SettingsWindow(_settings, ApplySettings);

    /// <summary>给无人值守自检用：数一下当前光标处能补出多少候选。</summary>
    internal async Task<int> CountCompletionsAsync()
    {
        var text = _editor.Text ?? string.Empty;
        var items = await new SqlCompletionProvider(_schema.Tables)
            .GetAsync(new CompletionRequest(text, _editor.TextArea.Caret.Offset, null, null), CancellationToken.None);
        return items.Count;
    }

    /// <summary>自检：隐藏全空列。</summary>
    internal int DebugHideEmptyColumns() => _grid.HideEmptyColumns();

    internal bool DebugGoToRow(int number) => _grid.GoToRow(number);

    internal Task RunVisibleAsync() => ExecuteAsync();

    /// <summary>自检：执行整段脚本，检查多结果集切换。</summary>
    internal Task DebugExecuteScriptAsync() => ExecuteScriptAsync();

    /// <summary>自检：在查询结果上方输入本页过滤词并回读命中数。</summary>
    internal void DebugFilterResult(string text)
    {
        _grid.SetFilter(text);
        UpdateResultSummary();
        Console.WriteLine("RFILTER=" + _grid.VisibleRowCount + "/" + _grid.TotalRowCount + " SUMMARY=" + _resultSummary.Text);
    }

    /// <summary>自检：点结果列头做本页排序。</summary>
    internal void DebugSortResult(int index)
    {
        _querySortIndex = index;
        _querySortDesc = false;
        _grid.SortLocal(index, false);
        UpdateResultSummary();
        Console.WriteLine("RSORT=" + _resultSummary.Text);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        // 设置窗沿用各平台的“首选项”习惯键位
        if (ctrl && e.Key == Key.OemComma)
        {
            e.Handled = true;
            ShowSettings();
            return;
        }

        if (EditorHasFocus && ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Alt) && e.Key == Key.Enter)
        {
            e.Handled = true;
            InsertLineAbove();
            return;
        }

        if (EditorHasFocus && e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.Shift)
        {
            e.Handled = true;
            InsertLineBelow();
            return;
        }

        if (EditorHasFocus && ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.Delete)
        {
            e.Handled = true;
            DeleteToLineEnd();
            return;
        }

        if (e.Key == Key.Enter && e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            e.Handled = true;
            ApplySuggestionAtCaret();
            return;
        }

        if (ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Alt) && e.Key == Key.H)
        {
            e.Handled = true;
            DismissHintAtCaret();
            return;
        }

        if (ctrl && e.Key == Key.OemPlus)
        {
            e.Handled = true;
            ZoomEditor(1);
            return;
        }

        if (ctrl && e.Key == Key.OemMinus)
        {
            e.Handled = true;
            ZoomEditor(-1);
            return;
        }

        if (ctrl && e.Key == Key.D0)
        {
            e.Handled = true;
            ResetEditorZoom();
            return;
        }

        if (EditorHasFocus && ctrl && DigitSlot(e.Key) is { } slot)
        {
            e.Handled = true;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                SetBookmarkSlot(slot);
            }
            else
            {
                GoToBookmarkSlot(slot);
            }

            return;
        }

        if (EditorHasFocus && !ctrl && e.KeyModifiers == KeyModifiers.Alt && e.Key == Key.Left)
        {
            e.Handled = true;
            NavigateBack();
            return;
        }

        if (EditorHasFocus && !ctrl && e.KeyModifiers == KeyModifiers.Alt && e.Key == Key.Right)
        {
            e.Handled = true;
            NavigateForward();
            return;
        }

        if (EditorHasFocus && e.Key == Key.F11)
        {
            e.Handled = true;
            if (ctrl)
            {
                GoToAdjacentBookmark(forward: !e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            }
            else
            {
                ToggleBookmark();
            }

            return;
        }

        if (ctrl && e.Key == Key.F && !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            e.Handled = true;
            ShowFind(replace: false);
            return;
        }

        if (ctrl && e.Key == Key.H)
        {
            e.Handled = true;
            ShowFind(replace: true);
            return;
        }

        if (e.Key == Key.F3)
        {
            e.Handled = true;
            FindNext(forward: !e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            return;
        }

        if (e.Key == Key.Escape && _findBar?.IsVisible == true)
        {
            e.Handled = true;
            CloseFindBar();
            return;
        }

        if (e.Key == Key.Escape && _quickDoc.IsVisible)
        {
            e.Handled = true;
            _quickDoc.Hide();
            return;
        }

        if (ctrl && ((e.Key == Key.K && !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            || (e.Key == Key.F && e.KeyModifiers.HasFlag(KeyModifiers.Shift))))
        {
            e.Handled = true;
            OpenSearch();
            return;
        }

        if (ctrl && e.Key == Key.Tab)
        {
            e.Handled = true;
            CycleDocument(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1);
            return;
        }

        if (ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.T)
        {
            e.Handled = true;
            ReopenClosedDocument();
            return;
        }

        if (ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.H)
        {
            e.Handled = true;
            _ = ShowFileHistoryAsync();
            return;
        }

        if (ctrl && e.Key == Key.Q)
        {
            e.Handled = true;
            _ = ShowQuickDocAsync();
            return;
        }

        if (ctrl && e.Key == Key.O)
        {
            e.Handled = true;
            _ = OpenFileAsync();
            return;
        }

        if (ctrl && e.Key == Key.S)
        {
            e.Handled = true;
            _ = SaveFileAsync(saveAs: e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            return;
        }

        if (EditorHasFocus && ctrl && !e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.D)
        {
            e.Handled = true;
            DuplicateSelectionOrLine();
            return;
        }

        if (EditorHasFocus && ctrl && e.Key == Key.C && _editor.SelectionLength == 0)
        {
            e.Handled = true;
            _ = CopyCurrentLineAsync();
            return;
        }

        if (EditorHasFocus && ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.U)
        {
            e.Handled = true;
            ToggleCase();
            return;
        }

        if (EditorHasFocus && ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.J)
        {
            e.Handled = true;
            JoinLines();
            return;
        }

        if (EditorHasFocus && ctrl && e.Key == Key.OemCloseBrackets)
        {
            e.Handled = true;
            IndentSelection(outdent: false);
            return;
        }

        if (EditorHasFocus && ctrl && e.Key == Key.OemOpenBrackets)
        {
            e.Handled = true;
            IndentSelection(outdent: true);
            return;
        }

        if (EditorHasFocus && e.KeyModifiers == KeyModifiers.Alt && e.Key == Key.L)
        {
            e.Handled = true;
            SelectCurrentLine();
            return;
        }

        if (EditorHasFocus && ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.M)
        {
            e.Handled = true;
            GoToMatchingBracket();
            return;
        }

        if (EditorHasFocus && ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Shift) && e.Key == Key.K)
        {
            e.Handled = true;
            DeleteCurrentLine();
            return;
        }

        if (EditorHasFocus && e.KeyModifiers.HasFlag(KeyModifiers.Alt) && e.Key == Key.Up)
        {
            e.Handled = true;
            MoveCurrentLine(up: true);
            return;
        }

        if (EditorHasFocus && e.KeyModifiers.HasFlag(KeyModifiers.Alt) && e.Key == Key.Down)
        {
            e.Handled = true;
            MoveCurrentLine(up: false);
            return;
        }

        if (EditorHasFocus && ctrl && (e.Key == Key.OemQuestion || e.Key == Key.Oem2))
        {
            e.Handled = true;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                ToggleBlockComment();
            }
            else
            {
                ToggleLineComment();
            }

            return;
        }

        if (EditorHasFocus && ctrl && !e.KeyModifiers.HasFlag(KeyModifiers.Alt) && e.Key == Key.L)
        {
            e.Handled = true;
            _ = GoToEditorLineAsync();
            return;
        }

        if (e.Key == Key.F5)
        {
            e.Handled = true;
            _ = ExecuteAsync();
            return;
        }

        // VS Code 风格：Ctrl+Shift+Enter 执行；其余风格仍用 F5 / Ctrl+Enter
        if (_settings.Keymap == "vscode"
            && e.Key == Key.Enter
            && e.KeyModifiers.HasFlag(KeyModifiers.Control)
            && e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            e.Handled = true;
            _ = ExecuteAsync();
            return;
        }

        if (e.Key == Key.Enter && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            _ = ExecuteAsync();
            return;
        }

        if (e.Key == Key.Space && e.KeyModifiers == KeyModifiers.Control)
        {
            e.Handled = true;
            _ = CompleteAsync();
            return;
        }

        if (e.Key == Key.L && e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            e.Handled = true;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                FormatSelectionOrStatement();
            }
            else
            {
                FormatSql();
            }
        }
    }

    private void SetStatus(string message, bool error = false)
    {
        _status.Text = message;
        _status.Foreground = error ? Palette.Error : Palette.Muted;
        _statusDot.Fill = error ? Palette.Error : Palette.Success;
    }

    internal string StatusText => _status.Text ?? string.Empty;
}







