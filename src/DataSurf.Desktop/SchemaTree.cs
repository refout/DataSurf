using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using DataSurf.Abstractions;

namespace DataSurf.Desktop;

/// <summary>树节点上挂的对象身份，右侧详情面板和“给这张表生成查询”都靠它。</summary>
internal sealed record ObjectRef(string Container, string Name, string Kind);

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
    private readonly Func<SavedConnection, Task>? _editConnection;
    private readonly Func<SavedConnection, Task>? _chooseSchemas;
    private readonly Func<IDbSession, string, Task>? _renameContainer;
    private readonly Func<IDbSession, string, Task>? _dropContainer;
    private readonly Func<IDbSession, ObjectRef, Task>? _renameObject;
    private readonly Func<IDbSession, ObjectRef, Task>? _dropObject;
    private readonly Action<string>? _insertText;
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
        Action<string>? insertText = null,
        Func<SavedConnection, Task>? editConnection = null,
        Func<SavedConnection, Task>? chooseSchemas = null,
        Func<IDbSession, string, Task>? renameContainer = null,
        Func<IDbSession, string, Task>? dropContainer = null,
        Func<IDbSession, ObjectRef, Task>? renameObject = null,
        Func<IDbSession, ObjectRef, Task>? dropObject = null)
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
        _editConnection = editConnection;
        _chooseSchemas = chooseSchemas;
        _renameContainer = renameContainer;
        _dropContainer = dropContainer;
        _renameObject = renameObject;
        _dropObject = dropObject;
        _insertText = insertText;

        // 双击挂在树这一层而不是每个节点上：TreeView 自己会吃掉节点上的按下事件，
        // 逐节点订阅时灵时不灵；挂在这里从事件源往上找节点，稳定得多。
        _view.AddHandler(InputElement.DoubleTappedEvent, OnTreeDoubleTapped, RoutingStrategies.Bubble);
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
            if (root is not TreeViewItem parent)
            {
                continue;
            }

            foreach (var child in parent.Items)
            {
                if (child is TreeViewItem candidate
                    && Labels.TryGetValue(candidate, out var label)
                    && label.Equals(schema, StringComparison.OrdinalIgnoreCase))
                {
                    containerNode = candidate;
                    break;
                }
            }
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
        foreach (var container in visible)
        {
            var containerNode = Node(container.Name, Palette.Text, "folder");
            containerNode.ContextMenu = BuildContainerMenu(container, session);
            root.Items.Add(containerNode);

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

        // 默认展开唯一容器，省一次点击
        if (visible.Length == 1)
        {
            var only = (TreeViewItem)root.Items[0]!;
            only.IsExpanded = true;
        }

        root.IsExpanded = true;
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

        var connect = new MenuItem { Header = "连接" };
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
            var edit = new MenuItem { Header = "编辑连接…" };
            edit.Click += async (_, _) => await _editConnection(connection);
            menu.Items.Add(edit);
        }

        if (_chooseSchemas is not null)
        {
            var schemas = new MenuItem { Header = "选择显示的 schema…" };
            schemas.Click += async (_, _) => await _chooseSchemas(connection);
            menu.Items.Add(schemas);
        }

        var copy = new MenuItem { Header = "复制名称" };
        copy.Click += async (_, _) =>
        {
            var ok = await ClipboardText.SetAsync(_view, connection.Name);
            _report(ok ? "已复制 " + connection.Name : "复制失败：剪贴板不可用");
        };
        menu.Items.Add(copy);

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
            var groupNode = Node(GroupLabel(group.Key), Palette.Muted, GroupIcon(group.Key), count: group.Count().ToString());
            parent.Items.Add(groupNode);

            foreach (var item in group.OrderBy(static o => o.Name))
            {
                var objectNode = Node(item.Name, Palette.Text, ObjectIcon(item.Kind));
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
            var columnNode = Node(label, column.IsPrimaryKey ? Palette.TextStrong : Palette.Muted, "column");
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

        var refresh = new MenuItem { Header = "刷新" };
        refresh.Click += async (_, _) =>
        {
            if (_reload is not null)
            {
                await _reload();
            }
        };
        menu.Items.Add(refresh);

        var query = new MenuItem { Header = "新建查询" };
        query.Click += (_, _) => _insertText?.Invoke("select * from \"" + container.Name + "\".\"\"");
        menu.Items.Add(query);

        var copy = new MenuItem { Header = "复制名称" };
        copy.Click += async (_, _) =>
        {
            var ok = await ClipboardText.SetAsync(_view, container.Name);
            _report(ok ? "已复制 " + container.Name : "复制失败：剪贴板不可用");
        };
        menu.Items.Add(copy);

        menu.Items.Add(new Separator());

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
        menu.Items.Add(hide);

        if (_hidden.Count > 0)
        {
            var show = new MenuItem { Header = "显示全部模式 (" + _hidden.Count + ")" };
            show.Click += (_, _) => _hiddenChanged?.Invoke(Array.Empty<string>());
            menu.Items.Add(show);
        }

        if (session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase)
            && (_renameContainer is not null || _dropContainer is not null))
        {
            menu.Items.Add(new Separator());
            if (_renameContainer is not null)
            {
                var rename = new MenuItem { Header = "重命名模式…" };
                rename.Click += async (_, _) => await _renameContainer(session, container.Name);
                menu.Items.Add(rename);
            }

            if (_dropContainer is not null)
            {
                var drop = new MenuItem { Header = "删除模式…" };
                drop.Click += async (_, _) => await _dropContainer(session, container.Name);
                menu.Items.Add(drop);
            }

            menu.Opening += (_, _) =>
            {
                var canEdit = session is { ReadOnly: false } && session.Descriptor.Has(Capabilities.SchemaEdit);
                foreach (var item in menu.Items.OfType<MenuItem>())
                {
                    if (item.Header is "重命名模式…" or "删除模式…")
                    {
                        item.IsEnabled = canEdit;
                    }
                }
            };
        }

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

        return menu;
    }

    /// <summary>表/视图节点的右键菜单：打开数据、编辑数据、查询、复制名称、查看 DDL、刷新。</summary>
    private ContextMenu BuildObjectMenu(ObjectRef reference, IDbSession session)
    {
        var menu = new ContextMenu();
        var canQuery = reference.Kind.Equals("table", StringComparison.OrdinalIgnoreCase)
                       || reference.Kind.Equals("view", StringComparison.OrdinalIgnoreCase);

        var open = new MenuItem { Header = "打开数据", IsVisible = canQuery };
        open.Click += (_, _) => _openTable(reference.Container, reference.Name);
        menu.Items.Add(open);

        // 能不能编辑要先问库：只读连接或没有主键的表，这一项根本不出现
        var edit = new MenuItem { Header = "编辑数据", IsVisible = false };
        edit.Click += (_, _) => _openTable(reference.Container, reference.Name);
        menu.Items.Add(edit);
        menu.Opening += async (_, _) =>
        {
            if (!edit.IsVisible && await CanEditAsync(reference))
            {
                edit.IsVisible = true;
            }
        };

        var select = new MenuItem { Header = "生成 SELECT", IsVisible = canQuery };
        select.Click += (_, _) => _generateSelect(reference);
        menu.Items.Add(select);

        var copy = new MenuItem { Header = "复制名称" };
        copy.Click += async (_, _) =>
        {
            var text = string.IsNullOrEmpty(reference.Container)
                ? reference.Name
                : reference.Container + "." + reference.Name;
            var ok = await ClipboardText.SetAsync(_view, text);
            _report(ok ? "已复制 " + text : "复制失败：剪贴板不可用");
        };
        menu.Items.Add(copy);

        var ddl = new MenuItem { Header = "查看定义" };
        ddl.Click += (_, _) => _openDefinition(reference);
        menu.Items.Add(ddl);

        if (reference.Kind.Equals("table", StringComparison.OrdinalIgnoreCase) && _editSchema is not null)
        {
            var editSchema = new MenuItem { Header = "修改表结构…" };
            editSchema.Click += (_, _) => _editSchema(reference);
            menu.Items.Add(editSchema);
            menu.Opening += (_, _) =>
            {
                var canEdit = _session is { ReadOnly: false }
                              && _session.Descriptor.Has(Capabilities.SchemaEdit);
                editSchema.IsEnabled = canEdit;
                editSchema.Header = canEdit
                    ? "修改表结构…"
                    : _session is { ReadOnly: true }
                        ? "修改表结构（连接为只读）"
                        : "修改表结构（此数据源不支持）";
            };
        }

        if (reference.Kind.Equals("table", StringComparison.OrdinalIgnoreCase) && _importData is not null)
        {
            var import = new MenuItem { Header = "导入数据…" };
            import.Click += (_, _) => _importData(reference);
            menu.Items.Add(import);
            menu.Opening += (_, _) =>
            {
                // 只读连接不藏入口，置灰并写明原因
                var readOnly = _session is not { ReadOnly: false };
                import.IsEnabled = !readOnly;
                import.Header = readOnly ? "导入数据（连接为只读）" : "导入数据…";
            };
        }

        if (canQuery && (_renameObject is not null || _dropObject is not null))
        {
            menu.Items.Add(new Separator());
            if (_renameObject is not null)
            {
                var rename = new MenuItem { Header = reference.Kind.Equals("view", StringComparison.OrdinalIgnoreCase) ? "重命名视图…" : "重命名表…" };
                rename.Click += async (_, _) => await _renameObject(session, reference);
                menu.Items.Add(rename);
            }

            if (_dropObject is not null)
            {
                var drop = new MenuItem { Header = reference.Kind.Equals("view", StringComparison.OrdinalIgnoreCase) ? "删除视图…" : "删除表…" };
                drop.Click += async (_, _) => await _dropObject(session, reference);
                menu.Items.Add(drop);
            }

            menu.Opening += (_, _) =>
            {
                var canEdit = session is { ReadOnly: false } && session.Descriptor.Has(Capabilities.SchemaEdit);
                foreach (var item in menu.Items.OfType<MenuItem>())
                {
                    if (item.Header is "重命名表…" or "删除表…" or "重命名视图…" or "删除视图…")
                    {
                        item.IsEnabled = canEdit;
                    }
                }
            };
        }

        if (_runAction is not null)
        {
            var bound = DataSurf.Core.Actions.CustomActionStore.Default.List()
                .Where(action => action.Scope == "node"
                                 && string.Equals(action.Schema, reference.Container, StringComparison.OrdinalIgnoreCase)
                                 && string.Equals(action.Table, reference.Name, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            foreach (var action in bound)
            {
                var item = new MenuItem { Header = action.Name };
                var captured = action;
                item.Click += (_, _) => _runAction(captured, reference);
                menu.Items.Add(item);
            }
        }

        var refresh = new MenuItem { Header = "刷新" };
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

    /// <summary>DataGrip 的顺序：表在最前，其次视图、函数、序列，触发器收在最后。</summary>
    private static int GroupRank(string kind) => kind.ToLowerInvariant() switch
    {
        "table" => 0,
        "view" => 1,
        "function" or "procedure" => 2,
        "sequence" => 3,
        "trigger" => 4,
        _ => 5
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
        string? count = null)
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
        return item;
    }

    /// <summary>节点的显示名，过滤时按它匹配。</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TreeViewItem, string> Labels = new();

    private sealed record ConnectionRow(TreeViewItem Node, Border Dot, TextBlock Label);
}





