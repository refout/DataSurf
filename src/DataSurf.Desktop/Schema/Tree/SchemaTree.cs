using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Schema.Tree;
/// <summary>树节点上挂的对象身份，右侧详情面板和“给这张表生成查询”都靠它。</summary>
internal sealed record ObjectRef(string Container, string Name, string Kind);

/// <summary>树里的 schema 节点；选中它时切换会话的当前 schema，而不是当普通文件夹。</summary>
internal sealed record SchemaRef(string Name);

/// <summary>树里的对象类型分组节点；展开它时按缓存清单物化下属对象节点。</summary>
internal sealed record SchemaGroupRef(string Container, string Kind);

/// <summary>连接图标右下角状态点的四种状态，对应 DataGrip 的已连接/连接中/断开/失败。</summary>
internal enum TreeConnectionState
{
    Idle,
    Connecting,
    Connected,
    Failed,
}

/// <summary>
/// 左侧结构树。按需展开：点开哪层才查哪层，
/// 连上即全量预拉会在大库上卡住。
/// </summary>
internal sealed partial class SchemaTree
{

    private readonly TreeView _view = new()
    {
        Background = Palette.Surface
    };

    /// <summary>当前 IDE 缩放百分比；外壳启动与改设置时落这个静态口径，节点新建与重排都按它换算。</summary>
    public static int ZoomPercent { get; set; } = UiScale.DefaultPercent;

    /// <summary>树节点行高基数（DIP），与 App.axaml 里 TreeViewItem 的 MinHeight 口径一致。</summary>
    internal const double BaseRowHeight = 24;

    /// <summary>结构树每级缩进（DIP），对齐 DataGrip 实测每级净位移；箭头与图标作为整体按层级右移。</summary>
    internal const double IndentPerLevel = 18;

    /// <summary>三角容器右缘回收量（DIP，负 margin）：收窄三角槽与图标之间的空隙，对齐 DataGrip 同层箭头—图标间距；不改动箭头尺寸与缩进。</summary>
    internal const double ChevronTrailingGap = -2;

    private readonly Action<string> _report;
    private readonly Action<string, string> _openTable;
    private readonly Func<ObjectRef, Task> _openDefinition;
    private readonly Action<ObjectRef> _generateSelect;
    private readonly Action<ObjectRef>? _importData;
    private readonly Action<ObjectRef>? _editSchema;
    private readonly Action<DataSurf.Core.Actions.CustomAction, ObjectRef>? _runAction;
    private readonly Func<Task>? _reload;
    private readonly Func<SavedConnection, TreeViewItem?, Task>? _connectSaved;
    private readonly Func<Task>? _disconnect;
    private readonly Func<string>? _databaseName;
    private readonly Func<SavedConnection, Task>? _editConnection;
    private readonly Func<SavedConnection, Task>? _chooseSchemas;
    private readonly Func<SavedConnection, Task>? _chooseDatabases;
    private readonly Func<SavedConnection, (int Shown, int Total)?>? _databaseFilterSummary;
    private readonly Func<SchemaSnapshot?>? _snapshotResolver;
    private readonly Dictionary<TreeViewItem, FilterBadge> _filterBadges = new();

    private sealed record FilterBadge(Button Anchor, TextBlock Badge);
    private readonly Func<IDbSession, string, Task>? _renameContainer;
    private readonly Func<IDbSession, string, Task>? _dropContainer;
    private readonly Func<IDbSession, ObjectRef, Task>? _renameObject;
    private readonly Func<IDbSession, ObjectRef, Task>? _dropObject;
    private readonly Func<string, Task>? _newTable;
    private readonly Func<string, Task>? _newView;
    private readonly Func<IDbSession, ObjectRef, Task>? _modifyView;
    private readonly Func<string, Task>? _newSequence;
    private readonly Func<IDbSession, ObjectRef, Task>? _modifySequence;
    private readonly Func<string, bool, Task>? _newRoutine;
    private readonly Func<IDbSession, ObjectRef, Task>? _modifyRoutine;
    private readonly Func<Task>? _newSchema;
    private readonly Func<IDbSession, string, Task>? _modifySchema;
    private readonly Func<string, Task>? _newTrigger;
    private readonly Func<IDbSession, ObjectRef, Task>? _modifyTrigger;
    private readonly Func<IDbSession, ObjectRef, Task>? _dropTrigger;
    private readonly Func<string, string, Task>? _newType;
    private readonly Func<IDbSession, ObjectRef, Task>? _modifyType;
    private readonly Func<IDbSession, ObjectRef, Task>? _dropType;
    private readonly Func<IDbSession, Task>? _manageRoles;
    private readonly Func<Task>? _newDatabase;
    private readonly Func<Task>? _modifyDatabase;
    private readonly Action<string>? _insertText;
    private readonly Action<string>? _openDdlInConsole;
    private readonly Func<int>? _openSessionCount;
    private readonly Func<SavedConnection, Task>? _deactivateConnection;
    private readonly Func<SavedConnection, Task>? _reactivateConnection;
    private readonly Dictionary<string, ConnectionRow> _connectionRows = new(StringComparer.OrdinalIgnoreCase);
    private IDbSession? _session;

    /// <summary>容器对象清单缓存：首次展开容器时抓一次，树重建时复用；结构改写、强制重读或断开时清空。</summary>
    private readonly Dictionary<string, IReadOnlyList<DbObject>> _containerObjectCache = new(StringComparer.OrdinalIgnoreCase);

    public SchemaTree(
        Action<string> report,
        Action<string, string> openTable,
        Func<ObjectRef, Task> openDefinition,
        Action<ObjectRef> generateSelect,
        Action<ObjectRef>? importData = null,
        Action<ObjectRef>? editSchema = null,
        Action<DataSurf.Core.Actions.CustomAction, ObjectRef>? runAction = null,
        Func<Task>? reload = null,
        Func<SavedConnection, TreeViewItem?, Task>? connectSaved = null,
        Func<Task>? disconnect = null,
        Func<string>? databaseName = null,
        Action<string>? insertText = null,
        Func<SavedConnection, Task>? editConnection = null,
        Func<SavedConnection, Task>? chooseSchemas = null,
        Func<SavedConnection, Task>? chooseDatabases = null,
        Func<IDbSession, string, Task>? renameContainer = null,
        Func<IDbSession, string, Task>? dropContainer = null,
        Func<IDbSession, ObjectRef, Task>? renameObject = null,
        Func<IDbSession, ObjectRef, Task>? dropObject = null,
        Func<string, Task>? newTable = null,
        Func<Task>? newDatabase = null,
        Func<Task>? modifyDatabase = null,
        Func<string, Task>? newView = null,
        Func<IDbSession, ObjectRef, Task>? modifyView = null,
        Func<string, Task>? newSequence = null,
        Func<IDbSession, ObjectRef, Task>? modifySequence = null,
        Func<string, bool, Task>? newRoutine = null,
        Func<IDbSession, ObjectRef, Task>? modifyRoutine = null,
        Func<Task>? newSchema = null,
        Func<IDbSession, string, Task>? modifySchema = null,
        Func<string, Task>? newTrigger = null,
        Func<IDbSession, ObjectRef, Task>? modifyTrigger = null,
        Func<IDbSession, ObjectRef, Task>? dropTrigger = null,
        Func<string, string, Task>? newType = null,
        Func<IDbSession, ObjectRef, Task>? modifyType = null,
        Func<IDbSession, ObjectRef, Task>? dropType = null,
        Func<IDbSession, Task>? manageRoles = null,
        Func<int>? openSessionCount = null,
        Action<string>? openDdlInConsole = null,
        Func<SavedConnection, Task>? deactivateConnection = null,
        Func<SavedConnection, Task>? reactivateConnection = null,
        Func<SavedConnection, (int Shown, int Total)?>? databaseFilterSummary = null,
        Func<SchemaSnapshot?>? snapshotResolver = null)
    {
        _report = report;
        _openTable = openTable;
        _openDefinition = openDefinition;
        _generateSelect = generateSelect;
        _importData = importData;
        _editSchema = editSchema;
        _runAction = runAction;
        _reload = reload;
        _connectSaved = connectSaved;
        _disconnect = disconnect;
        _databaseName = databaseName;
        _editConnection = editConnection;
        _chooseSchemas = chooseSchemas;
        _chooseDatabases = chooseDatabases;
        _databaseFilterSummary = databaseFilterSummary;
        _renameContainer = renameContainer;
        _dropContainer = dropContainer;
        _renameObject = renameObject;
        _dropObject = dropObject;
        _newTable = newTable;
        _newView = newView;
        _modifyView = modifyView;
        _newSequence = newSequence;
        _modifySequence = modifySequence;
        _newRoutine = newRoutine;
        _modifyRoutine = modifyRoutine;
        _newSchema = newSchema;
        _modifySchema = modifySchema;
        _newTrigger = newTrigger;
        _modifyTrigger = modifyTrigger;
        _dropTrigger = dropTrigger;
        _newType = newType;
        _modifyType = modifyType;
        _dropType = dropType;
        _manageRoles = manageRoles;
        _openSessionCount = openSessionCount;
        _newDatabase = newDatabase;
        _modifyDatabase = modifyDatabase;
        _insertText = insertText;
        _openDdlInConsole = openDdlInConsole;
        _deactivateConnection = deactivateConnection;
        _reactivateConnection = reactivateConnection;
        _snapshotResolver = snapshotResolver;

        // TreeView 默认不可聚焦；工具窗激活与键盘导航都需要树本身能接焦点。
        _view.Focusable = true;
        InitializeRowState();

        // 双击挂在树这一层而不是每个节点上：TreeView 自己会吃掉节点上的按下事件，
        // 逐节点订阅时灵时不灵；挂在这里从事件源往上找节点，稳定得多。
        // handledEventsToo=true：节点模板先把双击标成已处理时，树上的处理器仍能收到，
        // 否则双击落在文字等非图标元素上时冒泡到 _view 已经失效，表名双击打不开。
        _view.AddHandler(InputElement.DoubleTappedEvent, OnTreeDoubleTapped, RoutingStrategies.Bubble, true);
        // TreeViewItem 模板会吃掉右键，只挂 ContextMenu 属性在实机上不弹；这里统一在树上接管。
        _view.AddHandler(Control.ContextRequestedEvent, OnTreeContextRequested, RoutingStrategies.Tunnel);
        _view.AddHandler(InputElement.PointerPressedEvent, OnTreePointerPressed, RoutingStrategies.Tunnel);
        _view.AddHandler(InputElement.PointerReleasedEvent, OnTreePointerReleased, RoutingStrategies.Tunnel);
        // DataGrip 的结构树没有常驻搜索框：聚焦树后直接敲字，就地选中第一个匹配项。
        _view.AddHandler(InputElement.KeyDownEvent, OnTreeKeyDown, RoutingStrategies.Tunnel);
        _typeSearchReset.Tick += (_, _) =>
        {
            _typeSearchReset.Stop();
            _typeSearch = string.Empty;
        };
    }

    private TreeViewItem? _rightPressedItem;
    private readonly DispatcherTimer _typeSearchReset = new() { Interval = TimeSpan.FromSeconds(1.4) };
    private string _typeSearch = string.Empty;

    /// <summary>当前在树里选中的表/视图等对象；工具栏的 DDL、预览按钮靠它取目标。</summary>
    public ObjectRef? SelectedObject =>
        _view.SelectedItem is TreeViewItem { Tag: ObjectRef reference } ? reference : null;

    public TreeView View => _view;

    /// <summary>工具窗激活：把焦点交给树；有选中项时落到对应节点容器上。</summary>
    internal void FocusTree()
    {
        _view.Focus();
        if (_view.SelectedItem is TreeViewItem item)
        {
            item.Focus();
        }
    }

    /// <summary>IDE 缩放变化后，把现存节点的行高与字号按新系数重排；不重建数据。</summary>
    internal void ApplyZoom()
    {
        foreach (var root in _view.Items)
        {
            ApplyItemZoom(root as TreeViewItem);
        }
    }

    private static void ApplyItemZoom(TreeViewItem? item)
    {
        if (item is null)
        {
            return;
        }

        // TODO(idezoom): 现存节点的 FluentIcon 宽高在构造时按系数烤定，这里只回排行高与字号；
        // 若实测要求缩放后旧节点图标同步变大，需先补 100% 基线图标尺寸依据，再按系数回改图标宽高。
        item.MinHeight = UiScale.Apply(BaseRowHeight, ZoomPercent);
        if (item.Header is Panel header)
        {
            foreach (var child in header.Children)
            {
                if (child is TextBlock block)
                {
                    var baseSize = block.Tag as string == "tree-count" ? 11.0 : 13.0;
                    block.FontSize = UiScale.Apply(baseSize, ZoomPercent);
                }
            }
        }

        foreach (var nested in item.Items)
        {
            ApplyItemZoom(nested as TreeViewItem);
        }
    }

    /// <summary>已经加载出来的对象节点，全局搜索按这批建索引（未展开的层不在内）。</summary>
    public IEnumerable<ObjectRef> LoadedObjects()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in _view.Items)
        {
            if (item is not TreeViewItem node)
            {
                continue;
            }

            foreach (var reference in Walk(node))
            {
                if (seen.Add(Key(reference)))
                {
                    yield return reference;
                }
            }
        }

        // 容器展开时已经抓过清单：分组尚未展开的对象也进候选，避免为了搜索再打一轮目录查询。
        foreach (var (container, objects) in _containerObjectCache)
        {
            foreach (var item in objects)
            {
                var reference = new ObjectRef(container, item.Name, item.Kind);
                if (seen.Add(Key(reference)))
                {
                    yield return reference;
                }
            }
        }

        static string Key(ObjectRef reference) =>
            reference.Container + "\0" + reference.Kind + "\0" + reference.Name;
    }

    /// <summary>第一个可见容器，图表按它取表。</summary>
    public string CurrentContainer { get; private set; } = "public";

    /// <summary>被隐藏的模式，按连接名持久化在设置里。</summary>
    private IReadOnlyList<string> _hidden = Array.Empty<string>();

    private Action<IReadOnlyList<string>>? _hiddenChanged;

    /// <summary>最近一次过滤命中的对象 / 容器节点数；过滤框据此回读命中数。</summary>
    public int FilterHitCount { get; private set; }

    /// <summary>按名称过滤可见性：命中节点自动展开，被挡掉的容器留空但不报错。</summary>
    public int ApplyFilter(string? text)
    {
        var token = (text ?? string.Empty).Trim();
        FilterHitCount = 0;
        foreach (var item in _view.Items)
        {
            if (item is TreeViewItem root)
            {
                Visible(root, isRoot: true);
            }
        }

        return FilterHitCount;

        bool Visible(TreeViewItem node, bool isRoot)
        {
            var selfMatch = token.Length == 0
                            || (Labels.TryGetValue(node, out var label)
                                && NameMatcher.Matches(label, token));
            var childMatch = false;
            foreach (var child in node.Items)
            {
                if (child is TreeViewItem nested && Visible(nested, isRoot: false))
                {
                    childMatch = true;
                }
            }

            var visible = isRoot || selfMatch || childMatch;
            node.IsVisible = visible;
            if (token.Length > 0 && selfMatch && !isRoot)
            {
                FilterHitCount++;
            }

            // 只展开容器与分组：展开对象节点会去拉列，搜索时不该顺手打一堆结构查询
            if (token.Length > 0 && !isRoot && (selfMatch || childMatch) && node.Tag is not ObjectRef)
            {
                node.IsExpanded = true;
            }

            return visible;
        }
    }

    /// <summary>停用 / 恢复数据源行的灰显：配置保留，只是节点变灰、状态点置灰。</summary>
    public void SetRowGrayed(string connectionName, bool grayed)
    {
        if (!_connectionRows.TryGetValue(connectionName, out var row))
        {
            return;
        }

        row.Label.Foreground = grayed ? Palette.Faint : Palette.Muted;
        row.Dot.Background = grayed ? Palette.Faint : Palette.Faint;
        ToolTip.SetTip(row.Node, connectionName + (grayed ? " · 已停用" : string.Empty));
    }

    /// <summary>树重建后按停用名单重新灰显对应数据源行。</summary>
    public void ApplyDeactivatedStates(IEnumerable<string> deactivated)
    {
        foreach (var name in deactivated)
        {
            SetRowGrayed(name, true);
        }
    }

    /// <summary>节点的显示名，过滤时按它匹配。</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TreeViewItem, string> Labels = new();

    private sealed record ConnectionRow(TreeViewItem Node, Border Dot, TextBlock Label);
}
