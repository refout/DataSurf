using System.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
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
using DataSurf.Core.Connections;
using DataSurf.Core.Editing;
using DataSurf.Core.Export;
using DataSurf.Core.History;
using DataSurf.Core.Safety;
using DataSurf.Core.Settings;
using DataSurf.Core.Sql;
using DataSurf.Editor;
using DataSurf.Sql.Structure;
using DataSurf.Workspace;

namespace DataSurf.Desktop;

/// <summary>
/// 主窗口：左边结构树，中间编辑器，下边结果网格，底下状态栏。
/// 检查与补全都不设按钮——打字就自动检查，输入字母或点号就自动弹候选。
/// </summary>
internal sealed class ShellWindow : Window
{
    private readonly SessionHost _host;
    private readonly IReadOnlyList<ProviderDescriptor> _providers;
    private ExecutionPipeline _pipeline = new();
    private string? _environment;
    private readonly SqlLineColorizer _colorizer = new();
    private readonly SqlDiagnosticOverlay _overlay;
    private readonly ResultGridView _grid = new();
    private readonly TextEditor _editor = new();
    private readonly TextBlock _status = new();
    private readonly TextBlock _envBadge = new();
    private readonly TextBlock _infoLabel = new();
    private readonly TextBlock _resultSummary = new();
    private readonly TextBlock _resultFlags = new();
    private readonly TextBox _resultFilter = new();
    private readonly CheckBox _resultFilterRows = new() { Content = "过滤行", IsChecked = true };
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
    private readonly List<TableDocument> _tableDocs = new();

    /// <summary>页签顺序：元素是 QueryDocument 或 TableDocument。查询页共用同一个编辑器，切换时换文本。</summary>
    private readonly List<object> _docOrder = new();
    private readonly List<QueryDocument> _queryDocs = new();
    private QueryDocument? _activeQuery;

    /// <summary>一个查询页：自己的文本与文件状态，切走时存回来。</summary>
    private sealed class QueryDocument
    {
        public string Title { get; set; } = "查询";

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
    private GridSplitter? _resultSplitter;
    private readonly TextBlock _breadcrumb = new();
    private readonly TextBlock _databaseLabel = new();
    private readonly Border _databaseChip;
    private Button? _menuButton;
    private readonly TextBlock _tabTitle = new();

    /// <summary>查询页签前的数据源图标，连上哪个库就换哪个品牌标。</summary>
    private readonly ContentControl _tabBrand = new()
    {
        Content = Icons.View("database", 13),
        VerticalAlignment = VerticalAlignment.Center,
    };
    private readonly SelectableTextBlock _outputLog = new();
    private readonly SelectableTextBlock _planLog = new();
    private readonly ScrollViewer _planScroll = new()
    {
        HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        Background = Palette.Background,
    };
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
    private readonly TextBox _treeSearch = new();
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
            InsertTextAtCaret,
            EditConnectionAsync,
            ChooseSchemasAsync,
            RenameContainerAsync,
            DropContainerAsync,
            RenameObjectAsync,
            DropObjectAsync);
        _tree.View.SelectionChanged += (_, _) => OnTreeSelectionChanged();
        _objectPanel.Closed += () => _showObjectDetail.IsChecked = false;
        _historyPanel = new HistoryPanel(_history, OpenHistoryEntry);
        _historyPanel.Closed += () => _showHistory.IsChecked = false;
        _auditPanel = new AuditPanel(AuditStore.Default, ExportAuditAsync);
        _auditPanel.Closed += () => _showAudit.IsChecked = false;
        _search.Activated += entry => entry.Run();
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
        _editor.TextArea.TextView.LineTransformers.Add(_colorizer);
        _overlay = new SqlDiagnosticOverlay(_editor);
        _editor.TextArea.TextEntered += OnTextEntered;
        _editor.Text = DefaultQueryText;

        _grid.EditsChanged += UpdateEditBar;
        _grid.ExportRequested += format => _ = ExportAsync(format);
        _grid.InspectRequested += (column, value) => ShowLargeObject(column, value);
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

            await RestoreRecoveryAsync();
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
        return new Avalonia.Controls.Grid { Children = { root, _search, _quickDoc, _toast } };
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
        _activeQuery = new QueryDocument { Title = "查询", HeaderText = _tabTitle };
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
        left.Children.Add(BuildTransactionBar());
        left.Children.Add(BuildReconnectButton());

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
        };
        right.Children.Add(_databaseChip);
        right.Children.Add(BuildMenu());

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

    /// <summary>当前语句实际落在哪个库：DataGrip 把库名放在工具条上，这里做同样的常驻提示。</summary>
    private Border BuildDatabaseChip()
    {
        _databaseLabel.Text = "未连接";
        _databaseLabel.FontSize = 11;
        _databaseLabel.Foreground = Palette.Muted;
        _databaseLabel.VerticalAlignment = VerticalAlignment.Center;

        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Icons.View("database", 12, Palette.Faint),
                new TextBlock
                {
                    Text = "数据库",
                    FontSize = 11,
                    Foreground = Palette.Faint,
                    VerticalAlignment = VerticalAlignment.Center,
                },
                _databaseLabel,
            },
        };

        var chip = new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(7, 3),
            Margin = new Thickness(0, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = content,
        };
        ToolTip.SetTip(chip, "查询、脚本和单元格修改都在这个数据库里执行");
        return chip;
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
        _txButton.MinHeight = 30;
        _txButton.Padding = new Thickness(10, 0, 10, 0);
        _txButton.Flyout = new MenuFlyout { Items = { _beginTxItem, _commitTxItem, _rollbackTxItem } };
        ToolTip.SetTip(_txButton, "事务：开始、提交或回滚");

        UpdateTransactionBar();
        return _txButton;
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

    /// <summary>全局命令菜单：搜索、导出、执行、视图、会话、树展开、退出。</summary>
    private Control BuildMenu()
    {
        var items = new List<object>
        {
            Item("搜索…\tCtrl+K", () =>
            {
                OpenSearch();
                return Task.CompletedTask;
            }),
            new Separator(),
            Item("打开 SQL 文件…\tCtrl+O", OpenFileAsync),
            Item("保存\tCtrl+S", () => SaveFileAsync(saveAs: false)),
            Item("另存为…", () => SaveFileAsync(saveAs: true)),
            Item("本地历史…`tCtrl+Shift+H", ShowFileHistoryAsync),
            Item("数据库图表…", ShowDiagramAsync),
            new Separator(),
            Item("导出结果为 CSV…", () => ExportAsync("csv")),
            Item("导出结果为 JSON…", () => ExportAsync("json")),
            Item("导出为 INSERT 语句…", () => ExportAsync("insert")),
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
            }),
            new Separator(),
            Item("格式化 SQL\tCtrl+Alt+L", () =>
            {
                FormatSql();
                return Task.CompletedTask;
            }),
            Item("执行光标处语句\tF5", ExecuteAsync),
            Item("执行整个脚本", ExecuteScriptAsync),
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
            Item("执行计划对比…", () =>
            {
                ComparePlans();
                return Task.CompletedTask;
            }),
        };

        _showObjectDetail.Header = "对象详情";        _showObjectDetail.ToggleType = MenuItemToggleType.CheckBox;
        _showObjectDetail.IsChecked = false;
        _showObjectDetail.Click += (_, _) => ToggleObjectPanel();
        items.Add(_showObjectDetail);

        _showOutline.Header = "文件大纲";
        _showOutline.ToggleType = MenuItemToggleType.CheckBox;
        _showOutline.IsChecked = false;
        _showOutline.Click += (_, _) => ToggleOutlinePanel();
        items.Add(_showOutline);

        _showHistory.Header = "执行历史";
        _showHistory.ToggleType = MenuItemToggleType.CheckBox;
        _showHistory.IsChecked = false;
        _showHistory.Click += (_, _) => ToggleHistoryPanel();
        items.Add(_showHistory);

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
        items.Add(_showAudit);

        _themeItem.Header = "浅色模式";
        _themeItem.ToggleType = MenuItemToggleType.CheckBox;
        _themeItem.IsChecked = _settings.ThemeMode.Equals("light", StringComparison.OrdinalIgnoreCase);
        _themeItem.Click += (_, _) => ToggleTheme();
        items.Add(_themeItem);
        var sessionsItem = Item("会话与锁…", () =>
        {
            SessionsWindow.ShowAsync(this, _session, _connectionName);
            return Task.CompletedTask;
        });
        sessionsItem.IsEnabled = _session?.Descriptor.Has(Capabilities.SessionMonitor) == true;
        items.Add(sessionsItem);
        items.Add(Item("服务器状态…", () =>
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
        items.Add(Item("设置…", () =>
        {
            ShowSettings();
            return Task.CompletedTask;
        }));
        items.Add(Item("自定义动作…", () =>
        {
            DebugShowActions().Show(this);
            return Task.CompletedTask;
        }));
        items.Add(Item("比较结构…", () =>
        {
            new SchemaCompareWindow(_host, text =>
            {
                AddQueryTab();
                _editor.Document.Replace(0, _editor.Document.TextLength, text);
                _editor.Focus();
            }).Show(this);
            return Task.CompletedTask;
        }));
        items.Add(Item("导出诊断包…", () =>
        {
            new DiagnosticsWindow().Show(this);
            return Task.CompletedTask;
        }));
        items.Add(new Separator());
        items.Add(Item("全部展开", () =>
        {
            _tree.SetExpanded(true);
            return Task.CompletedTask;
        }));
        items.Add(Item("全部折叠", () =>
        {
            _tree.SetExpanded(false);
            return Task.CompletedTask;
        }));
        items.Add(new Separator());
        items.Add(Item("退出", () =>
        {
            Close();
            return Task.CompletedTask;
        }));

        var flyout = new MenuFlyout();
        foreach (var entry in items)
        {
            flyout.Items.Add(entry);
        }

        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("menu", Tokens.Icon),
            Flyout = flyout,
        };
        ToolTip.SetTip(button, "菜单");
        _menuButton = button;
        return button;
    }

    private MenuItem Item(string header, Func<Task> action)
    {
        var item = new MenuItem { Header = header };
        item.Click += async (_, _) => await action();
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

        var extension = format switch { "json" => "json", "insert" => "sql", _ => "csv" };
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

    private string GuessSchema() => string.IsNullOrEmpty(_breadcrumb.Text) ? "public" : _breadcrumb.Text.Split('/')[^1].Trim();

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

        // DataGrip 的左侧是两行：标题一行，工具栏单独一行，按钮左对齐
        var titleRow = new Border
        {
            Height = 34,
            Padding = new Thickness(10, 0),
            Child = new TextBlock
            {
                Text = "数据库资源管理器",
                FontSize = Tokens.FontBase,
                FontWeight = FontWeight.SemiBold,
                Foreground = Palette.TextStrong,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        DockPanel.SetDock(titleRow, Dock.Top);
        panel.Children.Add(titleRow);

        var tools = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                IconButton("plug", "连接数据源", ShowConnectAsync),
                IconButton("unplug", "断开连接", DisconnectAsync),
                IconButton("settings", "编辑当前连接", EditCurrentConnectionAsync),
                IconButton("filter", "选择显示的 schema", ChooseCurrentSchemasAsync),
                Separator(),
                IconButton("refresh", "重新载入结构", async () =>
                {
                    if (_session is not null)
                    {
                        await _tree.LoadAsync(_session, _connectionName, SavedConnections(), _hiddenSchemas, hidden => _ = ApplyHiddenSchemasAsync(hidden));
                        SyncTreeConnectionStates();
                    }
                }),
            },
        };

        var toolsRow = new Border
        {
            Height = 34,
            Padding = new Thickness(6, 0),
            Child = tools,
        };
        DockPanel.SetDock(toolsRow, Dock.Top);
        panel.Children.Add(toolsRow);

        // 树内搜索：按名称模糊匹配，只改可见性，不重新拉结构
        _treeSearch.PlaceholderText = "按名称过滤…";
        _treeSearch.FontSize = 12;
        _treeSearch.Margin = new Thickness(8, 0, 8, 6);
        _treeSearch.TextChanged += (_, _) => ApplyTreeFilter(_treeSearch.Text);
        var searchHost = new Border
        {
            Background = Palette.Surface,
            Padding = new Thickness(0, 2, 0, 0),
            Child = _treeSearch,
        };
        DockPanel.SetDock(searchHost, Dock.Top);
        panel.Children.Add(searchHost);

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

    private Control BuildWorkArea()
    {
        _editor.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _editor.FontSize = _settings.EditorFontSize;
        _editor.ShowLineNumbers = _settings.ShowLineNumbers;
        _editor.Background = Palette.Background;
        _editor.Padding = new Thickness(6, 6, 0, 6);

        // 当前行高亮与行号配色跟着主题走
        _editor.Options.HighlightCurrentLine = true;
        _editor.TextArea.TextView.CurrentLineBackground = Palette.SurfaceAlt;
        _editor.TextArea.TextView.CurrentLineBorder = new Pen(Palette.Border, 1);
        _editor.TextChanged += (_, _) =>
        {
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
        var queryDoc = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        queryDoc.Children.Add(toolbar);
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

        _resultPanel = BuildResultPanel();

        var grid = new AvaloniaGrid
        {
            RowDefinitions = new RowDefinitions("*,3,320"),
            Children = { work, _resultSplitter, _resultPanel }
        };
        AvaloniaGrid.SetRow(work, 0);
        AvaloniaGrid.SetRow(_resultSplitter, 1);
        AvaloniaGrid.SetRow(_resultPanel, 2);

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
            Margin = new Thickness(0, 0, 12, 0),
            Children = { _editSummary, _commitEditsButton, _revertEditsButton, _resultSummary, _resultFlags },
        };

        var tabs = _resultTabs;
        tabs.VerticalAlignment = VerticalAlignment.Bottom;
        _resultFilter.Width = 120;
        _resultFilter.FontSize = 12;
        _resultFilter.PlaceholderText = "过滤本页";
        _resultFilter.VerticalAlignment = VerticalAlignment.Center;
        _resultFilter.Margin = new Thickness(12, 0, 6, 0);
        _resultFilter.TextChanged += (_, _) =>
        {
            _grid.SetFilter(_resultFilterRows.IsChecked == true ? _resultFilter.Text : null);
            UpdateResultSummary();
        };
        _resultFilterRows.FontSize = 12;
        _resultFilterRows.VerticalAlignment = VerticalAlignment.Center;
        _resultFilterRows.IsCheckedChanged += (_, _) =>
        {
            _grid.SetFilter(_resultFilterRows.IsChecked == true ? _resultFilter.Text : null);
            UpdateResultSummary();
        };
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

        var resultFilter = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Bottom,
            Children = { _resultFilter, _resultFilterRows },
        };

        var header = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(tabs, Dock.Left);
        header.Children.Add(tabs);
        DockPanel.SetDock(resultFilter, Dock.Left);
        header.Children.Add(resultFilter);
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

        _planLog.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _planLog.FontSize = 12;
        _planLog.Foreground = Palette.Code;
        _planLog.Margin = new Thickness(10, 6);
        _planLog.TextWrapping = TextWrapping.NoWrap;
        _planScroll.Content = _planLog;
        _planScroll.IsVisible = false;

        var body = new Panel { Children = { _grid, _outputScroll, _planScroll } };

        var panel = new DockPanel { Background = Palette.Background, Children = { headerHost, body } };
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
        _planScroll.IsVisible = tab == ResultTab.Plan;

        if (_resultTabs is not null && _resultTabs.SelectedIndex != (int)tab)
        {
            _resultTabs.SelectedIndex = (int)tab;
        }
    }

    private void ShowPlan(string sql, QueryResult plan)
    {
        var lines = new System.Text.StringBuilder();
        lines.Append("语句  ").Append(Preview(sql)).Append('\n').Append('\n');
        if (plan.Columns.Count == 0)
        {
            lines.Append(plan.Message ?? "（没有返回执行计划）");
        }
        else
        {
            foreach (var row in plan.Rows)
            {
                lines.Append(string.Join("  ", row.Select(static v => v?.ToString() ?? "NULL"))).Append('\n');
            }
        }

        lines.Append('\n').Append("耗时 ").Append(plan.Elapsed.TotalMilliseconds.ToString("F1")).Append(" ms");
        _planLog.Text = lines.ToString();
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
    private Button RunButton()
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.Solid("play", Tokens.Icon, Palette.Run),
        };
        ToolTip.SetTip(button, "执行光标处语句或选中内容（F5 / Ctrl+Enter）");
        button.Click += async (_, _) => await ExecuteAsync();
        return button;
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
        var edited = await ConnectDialog.ShowAsync(
            this,
            _providers,
            profile.ProviderId,
            profile,
            names,
            "编辑数据源",
            "保存");
        if (edited is null)
        {
            return;
        }

        try
        {
            var store = ConnectionStore.Default;
            store.Save(
                ToSaved(edited, saved.Id),
                sshPassword: edited.Tunnel?.Password,
                proxyPassword: edited.Proxy?.Password);

            if (!saved.Name.Equals(edited.Name, StringComparison.OrdinalIgnoreCase))
            {
                if (_settings.HiddenSchemas.Remove(saved.Name, out var hidden))
                {
                    _settings.HiddenSchemas[edited.Name] = hidden;
                    _settings.Save();
                }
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
        var confirmed = await DropConfirmWindow.ShowAsync(
            this,
            isView ? "删除视图" : "删除表",
            isView ? "确认删除这个视图？" : "确认删除这张表？",
            reference.Container + "." + reference.Name,
            isView ? "视图定义会被删除，底层表不受影响。" : "表里的数据和索引会一起删除，且不能撤销。");
        if (!confirmed)
        {
            return;
        }

        await ExecuteDdlAsync(
            session,
            "drop " + (isView ? "view" : "table") + " " + Qualified(reference),
            (isView ? "视图已删除：" : "表已删除：") + reference.Name);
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
            _breadcrumb.Text = name + " / " + DatabaseName(_profile ?? new ConnectionProfile(session.Descriptor.Id, name, string.Empty)) + " / " + container;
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
            profile.TimeZone);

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
        var profile = await ConnectDialog.ShowAsync(
            this,
            _providers,
            "postgres",
            existingNames: SavedConnections().Select(static c => c.Name).ToArray());
        if (profile is null)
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
    private string DatabaseName(ConnectionProfile profile)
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
        ToolTip.SetTip(_databaseChip, profile.Name + " → " + database + "；查询、脚本和单元格修改都在这里执行");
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
        _tabTitle.Text = descriptor.DisplayName + " · " + profile.Name;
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
        var snapshot = await SchemaSnapshot.LoadAsync(session, container, 500, CancellationToken.None);
        _schema = snapshot;

        _breadcrumb.Text = profile.Name + " / " + DatabaseName(profile) + " / " + container;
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
        _resultSummary.Text = string.Empty;
        _resultFlags.Text = string.Empty;
        _tabTitle.Text = "DataSurf";
        _tabBrand.Content = Icons.View("database", 13);
        _databaseLabel.Text = "未连接";
        _databaseLabel.Foreground = Palette.Muted;
        ToolTip.SetTip(_databaseChip, "还没有连接数据源");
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

                var plan = ParameterBinder.Plan(statement, _session.Descriptor.Id, inputs);
                var parameterOutcome = await _pipeline.RunWithParametersAsync(_session, statement, plan, token);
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
            SetStatus(ex.GetType().Name + "：" + ex.Message, error: true);
            AppendOutput("失败：" + ex.GetType().Name + "：" + ex.Message);
            OfferReconnect(ex);
        }
        finally
        {
            _busy = false;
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
        ShowQueryEditor();
        SetStatus("执行脚本…");
        AppendOutput("执行脚本：" + Preview(_editor.Text ?? string.Empty));

        try
        {
            WarnRisk(_editor.Text ?? string.Empty);
            var outcomes = await _pipeline.RunScriptAsync(_session, _editor.Text ?? string.Empty, _execution.Token);
            var last = outcomes[^1];
            _grid.SetResult(last.Result);
            _resultSummary.Text = "脚本 " + outcomes.Count + " 条 · 最后一条 " + last.Result.Elapsed.TotalMilliseconds.ToString("F1") + " ms";
            _resultFlags.Text = string.Empty;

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
            _execution?.Dispose();
            _execution = null;
            UpdateTransactionBar();
        }
    }

    /// <summary>执行计划只看光标所在的那一条，不跑整段。</summary>
    /// <summary>把一次执行结果铺到界面上：网格、统计、截断标记，顺带复位待提交条。</summary>
    private void ApplyResult(QueryResult result)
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
        _resultFilter.Text = string.Empty;
        UpdateResultSummary();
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

    /// <summary>树内搜索：写入过滤词并回一条命中数，供状态栏与自检用。</summary>
    private void ApplyTreeFilter(string? text)
    {
        var hits = _tree.ApplyFilter(text);
        if (string.IsNullOrWhiteSpace(text))
        {
            SetStatus("结构已重新载入");
            return;
        }

        SetStatus(hits == 0 ? "没有匹配 “" + text + "” 的对象" : "匹配 " + hits + " 个对象", error: hits == 0);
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
            await SettingsWindow.ShowAsync(this, _settings, ApplySettings);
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
        if (_activeQuery?.HeaderText is { } label)
        {
            label.Text = _filePath is null ? _activeQuery.Title : Path.GetFileName(_filePath);
        }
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

        entries.Add(new SearchEntry("文档", "查询编辑器", "编辑器", ShowQueryEditor));        for (var i = 0; i < _tableDocs.Count; i++)
        {
            var doc = _tableDocs[i];
            entries.Add(new SearchEntry("文档", doc.Key, "表数据", () => ShowDocument(_docOrder.IndexOf(doc))));
        }

        entries.Add(new SearchEntry("命令", "新建查询", "新开一页", () => AddQueryTab()));
        entries.Add(new SearchEntry("命令", "执行", "F5", () => _ = ExecuteAsync()));
        entries.Add(new SearchEntry("命令", "执行脚本", "遇错中断", () => _ = ExecuteScriptAsync()));
        entries.Add(new SearchEntry("命令", "执行计划", "当前语句", () => _ = ExplainAsync()));
        entries.Add(new SearchEntry("命令", "格式化 SQL", "Ctrl+Alt+L", FormatSql));
        entries.Add(new SearchEntry("命令", "导出 CSV", "当前结果", () => _ = ExportAsync("csv")));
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
        _tabTitle.Text = session.Descriptor.DisplayName + " · " + name;
        _tabBrand.Content = ProviderBrand.View(session.Descriptor.Id, 14);
        SetDatabaseContext(profile);
        ResultGridView.DisplayTimeZone = ResolveTimeZone(profile.TimeZone ?? _settings.TimeZone);
        _tree.SetConnectionState(name, TreeConnectionState.Connected);
        SetStatus("已切换到 " + name);

        try
        {
            var container = await PickContainerAsync(session);
            _schema = await SchemaSnapshot.LoadAsync(session, container, 500, CancellationToken.None);
            _breadcrumb.Text = name + " / " + DatabaseName(profile) + " / " + container;
            _infoLabel.Text = _schema.TableCount + " 表 / " + _schema.ColumnCount + " 列";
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
                proxyPassword: profile.Proxy?.Password);
        }
        catch (Exception ex)
        {
            Console.WriteLine("SAVE_CONN=" + ex.Message);
        }
    }

    /// <summary>自检用：写入树内搜索词，打印命中数。</summary>
    internal void TreeFilterForTest(string text)
    {
        _treeSearch.Text = text;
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
    internal ConnectDialog? CreateEditDialogForTest(string connectionName)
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
        return new ConnectDialog(_providers, profile.ProviderId, profile, names, "编辑数据源", "保存");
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
        var sql = "select * from " + TableDocument.Qualified(reference.Container, reference.Name) + " limit 500;";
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
        document.ExportRequested += (format, result) => _ = ExportAsync(format, result);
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

        // 结果区只在查询页显示
        if (_resultPanel is not null)
        {
            _resultPanel.IsVisible = query;
        }

        if (_resultSplitter is not null)
        {
            _resultSplitter.IsVisible = query;
        }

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
        StashActiveQuery();

        var doc = new QueryDocument { Title = "查询 " + (_queryDocs.Count + 1) };
        var text = new TextBlock
        {
            Text = doc.Title,
            FontSize = 12,
            Foreground = Palette.TextStrong,
            VerticalAlignment = VerticalAlignment.Center,
        };
        doc.HeaderText = text;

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
        _editor.Text = string.Empty;
        _editor.Focus();
        return index;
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
                _activeQuery = null;
            }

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
            var columns = await _session.GetColumnsAsync(reference.Container, reference.Name, CancellationToken.None);
            var indexes = await _session.GetIndexesAsync(reference.Container, reference.Name, CancellationToken.None);
            var window = new SchemaEditorWindow(_session, reference.Container, reference.Name, columns, indexes);
            if (await window.ShowDialog<bool>(this))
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

        var columns = await _session.GetColumnsAsync(schema, table, CancellationToken.None);
        var indexes = await _session.GetIndexesAsync(schema, table, CancellationToken.None);
        var window = new SchemaEditorWindow(_session, schema, table, columns, indexes);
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
            foreach (var (row, cells) in _grid.PendingEdits())
            {
                var changes = new List<CellChange>();
                foreach (var (column, value) in cells)
                {
                    if (column < 0 || column >= names.Length)
                    {
                        continue;
                    }

                    changes.Add(new CellChange(names[column], value));
                }

                if (changes.Count == 0)
                {
                    continue;
                }

                var originals = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < names.Length && i < row.Length; i++)
                {
                    originals[names[i]] = row[i];
                }

                var plan = UpdatePlanner.Plan(_targetSchema, _targetTable, _tableColumns, originals, changes);
                var outcome = await _session.ExecuteWithParametersAsync(
                    plan.Sql,
                    plan.Parameters,
                    DataSurf.Abstractions.SqlParameterStyle.Named,
                    CancellationToken.None);
                affected += Math.Max(0, outcome.AffectedRows);
                AppendOutput("UPDATE：" + Preview(plan.Sql));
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

    internal Task RunVisibleAsync() => ExecuteAsync();

    /// <summary>自检：在查询结果上方输入本页过滤词并回读命中数。</summary>
    internal void DebugFilterResult(string text)
    {
        _resultFilter.Text = text;
        _grid.SetFilter(_resultFilterRows.IsChecked == true ? text : null);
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

        if (e.Key == Key.Escape && _quickDoc.IsVisible)
        {
            e.Handled = true;
            _quickDoc.Hide();
            return;
        }

        if (ctrl && (e.Key == Key.K || (e.Key == Key.F && e.KeyModifiers.HasFlag(KeyModifiers.Shift))))
        {
            e.Handled = true;
            OpenSearch();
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
            FormatSql();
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






