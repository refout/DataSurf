using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Abstractions;
using DataSurf.Core.Results;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema;
/// <summary>树节点上挂的对象身份，右侧详情面板和“给这张表生成查询”都靠它。</summary>
internal sealed record ObjectRef(string Container, string Name, string Kind);

/// <summary>树里的 schema 节点；选中它时切换会话的当前 schema，而不是当普通文件夹。</summary>
internal sealed record SchemaRef(string Name);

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
/// 连上就全量拉一遍的做法在几千张表的库上会直接卡住。
/// </summary>
internal sealed class SchemaTree
{
    private readonly TreeView _view = new()
    {
        Background = Palette.Surface
    };

    private readonly Action<string> _report;
    private readonly Action<string, string> _openTable;
    private readonly Action<ObjectRef> _openDefinition;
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
    private readonly Dictionary<string, ConnectionRow> _connectionRows = new(StringComparer.OrdinalIgnoreCase);
    private IDbSession? _session;

    public SchemaTree(
        Action<string> report,
        Action<string, string> openTable,
        Action<ObjectRef> openDefinition,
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
        Action<string>? openDdlInConsole = null)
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

        // 双击挂在树这一层而不是每个节点上：TreeView 自己会吃掉节点上的按下事件，
        // 逐节点订阅时灵时不灵；挂在这里从事件源往上找节点，稳定得多。
        _view.AddHandler(InputElement.DoubleTappedEvent, OnTreeDoubleTapped, RoutingStrategies.Bubble);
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

    /// <summary>全部折叠到连接层，对应 DataGrip 工具栏的折叠按钮。</summary>
    public void CollapseAll()
    {
        foreach (var item in _view.Items.OfType<TreeViewItem>())
        {
            item.IsExpanded = false;
        }
    }

    private void OnTreeKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _typeSearch.Length > 0)
        {
            _typeSearch = string.Empty;
            _typeSearchReset.Stop();
            _report(string.Empty);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Back && _typeSearch.Length > 0)
        {
            _typeSearch = _typeSearch[..^1];
            _typeSearchReset.Stop();
            if (_typeSearch.Length == 0)
            {
                _report(string.Empty);
            }
            else
            {
                _typeSearchReset.Start();
                TypeSearchSelect();
            }

            e.Handled = true;
            return;
        }

        if ((e.KeyModifiers & ~KeyModifiers.Shift) != 0)
        {
            return;
        }

        var ch = KeyChar(e.Key);
        if (ch == '\0')
        {
            return;
        }

        _typeSearch += ch;
        _typeSearchReset.Stop();
        _typeSearchReset.Start();
        TypeSearchSelect();
        e.Handled = true;
    }

    private static char KeyChar(Key key) => key switch
    {
        >= Key.A and <= Key.Z => (char)('a' + (key - Key.A)),
        >= Key.D0 and <= Key.D9 => (char)('0' + (key - Key.D0)),
        >= Key.NumPad0 and <= Key.NumPad9 => (char)('0' + (key - Key.NumPad0)),
        Key.OemMinus => '-',
        Key.OemPeriod => '.',
        Key.Space => ' ',
        _ => '\0'
    };

    private void TypeSearchSelect()
    {
        var token = _typeSearch.Trim();
        if (token.Length == 0)
        {
            return;
        }

        var hit = FindFirst(_view.Items, token);
        if (hit is null)
        {
            _report("搜索：" + token + "（无匹配）");
            return;
        }

        hit.IsSelected = true;
        hit.BringIntoView();
        _report("搜索：" + token);
    }

    private TreeViewItem? FindFirst(IEnumerable<object?> items, string token)
    {
        foreach (var entry in items)
        {
            if (entry is not TreeViewItem node)
            {
                continue;
            }

            if (Labels.TryGetValue(node, out var label)
                && label.Contains(token, StringComparison.OrdinalIgnoreCase))
            {
                return node;
            }

            if (node.Items.Count == 0)
            {
                continue;
            }

            var nested = FindFirst(node.Items.Cast<object?>(), token);
            if (nested is not null)
            {
                node.IsExpanded = true;
                return nested;
            }
        }

        return null;
    }

    private void OnTreePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(_view).Properties.IsRightButtonPressed
            || e.Source is not Control source)
        {
            return;
        }

        _rightPressedItem = source.FindAncestorOfType<TreeViewItem>(includeSelf: true);
    }

    private void OnTreePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton != MouseButton.Right || _rightPressedItem is not { } item)
        {
            return;
        }

        _rightPressedItem = null;
        if (item.ContextMenu is not { } menu)
        {
            return;
        }

        // 两个坑叠在一起：一是在 PointerReleased 的调用栈里 Open，菜单会被同一次右键释放
        // 当成“点到外面”立刻关掉；二是按 TreeViewItem 定位会被树里的负边距带偏，
        // 菜单开到屏幕外。排到本次输入处理之后再开，并固定按鼠标位置展开。
        item.IsSelected = true;
        e.Handled = true;
        Dispatcher.UIThread.Post(
            () =>
            {
                menu.Placement = PlacementMode.Pointer;
                menu.Open(item);
            },
            DispatcherPriority.Background);
    }

    private void OnTreeContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (e.Source is not Control source
            || source.FindAncestorOfType<TreeViewItem>(includeSelf: true) is not { } item
            || item.ContextMenu is not { } menu)
        {
            return;
        }

        item.IsSelected = true;
        e.Handled = true;
        Dispatcher.UIThread.Post(
            () =>
            {
                menu.Placement = PlacementMode.Pointer;
                menu.Open(item);
            },
            DispatcherPriority.Background);
    }

    private void OnTreeDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is not Control source)
        {
            return;
        }

        var item = source.FindAncestorOfType<TreeViewItem>(includeSelf: true);
        if (item?.Tag is SavedConnection saved)
        {
            e.Handled = true;
            if (_connectSaved is not null)
            {
                _ = _connectSaved(saved, item);
            }

            return;
        }

        if (item?.Tag is not ObjectRef reference)
        {
            return;
        }

        if (!IsQueryable(reference.Kind))
        {
            if (reference.Kind.Equals("role", StringComparison.OrdinalIgnoreCase) && _manageRoles is not null)
            {
                e.Handled = true;
                _ = _manageRoles(_session!);
            }

            return;
        }

        e.Handled = true;
        _openTable(reference.Container, reference.Name);
    }

    /// <summary>只有表和视图能当数据看；序列、函数这些只提供定义。</summary>
    private static bool IsQueryable(string kind) =>
        kind.Equals("table", StringComparison.OrdinalIgnoreCase)
        || kind.Equals("view", StringComparison.OrdinalIgnoreCase);

    public TreeView View => _view;

    /// <summary>已经加载出来的对象节点，全局搜索按这批建索引（未展开的层不在内）。</summary>
    public IEnumerable<ObjectRef> LoadedObjects()
    {
        foreach (var item in _view.Items)
        {
            if (item is not TreeViewItem node)
            {
                continue;
            }

            foreach (var reference in Walk(node))
            {
                yield return reference;
            }
        }
    }

    private static IEnumerable<ObjectRef> Walk(TreeViewItem node)
    {
        if (node.Tag is ObjectRef reference)
        {
            yield return reference;
        }

        foreach (var child in node.Items)
        {
            if (child is not TreeViewItem nested)
            {
                continue;
            }

            foreach (var found in Walk(nested))
            {
                yield return found;
            }
        }
    }

    /// <summary>展开到某个对象并选中它；智能体要求聚焦时走这里。</summary>
    internal async Task<bool> RevealAsync(string schema, string table)
    {
        TreeViewItem? containerNode = null;
        foreach (var root in _view.Items)
        {
            if (root is TreeViewItem parent)
            {
                containerNode = FindContainer(parent, 0);
                if (containerNode is not null)
                {
                    break;
                }
            }
        }

        TreeViewItem? FindContainer(TreeViewItem node, int depth)
        {
            if (depth > 3)
            {
                return null;
            }

            foreach (var child in node.Items)
            {
                if (child is not TreeViewItem candidate)
                {
                    continue;
                }

                if (Labels.TryGetValue(candidate, out var label)
                    && label.Equals(schema, StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }

                if (FindContainer(candidate, depth + 1) is { } nested)
                {
                    return nested;
                }
            }

            return null;
        }

        if (containerNode is null)
        {
            return false;
        }

        containerNode.IsExpanded = true;
        for (var attempt = 0; attempt < 25; attempt++)
        {
            if (Find(containerNode, table, new List<TreeViewItem>()) is { } path)
            {
                foreach (var ancestor in path)
                {
                    ancestor.IsExpanded = true;
                }

                path[^1].IsSelected = true;
                path[^1].BringIntoView();
                return true;
            }

            await Task.Delay(120);
        }

        return false;

        // 把命中节点的祖先链一起带出来，逐层展开才看得见
        static List<TreeViewItem>? Find(TreeViewItem node, string name, List<TreeViewItem> trail)
        {
            foreach (var child in node.Items)
            {
                if (child is not TreeViewItem candidate)
                {
                    continue;
                }

                if (candidate.Tag is ObjectRef reference
                    && reference.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    return new List<TreeViewItem>(trail) { candidate };
                }

                trail.Add(candidate);
                if (Find(candidate, name, trail) is { } nested)
                {
                    return nested;
                }

                trail.RemoveAt(trail.Count - 1);
            }

            return null;
        }
    }

    /// <summary>显示全部模式用的入口；隐藏集合为空时等价于刷新。</summary>
    internal void ClearHiddenForTest() => _hiddenChanged?.Invoke(Array.Empty<string>());

    /// <summary>自检用：找到第一个挂对象身份的节点。</summary>
    internal TreeViewItem? FindFirstObjectNode()
    {
        foreach (var item in _view.Items)
        {
            if (item is TreeViewItem node && Find(node) is { } found)
            {
                return found;
            }
        }

        return null;

        static TreeViewItem? Find(TreeViewItem node)
        {
            if (node.Tag is ObjectRef)
            {
                return node;
            }

            foreach (var child in node.Items)
            {
                if (child is TreeViewItem nested && Find(nested) is { } found)
                {
                    return found;
                }
            }

            return null;
        }
    }

    /// <summary>全展开会触发各层的按需加载，收起只改可见状态，不丢已加载的节点。</summary>
    public void SetExpanded(bool expand)
    {
        foreach (var item in _view.Items)
        {
            if (item is TreeViewItem node)
            {
                Walk(node);
            }
        }

        void Walk(TreeViewItem node)
        {
            node.IsExpanded = expand;
            foreach (var child in node.Items)
            {
                if (child is TreeViewItem nested)
                {
                    Walk(nested);
                }
            }
        }
    }

    /// <summary>第一个可见容器，图表按它取表。</summary>
    public string CurrentContainer { get; private set; } = "public";

    /// <summary>被隐藏的模式，按连接名持久化在设置里。</summary>
    private IReadOnlyList<string> _hidden = Array.Empty<string>();

    private Action<IReadOnlyList<string>>? _hiddenChanged;

    public async Task LoadAsync(
        IDbSession session,
        string title,
        IReadOnlyList<SavedConnection>? saved = null,
        IReadOnlyList<string>? hidden = null,
        Action<IReadOnlyList<string>>? hiddenChanged = null)
    {
        _session = session;
        _hidden = hidden ?? Array.Empty<string>();
        _hiddenChanged = hiddenChanged;
        _view.Items.Clear();
        _connectionRows.Clear();

        // DataGrip 把每个数据源都留在树里：连上的那一条展开，其余仍然平铺在下面。
        TreeViewItem? root = null;
        foreach (var connection in (saved ?? Array.Empty<SavedConnection>())
                     .OrderBy(static c => c.Name, StringComparer.OrdinalIgnoreCase))
        {
            var active = connection.Name.Equals(title, StringComparison.OrdinalIgnoreCase);
            var node = CreateSavedNode(connection, connectOnExpand: !active);
            if (active)
            {
                node.Items.Clear();
                node.Items.Add(Node("载入中…", Palette.Faint));
                root = node;
            }

            _view.Items.Add(node);
        }

        if (root is null)
        {
            root = Node(title, Palette.Text, "database", bold: true, glyph: ProviderBrand.View(session.Descriptor.Id, 16));
            _view.Items.Add(root);
        }

        SetConnectionState(title, TreeConnectionState.Connected);
        await LoadContainersAsync(session, root, () => LoadAsync(session, title, saved, hidden, hiddenChanged));
    }

    /// <summary>展开另一条已经连上的连接：只填这一棵子树，不动其它连接。</summary>
    public async Task LoadConnectionAsync(
        IDbSession session,
        TreeViewItem root,
        IReadOnlyList<string>? hidden = null,
        Action<IReadOnlyList<string>>? hiddenChanged = null)
    {
        _hidden = hidden ?? Array.Empty<string>();
        _hiddenChanged = hiddenChanged;
        await LoadContainersAsync(session, root, () => LoadConnectionAsync(session, root, hidden, hiddenChanged));
    }

    private async Task LoadContainersAsync(IDbSession session, TreeViewItem root, Func<Task> retry)
    {
        root.Items.Clear();
        root.Items.Add(Node("载入中…", Palette.Faint));

        IReadOnlyList<ContainerInfo> containers;
        try
        {
            containers = await session.GetContainersAsync(CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            _report("读取容器失败：" + ex.Message);
            root.Items.Clear();
            root.Items.Add(FailureNode(root, "读取失败：" + ex.Message, retry));
            root.IsExpanded = true;
            return;
        }

        root.Items.Clear();

        if (containers.Count == 0)
        {
            root.Items.Add(Node("（无容器）", Palette.Muted));
            root.IsExpanded = true;
            return;
        }

        var visible = containers
            .Where(static c => !c.Name.StartsWith("pg_toast", StringComparison.OrdinalIgnoreCase))
            .Where(c => !_hidden.Contains(c.Name, StringComparer.OrdinalIgnoreCase))
            .OrderByDescending(static c => c.Name.Equals("public", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (visible.Length == 0)
        {
            root.Items.Add(Node("（模式都被隐藏了，右键任一根节点可恢复）", Palette.Muted));
            root.IsExpanded = true;
            return;
        }

        CurrentContainer = visible[0].Name;
        var parent = root;

        // DataGrip 是 连接 → 数据库 → schema；PostgreSQL 连接固定在当前库上，这里把库这一层补出来。
        var database = _databaseName?.Invoke();
        if (session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(database))
        {
            var databaseNode = Node(database, Palette.Text, "database", count: visible.Length.ToString(),
                tip: "数据库 " + database + " · " + visible.Length + " 个 schema");
            databaseNode.ContextMenu = BuildDatabaseMenu(database);
            databaseNode.IsExpanded = true;
            root.Items.Add(databaseNode);
            parent = databaseNode;
        }

        foreach (var container in visible)
        {
            var containerNode = Node(container.Name, Palette.Text, "folder",
                tip: "schema " + container.Name + " · 单击设为当前 schema");
            containerNode.Tag = new SchemaRef(container.Name);
            containerNode.ContextMenu = BuildContainerMenu(container, session);
            // 先挂占位，模板才会给 schema 画出展开三角；展开时再换成真实对象组。
            containerNode.Items.Add(Node("载入中…", Palette.Faint));
            parent.Items.Add(containerNode);

            var loaded = false;
            containerNode.Expanded += async (_, _) =>
            {
                if (loaded)
                {
                    return;
                }

                loaded = true;
                containerNode.Items.Clear();
                await SafeLoadObjectsAsync(session, container, containerNode);
            };
        }

        if (session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase)
            && _manageRoles is not null)
        {
            var roleNode = Node("角色", Palette.Text, "role", tip: "登录角色和用户 · 展开读取 pg_roles");
            roleNode.ContextMenu = BuildRoleGroupMenu(session);
            roleNode.Items.Add(Node("载入中…", Palette.Faint));
            var rolesLoaded = false;
            roleNode.Expanded += async (_, _) =>
            {
                if (rolesLoaded)
                {
                    return;
                }

                rolesLoaded = true;
                roleNode.Items.Clear();
                await LoadRolesAsync(session, roleNode);
            };
            parent.Items.Add(roleNode);
        }

        // 默认展开唯一容器，省一次点击
        if (visible.Length == 1)
        {
            var only = (TreeViewItem)parent.Items[0]!;
            only.IsExpanded = true;
        }

        root.IsExpanded = true;
    }

    private ContextMenu BuildRoleGroupMenu(IDbSession session)
    {
        var menu = new ContextMenu();
        var manage = new MenuItem { Header = "管理角色和用户…", Icon = Icons.View("role", 14, Palette.Muted) };
        manage.Click += async (_, _) => await _manageRoles!(session);
        menu.Items.Add(manage);
        var refresh = new MenuItem { Header = "刷新", Icon = Icons.View("refresh", 14, Palette.Muted) };
        refresh.Click += async (_, _) =>
        {
            if (_reload is not null)
            {
                await _reload();
            }
        };
        menu.Items.Add(refresh);
        return menu;
    }

    private async Task LoadRolesAsync(IDbSession session, TreeViewItem roleNode)
    {
        try
        {
            var result = await session.ExecuteAsync(
                "select rolname, rolcanlogin from pg_roles order by rolname",
                CancellationToken.None);
            foreach (var row in result.Rows)
            {
                var name = Convert.ToString(row[0]) ?? string.Empty;
                if (name.Length == 0)
                {
                    continue;
                }

                var login = Convert.ToBoolean(row[1]);
                var node = Node(name, login ? Palette.Text : Palette.Muted, "role",
                    tip: (login ? "登录角色" : "组角色") + " " + name);
                node.Tag = new ObjectRef(string.Empty, name, "role");
                var menu = new ContextMenu();
                var manage = new MenuItem { Header = "修改角色…", Icon = Icons.View("role", 14, Palette.Muted) };
                manage.Click += async (_, _) => await _manageRoles!(session);
                menu.Items.Add(manage);
                var copy = new MenuItem { Header = "复制名称" };
                copy.Click += async (_, _) =>
                {
                    var ok = await ClipboardText.SetAsync(_view, name);
                    _report(ok ? "已复制 " + name : "复制失败：剪贴板不可用");
                };
                menu.Items.Add(copy);
                node.ContextMenu = menu;
                roleNode.Items.Add(node);
            }

            if (roleNode.Items.Count == 0)
            {
                roleNode.Items.Add(Node("（没有角色）", Palette.Muted));
            }
        }
        catch (ProviderException ex)
        {
            roleNode.Items.Add(Node("读取失败：" + ex.Message, Palette.Error));
        }
    }

    private ContextMenu BuildDatabaseMenu(string database)
    {
        var menu = new ContextMenu();
        var refresh = new MenuItem { Header = "刷新", Icon = Icons.View("refresh", 14, Palette.Muted) };
        refresh.Click += async (_, _) =>
        {
            if (_reload is not null)
            {
                await _reload();
            }
        };
        menu.Items.Add(refresh);

        var create = new MenuItem { Header = "新建", Icon = Icons.View("plus", 14, Palette.Muted) };
        if (_newTable is not null)
        {
            var table = new MenuItem { Header = "表…", Icon = Icons.View("table", 14, Palette.Muted) };
            table.Click += async (_, _) => await _newTable(string.Empty);
            create.Items.Add(table);
        }

        if (_newDatabase is not null)
        {
            var newDatabaseItem = new MenuItem { Header = "数据库…", Icon = Icons.View("database", 14, Palette.Muted) };
            newDatabaseItem.Click += async (_, _) => await _newDatabase();
            create.Items.Add(newDatabaseItem);
        }

        if (_newSchema is not null)
        {
            var newSchemaItem = new MenuItem { Header = "模式…", Icon = Icons.View("folder", 14, Palette.Muted) };
            newSchemaItem.Click += async (_, _) => await _newSchema();
            create.Items.Add(newSchemaItem);
        }

        if (_newSequence is not null)
        {
            var newSequenceItem = new MenuItem { Header = "序列…", Icon = Icons.View("sequence", 14, Palette.Muted) };
            newSequenceItem.Click += async (_, _) => await _newSequence(string.Empty);
            create.Items.Add(newSequenceItem);
        }

        if (_newRoutine is not null)
        {
            var functionItem = new MenuItem { Header = "函数…", Icon = Icons.View("function", 14, Palette.Muted) };
            functionItem.Click += async (_, _) => await _newRoutine(string.Empty, false);
            var procedureItem = new MenuItem { Header = "过程…", Icon = Icons.View("function", 14, Palette.Muted) };
            procedureItem.Click += async (_, _) => await _newRoutine(string.Empty, true);
            create.Items.Add(functionItem);
            create.Items.Add(procedureItem);
        }

        if (_newType is not null)
        {
            var typeItem = new MenuItem { Header = "类型…", Icon = Icons.View("tag", 14, Palette.Muted) };
            typeItem.Click += async (_, _) => await _newType(string.Empty, "type");
            var domainItem = new MenuItem { Header = "域…", Icon = Icons.View("tag", 14, Palette.Muted) };
            domainItem.Click += async (_, _) => await _newType(string.Empty, "domain");
            create.Items.Add(typeItem);
            create.Items.Add(domainItem);
        }

        if (create.Items.Count > 0)
        {
            menu.Items.Add(create);
        }

        if (_modifyDatabase is not null)
        {
            var modify = new MenuItem { Header = "修改数据库…", Icon = Icons.View("settings", 14, Palette.Muted) };
            modify.Click += async (_, _) => await _modifyDatabase();
            menu.Items.Add(modify);
        }

        var clipboard = new MenuItem { Header = "复制/粘贴", Icon = Icons.View("file-text", 14, Palette.Muted) };
        var copy = new MenuItem { Header = "复制名称" };
        copy.Click += async (_, _) =>
        {
            var ok = await ClipboardText.SetAsync(_view, database);
            _report(ok ? "已复制 " + database : "复制失败：剪贴板不可用");
        };
        clipboard.Items.Add(copy);
        menu.Items.Add(clipboard);
        return menu;
    }

    /// <summary>未连接时直接把已保存的连接平铺出来：双击或右键“连接”即可打开。</summary>
    public void ShowSavedConnections(IReadOnlyList<SavedConnection> saved)
    {
        _session = null;
        _view.Items.Clear();
        _connectionRows.Clear();
        if (saved.Count == 0)
        {
            _view.Items.Add(FlatNode("数据库", Palette.Text, "database", bold: true));
            _view.Items.Add(FlatNode("没有已保存的连接，点上方“连接”新建", Palette.Muted));
            return;
        }

        foreach (var connection in saved.OrderBy(static c => c.Name, StringComparer.OrdinalIgnoreCase))
        {
            _view.Items.Add(CreateSavedNode(connection, connectOnExpand: true));
        }
    }

    /// <summary>
    /// 一条已保存的连接。没有子节点时模板不给展开三角，所以挂一个占位子节点；
    /// 展开即按保存的配置连接。当前已连上的那一条不挂占位，由 LoadAsync 填结构。
    /// </summary>
    private TreeViewItem CreateSavedNode(SavedConnection connection, bool connectOnExpand)
    {
        var node = Node(
            connection.Name,
            Palette.Muted,
            null,
            glyph: ProviderBrand.View(connection.ProviderId, 16));
        node.Tag = connection;
        node.ContextMenu = BuildSavedMenu(connection);

        if (node.Header is StackPanel header)
        {
            var dot = new Border
            {
                Width = 7,
                Height = 7,
                CornerRadius = new Avalonia.CornerRadius(4),
                Background = Palette.Faint,
                BorderBrush = Palette.Surface,
                BorderThickness = new Avalonia.Thickness(1),
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom,
                Margin = new Avalonia.Thickness(0, 0, -1, -1),
            };

            // DataGrip 的状态点是压在数据源图标右下角的小圆点，不额外占一列。
            if (header.Children.Count > 0)
            {
                var glyph = header.Children[0];
                header.Children.RemoveAt(0);
                var badge = new Panel
                {
                    Width = 16,
                    Height = 16,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    Children = { glyph, dot },
                };
                header.Children.Insert(0, badge);
            }
            else
            {
                header.Children.Insert(0, dot);
            }

            if (header.Children.OfType<TextBlock>().FirstOrDefault() is { } label)
            {
                _connectionRows[connection.Name] = new ConnectionRow(node, dot, label);
            }
        }

        SetConnectionState(connection.Name, TreeConnectionState.Idle);

        if (!connectOnExpand)
        {
            return node;
        }

        node.Items.Add(Node("正在连接…", Palette.Muted));
        var connecting = false;
        node.Expanded += async (_, _) =>
        {
            if (connecting)
            {
                return;
            }

            connecting = true;
            SetConnectionState(connection.Name, TreeConnectionState.Connecting);
            if (_connectSaved is not null)
            {
                await _connectSaved(connection, node);
            }
        };

        return node;
    }

    /// <summary>连接状态点：绿=已连接，黄=连接中，红=失败，灰=未连接。</summary>
    public void SetConnectionState(string name, TreeConnectionState state)
    {
        if (!_connectionRows.TryGetValue(name, out var row))
        {
            return;
        }

        var (brush, tip) = state switch
        {
            TreeConnectionState.Connected => (Palette.Success, "已连接"),
            TreeConnectionState.Connecting => (Palette.Warning, "正在连接"),
            TreeConnectionState.Failed => (Palette.Error, "连接失败"),
            _ => (Palette.Faint, "未连接"),
        };

        row.Dot.Background = brush;
        row.Label.Foreground = state == TreeConnectionState.Idle ? Palette.Muted : Palette.Text;
        ToolTip.SetTip(row.Dot, tip);
        ToolTip.SetTip(row.Node, name + " · " + tip);
    }

    /// <summary>自检用：按名字找根层的已保存连接节点。</summary>
    internal TreeViewItem? SavedNodeForTest(string name) =>
        _view.Items.OfType<TreeViewItem>().FirstOrDefault(
            node => node.Tag is SavedConnection saved
                    && saved.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private ContextMenu BuildSavedMenu(SavedConnection connection)
    {
        var menu = new ContextMenu();

        var connect = new MenuItem { Header = "连接", Icon = Icons.View("plug", 14, Palette.Muted) };
        connect.Click += async (_, _) =>
        {
            if (_connectSaved is not null)
            {
                await _connectSaved(connection, null);
            }
        };
        menu.Items.Add(connect);

        if (_editConnection is not null)
        {
            var edit = new MenuItem { Header = "编辑连接…", Icon = Icons.View("settings", 14, Palette.Muted) };
            edit.Click += async (_, _) => await _editConnection(connection);
            menu.Items.Add(edit);
        }

        if (_newDatabase is not null)
        {
            var newDatabase = new MenuItem { Header = "新建数据库…", Icon = Icons.View("database", 14, Palette.Muted) };
            newDatabase.Click += async (_, _) => await _newDatabase();
            menu.Items.Add(newDatabase);
        }

        var refresh = new MenuItem { Header = "刷新", Icon = Icons.View("refresh", 14, Palette.Muted) };
        refresh.Click += async (_, _) =>
        {
            if (_reload is not null)
            {
                await _reload();
            }
        };
        menu.Items.Add(refresh);

        menu.Items.Add(new Separator());

        if (_chooseSchemas is not null)
        {
            var contentLevel = new MenuItem { Header = "内容级别", Icon = Icons.View("folder", 14, Palette.Muted) };
            var schemas = new MenuItem { Header = "选择显示的 schema…" };
            schemas.Click += async (_, _) => await _chooseSchemas(connection);
            contentLevel.Items.Add(schemas);
            menu.Items.Add(contentLevel);
        }

        var clipboard = new MenuItem { Header = "复制/粘贴", Icon = Icons.View("file-text", 14, Palette.Muted) };
        var copy = new MenuItem { Header = "复制名称" };
        copy.Click += async (_, _) =>
        {
            var ok = await ClipboardText.SetAsync(_view, connection.Name);
            _report(ok ? "已复制 " + connection.Name : "复制失败：剪贴板不可用");
        };
        clipboard.Items.Add(copy);
        menu.Items.Add(clipboard);

        menu.Items.Add(new Separator());

        var disconnect = new MenuItem { Header = "断开连接", Icon = Icons.View("unplug", 14, Palette.Muted) };
        disconnect.Click += async (_, _) =>
        {
            if (_disconnect is not null)
            {
                await _disconnect();
            }
        };
        menu.Items.Add(disconnect);

        return menu;
    }

    /// <summary>展开是 async void，异常必须就地收住；否则断线时整个进程会退出。</summary>
    private async Task SafeLoadObjectsAsync(IDbSession session, ContainerInfo container, TreeViewItem parent)
    {
        try
        {
            await LoadObjectsAsync(session, container, parent);
        }
        catch (Exception ex)
        {
            parent.Items.Add(FailureNode(
                parent,
                Describe(ex),
                () => SafeLoadObjectsAsync(session, container, parent)));
        }
    }

    private async Task SafeLoadObjectChildrenAsync(
        IDbSession session,
        ContainerInfo container,
        DbObject item,
        TreeViewItem objectNode)
    {
        try
        {
            await LoadObjectChildrenAsync(session, container, item, objectNode);
        }
        catch (Exception ex)
        {
            objectNode.Items.Clear();
            objectNode.Items.Add(FailureNode(
                objectNode,
                Describe(ex),
                () => SafeLoadObjectChildrenAsync(session, container, item, objectNode)));
        }
    }

    private static string Describe(Exception exception) =>
        "读取失败：" + (exception switch
        {
            ProviderException provider => provider.Message,
            InvalidOperationException or ObjectDisposedException => "连接已断开，检查网络或服务器是否仍在运行",
            _ => exception.Message
        });

    private async Task LoadObjectsAsync(IDbSession session, ContainerInfo container, TreeViewItem parent)
    {
        IReadOnlyList<DbObject> objects;
        try
        {
            objects = await session.GetObjectsAsync(container.Name, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            parent.Items.Add(FailureNode(parent, "读取失败：" + ex.Message, () => SafeLoadObjectsAsync(session, container, parent)));
            return;
        }

        foreach (var group in objects
                     .GroupBy(static o => o.Kind)
                     .OrderBy(static g => GroupRank(g.Key))
                     .ThenBy(static g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            var groupNode = Node(GroupLabel(group.Key), Palette.Muted, GroupIcon(group.Key), count: group.Count().ToString(),
                tip: GroupLabel(group.Key) + " · " + group.Count() + " 项");
            parent.Items.Add(groupNode);

            foreach (var item in group.OrderBy(static o => o.Name))
            {
                var objectNode = Node(item.Name, Palette.Text, ObjectIcon(item.Kind),
                    tip: GroupLabel(item.Kind) + " " + item.Name + " · " + container.Name);
                var reference = new ObjectRef(container.Name, item.Name, item.Kind);
                objectNode.Tag = reference;
                objectNode.ContextMenu = BuildObjectMenu(reference, session);

                // 序列和函数没有列可展开，直接在节点上留空，不给三角
                if (!IsQueryable(item.Kind))
                {
                    groupNode.Items.Add(objectNode);
                    continue;
                }

                // 展开时先给个占位，保证三角能点开，再异步换成真实内容
                objectNode.Items.Add(Node("载入中…", Palette.Faint));
                var columnsLoaded = false;
                objectNode.Expanded += async (_, _) =>
                {
                    if (columnsLoaded)
                    {
                        return;
                    }

                    columnsLoaded = true;
                    await SafeLoadObjectChildrenAsync(session, container, item, objectNode);
                };

                groupNode.Items.Add(objectNode);
            }
        }
    }

    /// <summary>
    /// 表展开后的层级：列 / 主键 / 外键，和 DataGrip 的分类一致。
    /// 视图只有列。取不到外键就当没有，不因此把整棵子树变成“读取失败”。
    /// </summary>
    private async Task LoadObjectChildrenAsync(
        IDbSession session,
        ContainerInfo container,
        DbObject item,
        TreeViewItem objectNode)
    {
        IReadOnlyList<ColumnInfo> columns;
        try
        {
            columns = await session.GetColumnsAsync(container.Name, item.Name, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            objectNode.Items.Clear();
            objectNode.Items.Add(FailureNode(
                objectNode,
                "读取失败：" + ex.Message,
                () => SafeLoadObjectChildrenAsync(session, container, item, objectNode)));
            return;
        }

        objectNode.Items.Clear();

        var columnsGroup = Node("列", Palette.Muted, "column", count: columns.Count.ToString());
        foreach (var column in columns)
        {
            var label = column.Name + "  " + column.TypeName
                        + (column.IsPrimaryKey ? "  PK" : string.Empty)
                        + (column.Nullable ? string.Empty : "  NOT NULL");
            var columnNode = Node(label, column.IsPrimaryKey ? Palette.TextStrong : Palette.Muted, "column",
                tip: "列 " + column.Name + " · " + column.TypeName
                     + (column.IsPrimaryKey ? " · 主键" : string.Empty)
                     + (column.Nullable ? string.Empty : " · 非空"));
            columnNode.ContextMenu = BuildColumnMenu(column.Name);
            columnsGroup.Items.Add(columnNode);
        }

        objectNode.Items.Add(columnsGroup);

        var keys = columns.Where(static c => c.IsPrimaryKey).ToArray();
        if (keys.Length > 0)
        {
            var keyGroup = Node("主键 (" + keys.Length + ")", Palette.Muted, "key");
            foreach (var key in keys)
            {
                keyGroup.Items.Add(Node(key.Name + "  " + key.TypeName, Palette.Muted, "column"));
            }

            objectNode.Items.Add(keyGroup);
        }

        IReadOnlyList<ForeignKeyInfo> foreignKeys;
        try
        {
            foreignKeys = await session.GetForeignKeysAsync(container.Name, item.Name, CancellationToken.None);
        }
        catch (ProviderException)
        {
            foreignKeys = Array.Empty<ForeignKeyInfo>();
        }

        if (foreignKeys.Count > 0)
        {
            var foreignGroup = Node("外键", Palette.Muted, "link", count: foreignKeys.Count.ToString());
            foreach (var key in foreignKeys)
            {
                foreignGroup.Items.Add(Node(
                    key.Column + " → " + key.RefTable + "." + key.RefColumn,
                    Palette.Muted,
                    "link"));
            }

            objectNode.Items.Add(foreignGroup);
        }

        IReadOnlyList<IndexInfo> indexes;
        try
        {
            indexes = await session.GetIndexesAsync(container.Name, item.Name, CancellationToken.None);
        }
        catch (ProviderException)
        {
            indexes = Array.Empty<IndexInfo>();
        }

        if (indexes.Count > 0)
        {
            var indexGroup = Node("索引", Palette.Muted, "index", count: indexes.Count.ToString());
            foreach (var index in indexes)
            {
                var label = index.Name + "  (" + string.Join(", ", index.Columns) + ")"
                            + (index.IsPrimary ? "  PK" : index.IsUnique ? "  UNIQUE" : string.Empty);
                indexGroup.Items.Add(Node(label, Palette.Muted, "index"));
            }

            objectNode.Items.Add(indexGroup);
        }
    }

    private ContextMenu BuildContainerMenu(ContainerInfo container, IDbSession session)
    {
        var menu = new ContextMenu();

        var query = new MenuItem { Header = "新建查询", Icon = Icons.View("plus", 14, Palette.Muted) };
        query.Click += (_, _) => _insertText?.Invoke("select * from \"" + container.Name + "\".\"\"");
        menu.Items.Add(query);

        if (_modifySchema is not null)
        {
            var modifySchema = new MenuItem { Header = "修改模式…", Icon = Icons.View("settings", 14, Palette.Muted) };
            modifySchema.Click += async (_, _) => await _modifySchema(session, container.Name);
            menu.Opening += (_, _) =>
            {
                modifySchema.IsEnabled = session is { ReadOnly: false }
                                         && session.Descriptor.Has(Capabilities.SchemaEdit);
            };
            menu.Items.Add(modifySchema);
        }

        if (_newTable is not null)
        {
            var table = new MenuItem { Header = "新建表…", Icon = Icons.View("table", 14, Palette.Muted) };
            table.Click += async (_, _) => await _newTable(container.Name);
            menu.Items.Add(table);
        }

        if (_newView is not null)
        {
            var view = new MenuItem { Header = "新建视图…", Icon = Icons.View("view", 14, Palette.Muted) };
            view.Click += async (_, _) => await _newView(container.Name);
            menu.Items.Add(view);
        }

        if (_newSequence is not null)
        {
            var sequence = new MenuItem { Header = "新建序列…", Icon = Icons.View("sequence", 14, Palette.Muted) };
            sequence.Click += async (_, _) => await _newSequence(container.Name);
            menu.Items.Add(sequence);
        }

        if (_newRoutine is not null)
        {
            var routine = new MenuItem { Header = "新建例程", Icon = Icons.View("function", 14, Palette.Muted) };
            var function = new MenuItem { Header = "函数…" };
            function.Click += async (_, _) => await _newRoutine(container.Name, false);
            var procedure = new MenuItem { Header = "过程…" };
            procedure.Click += async (_, _) => await _newRoutine(container.Name, true);
            routine.Items.Add(function);
            routine.Items.Add(procedure);
            menu.Items.Add(routine);
        }

        if (_newTrigger is not null)
        {
            var trigger = new MenuItem { Header = "新建触发器…", Icon = Icons.View("trigger", 14, Palette.Muted) };
            trigger.Click += async (_, _) => await _newTrigger(container.Name);
            menu.Items.Add(trigger);
        }

        if (_newType is not null)
        {
            var type = new MenuItem { Header = "新建类型…", Icon = Icons.View("type", 14, Palette.Muted) };
            type.Click += async (_, _) => await _newType(container.Name, "type");
            menu.Items.Add(type);
            var domain = new MenuItem { Header = "新建域…", Icon = Icons.View("domain", 14, Palette.Muted) };
            domain.Click += async (_, _) => await _newType(container.Name, "domain");
            menu.Items.Add(domain);
        }

        var refresh = new MenuItem { Header = "刷新", Icon = Icons.View("refresh", 14, Palette.Muted) };
        refresh.Click += async (_, _) =>
        {
            if (_reload is not null)
            {
                await _reload();
            }
        };
        menu.Items.Add(refresh);

        var statistics = new MenuItem { Header = "模型统计…", Icon = Icons.View("folder", 14, Palette.Muted) };
        statistics.Click += async (_, _) => await ShowModelStatistics(container, session);
        menu.Items.Add(statistics);

        menu.Items.Add(new Separator());

        var contentLevel = new MenuItem { Header = "内容级别", Icon = Icons.View("folder", 14, Palette.Muted) };
        var hide = new MenuItem { Header = "隐藏此模式" };
        hide.Click += (_, _) =>
        {
            if (_hiddenChanged is null)
            {
                return;
            }

            var next = _hidden.Append(container.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            _hiddenChanged(next);
        };
        contentLevel.Items.Add(hide);

        if (_hidden.Count > 0)
        {
            var show = new MenuItem { Header = "显示全部模式 (" + _hidden.Count + ")" };
            show.Click += (_, _) => _hiddenChanged?.Invoke(Array.Empty<string>());
            contentLevel.Items.Add(show);
        }

        menu.Items.Add(contentLevel);

        if (session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase)
            && (_renameContainer is not null || _dropContainer is not null))
        {
            var objectOps = new MenuItem { Header = "对象操作", Icon = Icons.View("settings", 14, Palette.Muted) };
            if (_renameContainer is not null)
            {
                var rename = new MenuItem { Header = "重命名模式…" };
                rename.Click += async (_, _) => await _renameContainer(session, container.Name);
                objectOps.Items.Add(rename);
            }

            if (_dropContainer is not null)
            {
                var drop = new MenuItem { Header = "删除模式…" };
                drop.Click += async (_, _) => await _dropContainer(session, container.Name);
                objectOps.Items.Add(drop);
            }

            menu.Opening += (_, _) =>
            {
                var canEdit = session is { ReadOnly: false } && session.Descriptor.Has(Capabilities.SchemaEdit);
                foreach (var item in objectOps.Items.OfType<MenuItem>())
                {
                    item.IsEnabled = canEdit;
                }
            };
            menu.Items.Add(objectOps);
        }

        var clipboard = new MenuItem { Header = "复制/粘贴", Icon = Icons.View("file-text", 14, Palette.Muted) };
        var copy = new MenuItem { Header = "复制名称" };
        copy.Click += async (_, _) =>
        {
            var ok = await ClipboardText.SetAsync(_view, container.Name);
            _report(ok ? "已复制 " + container.Name : "复制失败：剪贴板不可用");
        };
        clipboard.Items.Add(copy);
        menu.Items.Add(clipboard);

        return menu;
    }

    private ContextMenu BuildColumnMenu(string column)
    {
        var menu = new ContextMenu();

        var copy = new MenuItem { Header = "复制列名" };
        copy.Click += async (_, _) =>
        {
            var ok = await ClipboardText.SetAsync(_view, column);
            _report(ok ? "已复制 " + column : "复制失败：剪贴板不可用");
        };
        menu.Items.Add(copy);

        var insert = new MenuItem { Header = "插入到编辑器" };
        insert.Click += (_, _) => _insertText?.Invoke(column);
        menu.Items.Add(insert);

        var dialect = _session?.Dialect ?? SqlDialects.For("ansi");
        var copyQuoted = new MenuItem { Header = "复制带引号列名" };
        copyQuoted.Click += async (_, _) =>
        {
            var text = dialect.Quote(column);
            var ok = await ClipboardText.SetAsync(_view, text);
            _report(ok ? "已复制 " + text : "复制失败：剪贴板不可用");
        };
        menu.Items.Add(copyQuoted);

        return menu;
    }

    /// <summary>
    /// 表/视图右键。按 DataGrip 的分组来，不把十几个命令平铺成一列：
    /// 新建、修改表、复制/粘贴、编辑数据、刷新、重命名，后面才是文档、SQL 脚本、对象操作和导入导出。
    /// </summary>
    private ContextMenu BuildObjectMenu(ObjectRef reference, IDbSession session)
    {
        var menu = new ContextMenu();
        var canQuery = reference.Kind.Equals("table", StringComparison.OrdinalIgnoreCase)
                       || reference.Kind.Equals("view", StringComparison.OrdinalIgnoreCase);
        var isView = reference.Kind.Equals("view", StringComparison.OrdinalIgnoreCase);
        var isSequence = reference.Kind.Equals("sequence", StringComparison.OrdinalIgnoreCase);
        var isRoutine = reference.Kind.Equals("function", StringComparison.OrdinalIgnoreCase)
                        || reference.Kind.Equals("procedure", StringComparison.OrdinalIgnoreCase);
        var isTrigger = reference.Kind.Equals("trigger", StringComparison.OrdinalIgnoreCase);
        var isType = reference.Kind.Equals("type", StringComparison.OrdinalIgnoreCase)
                     || reference.Kind.Equals("domain", StringComparison.OrdinalIgnoreCase);

        var create = new MenuItem { Header = "新建", Icon = Icons.View("plus", 14, Palette.Muted) };
        var newQuery = new MenuItem { Header = "新建查询" };
        newQuery.Click += (_, _) => _insertText?.Invoke("select * from " + Qualified(reference.Container, reference.Name));
        create.Items.Add(newQuery);
        if (_newTable is not null && !isView)
        {
            var table = new MenuItem { Header = "表…", Icon = Icons.View("table", 14, Palette.Muted) };
            table.Click += async (_, _) => await _newTable(reference.Container);
            create.Items.Add(table);
        }

        if (_newView is not null && !isView)
        {
            var view = new MenuItem { Header = "视图…", Icon = Icons.View("view", 14, Palette.Muted) };
            view.Click += async (_, _) => await _newView(reference.Container);
            create.Items.Add(view);
        }

        menu.Items.Add(create);

        if (!isView && _editSchema is not null)
        {
            var editSchema = new MenuItem { Header = "修改表…", Icon = Icons.View("table", 14, Palette.Muted) };
            editSchema.Click += (_, _) => _editSchema(reference);
            menu.Opening += (_, _) =>
            {
                var canEdit = _session is { ReadOnly: false }
                              && _session.Descriptor.Has(Capabilities.SchemaEdit);
                editSchema.IsEnabled = canEdit;
            };
            menu.Items.Add(editSchema);
        }
        else if (isView && _modifyView is not null)
        {
            var modifyView = new MenuItem { Header = "修改视图…", Icon = Icons.View("view", 14, Palette.Muted) };
            modifyView.Click += async (_, _) => await _modifyView(session, reference);
            menu.Opening += (_, _) =>
            {
                modifyView.IsEnabled = session is { ReadOnly: false }
                                       && session.Descriptor.Has(Capabilities.SchemaEdit);
            };
            menu.Items.Add(modifyView);
        }
        else if (isSequence && _modifySequence is not null)
        {
            var modifySequence = new MenuItem { Header = "修改序列…", Icon = Icons.View("sequence", 14, Palette.Muted) };
            modifySequence.Click += async (_, _) => await _modifySequence(session, reference);
            menu.Opening += (_, _) =>
            {
                modifySequence.IsEnabled = session is { ReadOnly: false }
                                           && session.Descriptor.Has(Capabilities.SchemaEdit);
            };
            menu.Items.Add(modifySequence);
        }
        else if (isRoutine && _modifyRoutine is not null)
        {
            var isProcedure = reference.Kind.Equals("procedure", StringComparison.OrdinalIgnoreCase);
            var modifyRoutine = new MenuItem
            {
                Header = isProcedure ? "修改过程…" : "修改函数…",
                Icon = Icons.View("function", 14, Palette.Muted),
            };
            modifyRoutine.Click += async (_, _) => await _modifyRoutine(session, reference);
            menu.Opening += (_, _) =>
            {
                modifyRoutine.IsEnabled = session is { ReadOnly: false }
                                          && session.Descriptor.Has(Capabilities.SchemaEdit);
            };
            menu.Items.Add(modifyRoutine);
        }
        else if (isType && _modifyType is not null)
        {
            var modifyType = new MenuItem
            {
                Header = reference.Kind.Equals("domain", StringComparison.OrdinalIgnoreCase) ? "修改域…" : "修改类型…",
                Icon = Icons.View(reference.Kind.Equals("domain", StringComparison.OrdinalIgnoreCase) ? "domain" : "type", 14, Palette.Muted),
            };
            modifyType.Click += async (_, _) => await _modifyType(session, reference);
            menu.Opening += (_, _) =>
            {
                modifyType.IsEnabled = session is { ReadOnly: false }
                                       && session.Descriptor.Has(Capabilities.SchemaEdit);
            };
            menu.Items.Add(modifyType);

            if (_dropType is not null)
            {
                var dropType = new MenuItem { Header = "删除…", Icon = Icons.View("trash", 14, Palette.Muted) };
                dropType.Click += async (_, _) => await _dropType(session, reference);
                menu.Opening += (_, _) =>
                {
                    dropType.IsEnabled = session is { ReadOnly: false }
                                         && session.Descriptor.Has(Capabilities.SchemaEdit);
                };
                menu.Items.Add(dropType);
            }
        }
        else if (isTrigger && _modifyTrigger is not null)
        {
            var modifyTrigger = new MenuItem { Header = "修改触发器…", Icon = Icons.View("trigger", 14, Palette.Muted) };
            modifyTrigger.Click += async (_, _) => await _modifyTrigger(session, reference);
            menu.Opening += (_, _) =>
            {
                modifyTrigger.IsEnabled = session is { ReadOnly: false }
                                          && session.Descriptor.Has(Capabilities.SchemaEdit);
            };
            menu.Items.Add(modifyTrigger);

            if (_dropTrigger is not null)
            {
                var dropTrigger = new MenuItem { Header = "删除触发器…", Icon = Icons.View("trash", 14, Palette.Muted) };
                dropTrigger.Click += async (_, _) => await _dropTrigger(session, reference);
                menu.Opening += (_, _) =>
                {
                    dropTrigger.IsEnabled = session is { ReadOnly: false }
                                             && session.Descriptor.Has(Capabilities.SchemaEdit);
                };
                menu.Items.Add(dropTrigger);
            }
        }

        var clipboard = new MenuItem { Header = "复制/粘贴", Icon = Icons.View("file-text", 14, Palette.Muted) };
        var copy = new MenuItem { Header = "复制名称" };
        copy.Click += async (_, _) =>
        {
            var text = string.IsNullOrEmpty(reference.Container)
                ? reference.Name
                : reference.Container + "." + reference.Name;
            var ok = await ClipboardText.SetAsync(_view, text);
            _report(ok ? "已复制 " + text : "复制失败：剪贴板不可用");
        };
        clipboard.Items.Add(copy);

        var copyQualified = new MenuItem { Header = "复制限定名" };
        copyQualified.Click += async (_, _) =>
        {
            var text = Qualified(reference.Container, reference.Name);
            var ok = await ClipboardText.SetAsync(_view, text);
            _report(ok ? "已复制 " + text : "复制失败：剪贴板不可用");
        };
        clipboard.Items.Add(copyQualified);

        var copyUnqualified = new MenuItem { Header = "复制未限定名" };
        copyUnqualified.Click += async (_, _) =>
        {
            var ok = await ClipboardText.SetAsync(_view, reference.Name);
            _report(ok ? "已复制 " + reference.Name : "复制失败：剪贴板不可用");
        };
        clipboard.Items.Add(copyUnqualified);

        var copyQuoted = new MenuItem { Header = "复制带引号限定名" };
        copyQuoted.Click += async (_, _) =>
        {
            var text = SchemaActions.QuoteQualified(session.Dialect, reference.Container, reference.Name);
            var ok = await ClipboardText.SetAsync(_view, text);
            _report(ok ? "已复制 " + text : "复制失败：剪贴板不可用");
        };
        clipboard.Items.Add(copyQuoted);

        var unquote = new MenuItem { Header = "去除名称引号" };
        unquote.Click += async (_, _) =>
        {
            var clipboardText = await ClipboardText.TryGetAsync(_view);
            var source = string.IsNullOrWhiteSpace(clipboardText)
                ? SchemaActions.QuoteQualified(session.Dialect, reference.Container, reference.Name)
                : clipboardText!;
            var plain = SchemaActions.Unquote(source);
            var ok = await ClipboardText.SetAsync(_view, plain);
            _report(ok ? "已去除引号：" + plain : "复制失败：剪贴板不可用");
        };
        clipboard.Items.Add(unquote);

        var copyServerDdl = new MenuItem { Header = "复制服务器原文 DDL" };
        copyServerDdl.Click += async (_, _) =>
        {
            try
            {
                var definition = await session.GetObjectDefinitionAsync(reference.Container, reference.Name, CancellationToken.None);
                if (string.IsNullOrWhiteSpace(definition))
                {
                    _report("服务器没有返回 " + reference.Name + " 的原文定义");
                    return;
                }

                var ok = await ClipboardText.SetAsync(_view, definition);
                _report(ok ? "已复制服务器原文 DDL：" + reference.Name : "复制失败：剪贴板不可用");
            }
            catch (ProviderException ex)
            {
                _report("读取原文定义失败：" + ex.Message);
            }
        };
        clipboard.Items.Add(copyServerDdl);

        if (canQuery)
        {
            var copyColumns = new MenuItem { Header = "复制列清单" };
            copyColumns.Click += async (_, _) =>
            {
                try
                {
                    var columns = await session.GetColumnsAsync(reference.Container, reference.Name, CancellationToken.None);
                    var text = string.Join(", ", columns.Select(column => column.Name));
                    var ok = await ClipboardText.SetAsync(_view, text);
                    _report(ok ? "已复制 " + columns.Count + " 个列名" : "复制失败：剪贴板不可用");
                }
                catch (ProviderException ex)
                {
                    _report("读取列失败：" + ex.Message);
                }
            };
            clipboard.Items.Add(copyColumns);

            var copyDdl = new MenuItem { Header = "复制 DDL" };
            copyDdl.Click += async (_, _) =>
            {
                try
                {
                    var columns = await session.GetColumnsAsync(reference.Container, reference.Name, CancellationToken.None);
                    var ddl = DataSurf.Core.Schema.TableDdlGenerator.CreateTable(
                        reference.Container,
                        reference.Name,
                        columns,
                        session.Dialect);
                    var ok = await ClipboardText.SetAsync(_view, ddl);
                    _report(ok ? "已复制 " + reference.Name + " 的 DDL" : "复制失败：剪贴板不可用");
                }
                catch (ProviderException ex)
                {
                    _report("生成 DDL 失败：" + ex.Message);
                }
            };
            clipboard.Items.Add(copyDdl);
        }

        menu.Items.Add(clipboard);

        var edit = new MenuItem { Header = "编辑数据", IsVisible = false, Icon = Icons.View("table", 14, Palette.Muted) };
        edit.Click += (_, _) => _openTable(reference.Container, reference.Name);
        menu.Items.Add(edit);
        menu.Opening += async (_, _) =>
        {
            if (!edit.IsVisible && await CanEditAsync(reference))
            {
                edit.IsVisible = true;
            }
        };

        var refresh = new MenuItem { Header = "刷新", Icon = Icons.View("refresh", 14, Palette.Muted) };
        refresh.Click += async (_, _) =>
        {
            if (_reload is not null)
            {
                await _reload();
            }
        };
        menu.Items.Add(refresh);

        var forceRefresh = new MenuItem { Header = "强制刷新（重读元数据）", Icon = Icons.View("refresh", 14, Palette.Muted) };
        forceRefresh.Click += async (_, _) => await ForceRefreshAsync();
        menu.Items.Add(forceRefresh);

        var refreshFragment = new MenuItem { Header = "刷新此对象" };
        refreshFragment.Click += async (_, _) =>
        {
            try
            {
                await RefreshObjectFragmentAsync(reference, session);
            }
            catch (ProviderException ex)
            {
                _report("刷新对象失败：" + ex.Message);
            }
        };
        menu.Items.Add(refreshFragment);

        menu.Items.Add(new Separator());

        var objectOps = new MenuItem { Header = "对象操作", Icon = Icons.View("settings", 14, Palette.Muted) };
        if (canQuery && _renameObject is not null)
        {
            var rename = new MenuItem { Header = isView ? "重命名视图…" : "重命名表…" };
            rename.Click += async (_, _) => await _renameObject(session, reference);
            objectOps.Items.Add(rename);
        }

        if ((canQuery || isSequence) && _dropObject is not null)
        {
            var drop = new MenuItem
            {
                Header = isSequence ? "删除序列…" : isView ? "删除视图…" : "删除表…",
            };
            drop.Click += async (_, _) => await _dropObject(session, reference);
            objectOps.Items.Add(drop);
        }

        if (objectOps.Items.Count > 0)
        {
            menu.Opening += (_, _) =>
            {
                var canEdit = session is { ReadOnly: false } && session.Descriptor.Has(Capabilities.SchemaEdit);
                foreach (var item in objectOps.Items.OfType<MenuItem>())
                {
                    item.IsEnabled = canEdit;
                }
            };
            menu.Items.Add(objectOps);
        }

        menu.Items.Add(new Separator());

        var docs = new MenuItem { Header = "快速文档", Icon = Icons.View("file-text", 14, Palette.Muted) };
        docs.Click += (_, _) => _openDefinition(reference);
        menu.Items.Add(docs);

        var navigation = new MenuItem { Header = "导航", Icon = Icons.View("folder", 14, Palette.Muted) };
        var open = new MenuItem { Header = "打开数据", IsVisible = canQuery };
        open.Click += (_, _) => _openTable(reference.Container, reference.Name);
        navigation.Items.Add(open);

        var openDdlConsole = new MenuItem { Header = "在控制台打开 DDL" };
        openDdlConsole.Click += async (_, _) => await OpenDdlInConsoleAsync(reference, session);
        navigation.Items.Add(openDdlConsole);

        if (canQuery)
        {
            var usages = new MenuItem { Header = "查找用法" };
            usages.Click += async (_, _) =>
            {
                if (session is null)
                {
                    _report("尚未连接");
                    return;
                }

                try
                {
                    var result = await session.ExecuteAsync(
                        DataSurf.Core.Schema.SchemaUsage.FindingsSql(reference.Container, reference.Name),
                        CancellationToken.None);
                    var rows = result.Rows
                        .Select(static row => (
                            Kind: Convert.ToString(row.Length > 0 ? row[0] : null) ?? string.Empty,
                            Name: Convert.ToString(row.Length > 1 ? row[1] : null) ?? string.Empty))
                        .ToArray();
                    var detail = DataSurf.Core.Schema.SchemaUsage.Format(rows);
                    var owner = TopLevel.GetTopLevel(_view) as Window;
                    var window = new InfoWindow(
                        "查找用法 · " + reference.Name,
                        reference.Container + "." + reference.Name + " 的引用",
                        detail);
                    if (owner is null)
                    {
                        window.Show();
                    }
                    else
                    {
                        window.Show(owner);
                    }

                    _report("查找到 " + rows.Length + " 处引用");
                }
                catch (ProviderException ex)
                {
                    _report("查找用法失败：" + ex.Message);
                }
            };
            navigation.Items.Add(usages);

            var family = new MenuItem { Header = "相关对象（家族）…" };
            family.Click += async (_, _) => await ShowFamilyAsync(reference, session);
            navigation.Items.Add(family);

            var joinAcross = new MenuItem { Header = "跨数据源联表…" };
            joinAcross.Click += (_, _) =>
            {
                var openCount = _openSessionCount?.Invoke() ?? 1;
                _report(CrossSourceGuard.Describe(openCount));
            };
            navigation.Items.Add(joinAcross);
        }

        if (canQuery)
        {
            var expand = new MenuItem { Header = "展开列清单" };
            expand.Click += async (_, _) => await ExpandColumnsAsync(reference);
            navigation.Items.Add(expand);

            var diff = new MenuItem { Header = "与另一张表比较内容…" };
            diff.Click += async (_, _) => await CompareWithOtherTableAsync(reference, session);
            navigation.Items.Add(diff);
        }

        menu.Items.Add(navigation);

        menu.Items.Add(new Separator());

        var scripts = new MenuItem { Header = "SQL 脚本", Icon = Icons.View("terminal", 14, Palette.Muted) };
        if (canQuery)
        {
            var select = new MenuItem { Header = "生成 SELECT" };
            select.Click += (_, _) => _generateSelect(reference);
            scripts.Items.Add(select);

            var dialect = session.Dialect;
            var scriptTarget = dialect.Quote(reference.Container) + "." + dialect.Quote(reference.Name);

            var count = new MenuItem { Header = "生成 COUNT(*)" };
            count.Click += (_, _) => _insertText?.Invoke(
                "select count(*) from " + scriptTarget + ";");
            scripts.Items.Add(count);

            var preview = new MenuItem { Header = "生成前 100 行" };
            preview.Click += (_, _) => _insertText?.Invoke(
                dialect.Page("select * from " + scriptTarget, 100, 0) + ";");
            scripts.Items.Add(preview);

            var truncate = new MenuItem { Header = "生成 TRUNCATE" };
            truncate.Click += (_, _) => _insertText?.Invoke(dialect.Truncate(scriptTarget));
            scripts.Items.Add(truncate);

            if (_insertText is not null)
            {
                var insert = new MenuItem { Header = "生成 INSERT" };
                insert.Click += async (_, _) =>
                {
                    try
                    {
                        var columns = await session.GetColumnsAsync(reference.Container, reference.Name, CancellationToken.None);
                        _insertText(DataSurf.Core.Schema.InsertTemplateGenerator.Create(
                            reference.Container,
                            reference.Name,
                            columns));
                        _report("已生成 " + reference.Name + " 的 INSERT");
                    }
                    catch (ProviderException ex)
                    {
                        _report("生成 INSERT 失败：" + ex.Message);
                    }
                };
                scripts.Items.Add(insert);
            }

            if (!isView)
            {
                var copyTable = new MenuItem { Header = "复制表" };
                var copyEmpty = new MenuItem { Header = "生成建表脚本（空表）…" };
                copyEmpty.Click += async (_, _) => await CopyTableAsync(reference, session, withData: false);
                var copyData = new MenuItem { Header = "生成建表脚本（含数据）…" };
                copyData.Click += async (_, _) => await CopyTableAsync(reference, session, withData: true);
                copyTable.Items.Add(copyEmpty);
                copyTable.Items.Add(copyData);
                scripts.Items.Add(copyTable);
            }
        }

        if (isRoutine)
        {
            var call = new MenuItem { Header = "生成调用语句" };
            call.Click += (_, _) =>
            {
                var statement = SchemaActions.RoutineCall(session.Dialect, reference.Container, reference.Name, reference.Kind);
                _insertText?.Invoke(statement);
                _report("已生成 " + reference.Name + " 的调用语句");
            };
            scripts.Items.Add(call);
        }

        if (scripts.Items.Count > 0)
        {
            menu.Items.Add(scripts);
        }

        if (canQuery && _importData is not null)
        {
            var importExport = new MenuItem { Header = "导入/导出", Icon = Icons.View("download", 14, Palette.Muted) };
            var import = new MenuItem { Header = "导入数据…" };
            import.Click += (_, _) => _importData(reference);
            importExport.Items.Add(import);
            menu.Opening += (_, _) =>
            {
                import.IsEnabled = _session is { ReadOnly: false };
            };
            menu.Items.Add(importExport);
        }

        if (_runAction is not null)
        {
            var bound = DataSurf.Core.Actions.CustomActionStore.Default.List()
                .Where(action => action.Scope == "node"
                                 && string.Equals(action.Schema, reference.Container, StringComparison.OrdinalIgnoreCase)
                                 && string.Equals(action.Table, reference.Name, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (bound.Length > 0)
            {
                var tools = new MenuItem { Header = "自定义动作" };
                foreach (var action in bound)
                {
                    var item = new MenuItem { Header = action.Name };
                    var captured = action;
                    item.Click += (_, _) => _runAction(captured, reference);
                    tools.Items.Add(item);
                }

                menu.Items.Add(tools);
            }
        }

        return menu;
    }

    private static string Qualified(string container, string name) =>
        "\"" + container.Replace("\"", "\"\"", StringComparison.Ordinal)
        + "\".\"" + name.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    /// <summary>可编辑 = 非只读会话 + 表（不是视图）+ 有主键；查不到就当不能改。</summary>
    private async Task<bool> CanEditAsync(ObjectRef reference)
    {
        if (_session is not { ReadOnly: false }
            || !reference.Kind.Equals("table", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            var columns = await _session.GetColumnsAsync(reference.Container, reference.Name, CancellationToken.None);
            return columns.Any(static column => column.IsPrimaryKey);
        }
        catch (ProviderException)
        {
            return false;
        }
    }

    /// <summary>丢掉树里已加载的子节点与本地筛选，再从服务器重读元数据；对应强制刷新。</summary>
    public async Task ForceRefreshAsync()
    {
        DiscardChildrenCache(_view.Items);
        ApplyFilter(string.Empty);
        if (_reload is not null)
        {
            await _reload();
        }
    }

    /// <summary>重读选中对象的列元数据；返回列数，对象级刷新与无人值守自检共用。</summary>
    internal async Task<int> RefreshObjectFragmentAsync(ObjectRef reference, IDbSession session)
    {
        var columns = await session.GetColumnsAsync(reference.Container, reference.Name, CancellationToken.None);
        _report("已刷新 " + reference.Name + "：" + columns.Count + " 列");
        return columns.Count;
    }

    /// <summary>装配对象 DDL：优先服务器原文，取不到时按列结构重建 CREATE TABLE。</summary>
    internal async Task<string?> ComposeObjectDdlAsync(ObjectRef reference, IDbSession session)
    {
        string? definition = null;
        try
        {
            definition = await session.GetObjectDefinitionAsync(reference.Container, reference.Name, CancellationToken.None);
        }
        catch (ProviderException)
        {
            definition = null;
        }

        if (!string.IsNullOrWhiteSpace(definition))
        {
            return definition;
        }

        try
        {
            var columns = await session.GetColumnsAsync(reference.Container, reference.Name, CancellationToken.None);
            return columns.Count == 0
                ? null
                : TableDdlGenerator.CreateTable(reference.Container, reference.Name, columns, session.Dialect);
        }
        catch (ProviderException)
        {
            return null;
        }
    }

    /// <summary>自检用：走一遍菜单同款装配与派发逻辑，回读送出的 DDL 正文。</summary>
    internal async Task OpenDdlInConsoleForTestAsync(ObjectRef reference, IDbSession session) =>
        await OpenDdlInConsoleAsync(reference, session);

    private async Task OpenDdlInConsoleAsync(ObjectRef reference, IDbSession session)
    {
        var ddl = await ComposeObjectDdlAsync(reference, session);
        if (string.IsNullOrWhiteSpace(ddl))
        {
            _report(reference.Name + " 没有可读的定义");
            return;
        }

        if (_openDdlInConsole is null)
        {
            _report("当前外壳未接入控制台打开入口");
            return;
        }

        _openDdlInConsole(ddl);
        _report("定义已放入新标签页");
    }

    private static void DiscardChildrenCache(IEnumerable<object?> items)
    {
        foreach (var entry in items)
        {
            if (entry is not TreeViewItem node)
            {
                continue;
            }

            if (node.Tag is ObjectRef)
            {
                node.Items.Clear();
                continue;
            }

            DiscardChildrenCache(node.Items);
        }
    }

    /// <summary>展开目标对象节点并把“列”分组一并展开；子节点按需异步加载，最多等 3 秒。</summary>
    internal async Task<bool> ExpandColumnsAsync(ObjectRef reference)
    {
        var node = FindNode(_view.Items, reference);
        if (node is null)
        {
            return false;
        }

        node.IsExpanded = true;
        for (var attempt = 0; attempt < 25; attempt++)
        {
            await Task.Delay(120);
            var loading = node.Items.OfType<TreeViewItem>()
                .Any(child => Labels.TryGetValue(child, out var label) && label == "载入中…");
            if (node.Items.Count > 0 && !loading)
            {
                break;
            }
        }

        foreach (var child in node.Items)
        {
            if (child is TreeViewItem group
                && Labels.TryGetValue(group, out var label)
                && label == "列")
            {
                group.IsExpanded = true;
            }
        }

        return true;
    }

    private TreeViewItem? FindNode(IEnumerable<object?> items, ObjectRef reference)
    {
        foreach (var entry in items)
        {
            if (entry is not TreeViewItem node)
            {
                continue;
            }

            if (node.Tag is ObjectRef found
                && found.Container == reference.Container
                && found.Name == reference.Name
                && found.Kind == reference.Kind)
            {
                return node;
            }

            var nested = FindNode(node.Items, reference);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private async Task CompareWithOtherTableAsync(ObjectRef reference, IDbSession session)
    {
        if (TopLevel.GetTopLevel(_view) is not Window owner)
        {
            _report("没有可挂载的窗口");
            return;
        }

        var other = await PromptWindow.ShowAsync(
            owner,
            "比较内容",
            "另一张表（同一 schema 下的表名）",
            reference.Name,
            "比较",
            "各取前 500 行做行级比较；列结构不同时按列名交集比较。");
        if (string.IsNullOrWhiteSpace(other))
        {
            return;
        }

        var dialect = session.Dialect;
        var leftSql = dialect.Page(
            "select * from " + SchemaActions.QuoteQualified(dialect, reference.Container, reference.Name),
            500, 0);
        var rightSql = dialect.Page(
            "select * from " + SchemaActions.QuoteQualified(dialect, reference.Container, other),
            500, 0);

        QueryResult left;
        QueryResult right;
        try
        {
            left = await session.ExecuteAsync(leftSql, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            _report("读取 " + reference.Name + " 失败：" + ex.Message);
            return;
        }

        try
        {
            right = await session.ExecuteAsync(rightSql, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            _report("读取 " + other + " 失败：" + ex.Message);
            return;
        }

        var diff = ResultSetDiff.Compare(left, right);
        var window = new ResultCompareWindow(diff, reference.Name, other);
        window.Show(owner);
        _report("比较 " + reference.Name + " 与 " + other + "：" + diff.Rows.Count + " 处差异");
    }

    private async Task CopyTableAsync(ObjectRef reference, IDbSession session, bool withData)
    {
        if (TopLevel.GetTopLevel(_view) is not Window owner)
        {
            _report("没有可挂载的窗口");
            return;
        }

        var target = await PromptWindow.ShowAsync(
            owner,
            "复制表",
            "新表名",
            reference.Name + "_copy",
            "生成脚本",
            "只生成 CTAS 脚本到编辑器，不直接建表；空表只搬结构，含数据连行一起复制。");
        if (string.IsNullOrWhiteSpace(target))
        {
            return;
        }

        var statement = SchemaActions.CopyTableAs(session.Dialect, reference.Container, reference.Name, target, withData);
        _insertText?.Invoke(statement);
        _report("已生成 " + reference.Name + " → " + target + " 的建表脚本");
    }

    /// <summary>相关对象（家族）：列出引用当前表/视图的视图与外键，弹窗只读展示。</summary>
    private async Task ShowFamilyAsync(ObjectRef reference, IDbSession session)
    {
        IReadOnlyList<(string Kind, string Name)> family;
        try
        {
            family = await SchemaRestFamily.LoadAsync(
                session, reference.Container, reference.Name, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            _report("读取相关对象失败：" + ex.Message);
            return;
        }

        var detail = family.Count == 0
            ? "没有引用此对象的视图或外键。"
            : string.Join("\n", family.Select(item => item.Kind + "  " + item.Name));
        var owner = TopLevel.GetTopLevel(_view) as Window;
        var window = new InfoWindow(
            "相关对象 · " + reference.Name,
            reference.Container + "." + reference.Name + " 的引用",
            detail);
        if (owner is null)
        {
            window.Show();
        }
        else
        {
            window.Show(owner);
        }

        _report("相关对象：" + family.Count + " 处引用");
    }

    /// <summary>模型统计：先数树里已加载的本容器对象；没加载过才补查这一个容器，不扫全库。</summary>
    private async Task ShowModelStatistics(ContainerInfo container, IDbSession session)
    {
        var loaded = LoadedObjects()
            .Where(o => o.Container.Equals(container.Name, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        IEnumerable<string> kinds = loaded.Select(static o => o.Kind);
        if (loaded.Length == 0)
        {
            IReadOnlyList<DbObject> fetched;
            try
            {
                fetched = await session.GetObjectsAsync(container.Name, CancellationToken.None);
            }
            catch (ProviderException ex)
            {
                _report("读取 " + container.Name + " 失败：" + ex.Message);
                return;
            }

            kinds = fetched.Select(static o => o.Kind);
        }

        var counts = SchemaActions.CountByKind(kinds);
        var total = counts.Values.Sum();
        var lines = new List<string> { "模式 " + container.Name + " · " + total + " 个对象" };
        foreach (var (kind, count) in counts)
        {
            lines.Add(GroupLabel(kind) + "  " + count);
        }

        var owner = TopLevel.GetTopLevel(_view) as Window;
        var window = new InfoWindow("模型统计", container.Name, string.Join("\n", lines));
        if (owner is null)
        {
            window.Show();
        }
        else
        {
            window.Show(owner);
        }

        _report("模型统计：" + total + " 个对象");
    }

    /// <summary>自检用：列出对象右键菜单的全部文案，核对动作确实挂出。</summary>
    internal IReadOnlyList<string> ObjectMenuHeadersForTest(ObjectRef reference, IDbSession session)
    {
        var menu = BuildObjectMenu(reference, session);
        var headers = new List<string>();
        CollectHeaders(menu.Items);
        return headers;

        void CollectHeaders(System.Collections.IEnumerable menuItems)
        {
            foreach (var entry in menuItems)
            {
                if (entry is MenuItem item)
                {
                    headers.Add(item.Header?.ToString() ?? string.Empty);
                    CollectHeaders(item.Items);
                }
            }
        }
    }

    /// <summary>自检用：列出模式右键菜单的全部文案。</summary>
    internal IReadOnlyList<string> ContainerMenuHeadersForTest(ContainerInfo container, IDbSession session)
    {
        var menu = BuildContainerMenu(container, session);
        var headers = new List<string>();
        CollectHeaders(menu.Items);
        return headers;

        void CollectHeaders(System.Collections.IEnumerable menuItems)
        {
            foreach (var entry in menuItems)
            {
                if (entry is MenuItem item)
                {
                    headers.Add(item.Header?.ToString() ?? string.Empty);
                    CollectHeaders(item.Items);
                }
            }
        }
    }

    /// <summary>DataGrip 的顺序：表在最前，其次视图、函数、序列，触发器收在最后。</summary>
    private static int GroupRank(string kind) => kind.ToLowerInvariant() switch
    {
        "table" => 0,
        "view" => 1,
        "function" or "procedure" => 2,
        "sequence" => 3,
        "type" or "domain" => 4,
        "trigger" => 5,
        _ => 6
    };

    private static string GroupLabel(string kind) => kind.ToLowerInvariant() switch
    {
        "table" => "表",
        "view" => "视图",
        "key" => "键",
        "sequence" => "序列",
        "function" => "函数",
        "trigger" => "触发器",
        "procedure" => "存储过程",
        "type" => "类型",
        "domain" => "域",
        _ => kind
    };

    private static string GroupIcon(string kind) => kind.ToLowerInvariant() switch
    {
        "table" => "table",
        "view" => "view",
        "key" => "lock",
        "sequence" => "sequence",
        "function" => "function",
        "procedure" => "function",
        "trigger" => "trigger",
        "type" => "type",
        "domain" => "domain",
        _ => "folder"
    };

    private static string ObjectIcon(string kind) => kind.ToLowerInvariant() switch
    {
        "table" => "table",
        "view" => "view",
        "sequence" => "sequence",
        "function" => "function",
        "procedure" => "function",
        "trigger" => "trigger",
        "type" => "type",
        "domain" => "domain",
        _ => "file-text"
    };

    /// <summary>按名称过滤可见性：命中节点自动展开，被挡掉的容器留空但不报错。</summary>
    public int ApplyFilter(string? text)
    {
        var token = (text ?? string.Empty).Trim();
        var hits = 0;
        foreach (var item in _view.Items)
        {
            if (item is TreeViewItem root)
            {
                Visible(root, isRoot: true);
            }
        }

        return hits;

        bool Visible(TreeViewItem node, bool isRoot)
        {
            var selfMatch = token.Length == 0
                            || (Labels.TryGetValue(node, out var label)
                                && label.Contains(token, StringComparison.OrdinalIgnoreCase));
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
            if (token.Length > 0 && selfMatch)
            {
                hits++;
            }

            // 只展开容器与分组：展开对象节点会去拉列，搜索时不该顺手打一堆结构查询
            if (token.Length > 0 && !isRoot && (selfMatch || childMatch) && node.Tag is not ObjectRef)
            {
                node.IsExpanded = true;
            }

            if (visible && selfMatch && !isRoot)
            {
                hits++;
            }

            return visible;
        }
    }

    /// <summary>读取失败时给出一行原因和一个重试键，其他已加载的节点照旧能看。</summary>
    private static TreeViewItem FailureNode(TreeViewItem owner, string message, Func<Task> retry)
    {
        var panel = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 6,
            Margin = new Avalonia.Thickness(2, 0),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        };

        panel.Children.Add(new TextBlock
        {
            Text = message,
            FontSize = 12,
            Foreground = Palette.Error,
            MaxWidth = 140,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        });

        var button = new Button
        {
            Content = "重试",
            FontSize = 12,
            MinHeight = 0,
            Padding = new Avalonia.Thickness(6, 1),
            Background = Brushes.Transparent,
            BorderThickness = new Avalonia.Thickness(0),
            Foreground = Palette.Accent,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        };
        ToolTip.SetTip(button, message);

        var node = new TreeViewItem { Header = panel };
        button.Click += async (_, _) =>
        {
            owner.Items.Remove(node);
            try
            {
                await retry();
            }
            catch (Exception ex)
            {
                owner.Items.Add(FailureNode(owner, Describe(ex), retry));
            }
        };

        panel.Children.Add(button);
        return node;
    }

    /// <summary>根层叶子节点没有展开三角，模板仍给三角留了一列，内容左移一列对齐根节点。</summary>
    private static TreeViewItem FlatNode(string text, IBrush brush, string? icon = null, bool bold = false, Control? glyph = null)
    {
        var node = Node(text, brush, icon, bold, glyph);
        if (node.Header is StackPanel header)
        {
            header.Margin = new Avalonia.Thickness(-16, 0, 2, 0);
        }

        return node;
    }

    private static TreeViewItem Node(
        string text,
        IBrush brush,
        string? icon = null,
        bool bold = false,
        Control? glyph = null,
        string? count = null,
        string? tip = null)
    {
        var header = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 5,
            Margin = new Avalonia.Thickness(2, 0),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        };

        if (glyph is not null)
        {
            header.Children.Add(glyph);
        }
        else if (icon is not null)
        {
            header.Children.Add(Icons.View(icon, 15, brush));
        }

        header.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 13,
            Foreground = brush,
            FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        });

        if (count is not null)
        {
            header.Children.Add(new Border
            {
                BorderBrush = Palette.Border,
                BorderThickness = new Avalonia.Thickness(1),
                CornerRadius = new Avalonia.CornerRadius(3),
                Padding = new Avalonia.Thickness(4, 1),
                Margin = new Avalonia.Thickness(2, 0, 0, 0),
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = count,
                    FontSize = 11,
                    Foreground = Palette.Faint,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                },
            });
        }

        var item = new TreeViewItem { Header = header };
        Labels.AddOrUpdate(item, text);
        // 每个节点都挂自己的说明，否则 Avalonia 会把连接节点的“已连接”提示继承给整棵子树。
        ToolTip.SetTip(item, tip ?? text);
        return item;
    }

    /// <summary>节点的显示名，过滤时按它匹配。</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TreeViewItem, string> Labels = new();

    private sealed record ConnectionRow(TreeViewItem Node, Border Dot, TextBlock Label);
}





