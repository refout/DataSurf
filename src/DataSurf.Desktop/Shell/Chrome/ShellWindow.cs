using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.CodeCompletion;
using AvaloniaGrid = Avalonia.Controls.Grid;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Audit;
using DataSurf.Core.History;
using DataSurf.Core.Results.GridParity;
using DataSurf.Core.Settings;
using DataSurf.Core.Values;
using DataSurf.Desktop.Diagnostics;
using DataSurf.Sql.Structure;
using DataSurf.Workspace;

namespace DataSurf.Desktop.Shell.Chrome;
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

    private CheckBox _findSelection = new();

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

    /// <summary>当前连接的会话号与开始时间，审计摘要用。</summary>
    private string _sessionId = string.Empty;

    private DateTimeOffset _sessionStarted = DateTimeOffset.Now;

    private IReadOnlyList<string> _hiddenSchemas = Array.Empty<string>();

    /// <summary>搜索全部模式追加的候选；换连接时清空。</summary>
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

        /// <summary>本页处于折叠状态的行号；切走再切回来按这份记录恢复。</summary>
        public HashSet<int> ClosedFoldLines { get; } = new();
    }

    private Control? _queryDoc;

    private Control? _emptyDoc;

    private TextBlock? _emptyTitle;
    private TextBlock? _emptyHint;
    private Button? _emptyNew;

    private Control? _resultPanel;

    private Control? _resultBody;

    private GridSplitter? _resultSplitter;

    private bool _resultCollapsed;

    /// <summary>当前可见页签是否为查询编辑器页；表数据页不保留查询结果那条固定高度空槽。</summary>
    private bool _showingQuery;

    private bool _aggregateEnabled;

    private Button? _aggregateButton;

    private readonly StackPanel _resultSetStrip = new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = Tokens.GroupGap,
        Margin = new Thickness(Tokens.GroupGap, 0),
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

    /// <summary>窗口级工具条外壳；语言切换后整体重建内部菜单与按钮提示。</summary>
    private Border? _toolbarBorder;

    /// <summary>底部状态栏外壳；供无头几何回读与取证回测。</summary>
    private Border? _statusBarBorder;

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
        Content = Icons.View("lock", Tokens.IconSize),
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(Tokens.GroupGap, 0, 0, 0),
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

    private UsageHighlightController? _usageController;

    private readonly QuickDocPanel _quickDoc = new();

    private readonly FileHistoryStore _fileHistory = FileHistoryStore.CreateDefault();

    private readonly EditorHistoryStore _editorHistory = EditorHistoryStore.Default;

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

    /// <summary>即时提交进行中标记：避免改动事件在等待回库期间重复触发提交。</summary>
    private bool _committingImmediately;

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

    /// <summary>数据源行 N/M 徽标汇总：库名 →（已勾选数 / 总数），浮层打开后缓存供徽标回读。</summary>
    private readonly Dictionary<string, (int Shown, int Total)> _filterSummaryCache = new(StringComparer.OrdinalIgnoreCase);

    private DataSurf.Core.Tunneling.TunneledSession? _tunneled;

    private readonly Button _reconnect = new();

    /// <summary>自检取当前会话用，界面本身不读这个属性。</summary>
    internal IDbSession? SessionForDebug => _session;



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
        TableColumnStates.Bind(_settings);
        _bookmarkMargin = new BookmarkMargin(() => ActiveBookmarkLines().ToArray());

        // 网格密度与时区在网格创建前落到静态口径，改完设置新开的结果页立即生效
        ResultGridView.RowHeight = _settings.GridRowHeight;
        ResultGridView.CellFontSize = _settings.GridFontSize;
        ResultGridView.ZoomPercent = _settings.ZoomPercent;
        SchemaTree.ZoomPercent = _settings.ZoomPercent;
        ResultGridView.DisplayTimeZone = ResolveTimeZone(_settings.TimeZone);
        ResultGridView.TemporalFormats = new TemporalFormats(
            _settings.DateTimeFormat,
            _settings.DateTimeWithZoneFormat,
            _settings.TimeFormat,
            _settings.TimeWithZoneFormat,
            _settings.DateFormat,
            _settings.TimeZoneFormat);
        ResultGridView.DefaultExportFormat = _settings.ExportFormat;
        ResultGridView.DefaultPageSize = _settings.DefaultPageSize;
        ResultGridView.DefaultPagingDock = ResultGridView.DockFromSetting(_settings.PagingControlPosition);
        ResultGridView.LinkPolicy = new LinkOpenPolicy(
            _settings.OpenSecureLinks,
            _settings.OpenHttpLinks,
            _settings.OpenLocalFileLinks,
            _settings.AssumeHttpWhenProtocolMissing);
        // 追加排序修饰键同属网格静态口径，启动时按持久化偏好落静态配置，不必等设置窗 Apply。
        HeaderGesture.AppendModifier = _settings.SortAppendModifier;
        DataSurf.Desktop.Diagnostics.StartupTrace.Mark("window_ctor");
        _providers = host.Providers;
        _grid.ApplyPagingDefaults();
        _databaseChip = BuildDatabaseChip();
        _tree = new SchemaTree(
            message => SetStatus(message),
            OpenTable,
            ShowDefinitionAsync,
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
            ChooseDatabasesAsync,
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
            openDdlInConsole: OpenDdlInTab,
            deactivateConnection: DeactivateConnectionAsync,
            reactivateConnection: ReactivateConnectionAsync,
            databaseFilterSummary: FilterDatabaseSummary,
            snapshotResolver: () => _schema);
        DataSurf.Desktop.Diagnostics.StartupTrace.Mark("tree_built");
        TagSettingsBridge.Current = _settings;
        _tree.View.SelectionChanged += (_, _) => _ = OnTreeSelectionChangedAsync();
        _objectPanel.Closed += () => _showObjectDetail.IsChecked = false;
        _historyPanel = new HistoryPanel(_history, OpenHistoryEntry, RerunHistoryEntry);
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
        _projectView = BuildProjectView();
        DataSurf.Desktop.Diagnostics.StartupTrace.Mark("panels_built");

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
            RebuildEditorFoldings();
        };

        Content = BuildLayout();
        DataSurf.Desktop.Diagnostics.StartupTrace.Mark("layout_built");
        ApplyWindowMaterial();
        SubscribeLanguageChanged();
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
        InitEditorPair();
        _editor.TextArea.TextEntered += OnTextEntered;
        _editor.Text = DefaultQueryText;
        RebuildEditorFoldings();
        _savedText = DefaultQueryText;

        _grid.EditsChanged += UpdateEditBar;
        _grid.StatusRequested += message => SetStatus(message);
        _grid.SummaryRequested += summary => _infoLabel.Text = summary;
        _grid.ExportRequested += format => _ = ExportAsync(format);
        _grid.InspectRequested += (column, value) => ShowLargeObject(column, value);
        _grid.TransposeRequested += () => GridTransposeWindow.ShowFor(_grid, this);
        _grid.EditInEditorRequested += ShowTextInEditor;
        _grid.CompareCellRequested += (column, text) => _ = CompareCurrentCellAsync(column, text);
        _grid.RenameColumnRequested += (index, current) => _ = RenameGridColumnAsync(index, current);
        _grid.GoToRowRequested += () => _ = GoToRowAsync();
        _grid.FetchNextRequested += () => _ = FetchNextBatchAsync();
        _grid.ReloadRequested += () => _ = ReloadCurrentResultAsync();
        _grid.ChangeDefaultPageSizeRequested += SetDefaultPageSize;
        _grid.ColumnConditionRequested += index => _ = PromptColumnConditionAsync(index);
        _grid.DeleteRowsRequested += () => _ = DeleteSelectedResultRowsAsync();
        _grid.ShowDdlRequested += () => _ = ShowResultGridDdlAsync();
        _grid.DumpRequested += (_, _) => _ = OpenGridDumpAsync();
        _grid.AddColumnRequested += (_, _) => _ = OpenGridAddColumnAsync();
        _grid.ImportCsvRequested += (_, _) => _ = OpenGridCsvImportAsync();
        _grid.ColumnOptionsRequested += (_, _) => _ = OpenGridColumnOptionsAsync();
        WireP3GridEvents();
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

            if (!EnvSwitches.UiSkipRecovery)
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

    private (string Label, string Text)? _lastPlan;

    private (string Label, string Text)? _previousPlan;

    private Window? _planCompareWindow;

    /// <summary>执行键：16 px 实心三角，颜色 #4B7D4F。</summary>
    private Button? _runButton;

    /// <summary>编辑器上方工具条整行：左动作组、右数据源/事务组。</summary>
    private DockPanel? _editorToolbarBar;

    /// <summary>编辑器工具条左侧动作组（执行、脚本、计划、格式化等）。</summary>
    private StackPanel? _editorToolbarLeft;

    /// <summary>编辑器工具条右侧数据源胶囊与事务组。</summary>
    private StackPanel? _editorToolbarRight;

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

    /// <summary>视图菜单里的“对象详情”开关：关掉只是隐藏，选中的对象还留着。</summary>
    /// <summary>历史面板开关；菜单勾选项是与面板同一条状态。</summary>
    /// <summary>比较基准：最近一次显式固定的结果，换结果不覆盖。</summary>
    private QueryResult? _baselineResult;

    private string _baselineLabel = string.Empty;

    private Window? _largeObjectWindow;

    private CellTextWindow? _cellTextViewer;

    private Window? _compareWindow;

    private DataSurf.Core.Results.DiffResult? _lastCompare;
}
