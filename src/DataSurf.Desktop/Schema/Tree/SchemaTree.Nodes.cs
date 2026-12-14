using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using DataSurf.Abstractions;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Schema.Tree;
/// <summary>
/// 节点构建与按需加载：根层连接节点、容器/对象/子节点的异步装配与重试占位。
/// </summary>
internal sealed partial class SchemaTree
{

    /// <summary>只有表和视图能当数据看；序列、函数这些只提供定义。</summary>
    private static bool IsQueryable(string kind) =>
        kind.Equals("table", StringComparison.OrdinalIgnoreCase)
        || kind.Equals("view", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 整行铺满：FluentAvalonia 模板给背景 Border（PART_LayoutRoot）写死了 2px 内边距，
    /// 该值处于模板优先级，外部样式设置器压不住；模板应用后把背景内边距清零，背景铺满父容器，
    /// 层级缩进仍只作用于内层标题列，二者分离。行高与字号仍走 <see cref="UiScale.Apply"/> 口径。
    /// </summary>
    private void AttachFullBleed(TreeViewItem item)
    {
        item.TemplateApplied += (_, args) =>
        {
            if (args.NameScope.Find<Border>("PART_LayoutRoot") is { } rootBorder)
            {
                rootBorder.Margin = new Avalonia.Thickness(0);
                ApplyLevelIndent(item, args.NameScope);
                ApplyChevronTrailingGap(args.NameScope);
                // 模板应用时内容可能还没填进 PART_LayoutRoot：先试一次，再排一轮补装（幂等）
                AttachSelectionBar(item, rootBorder);
                Avalonia.Threading.Dispatcher.UIThread.Post(() => AttachSelectionBar(item, rootBorder));
                ApplyRowState(item);
            }
        };

        // 模板应用时 PART_LayoutRoot 的 Child 还没挂上内容，高亮条等 Loaded 后按可视树再装一次
        item.Loaded += (_, _) =>
        {
            var rootBorder = item.GetVisualDescendants()
                .OfType<Border>()
                .FirstOrDefault(static border => border.Name == "PART_LayoutRoot");
            if (rootBorder is not null)
            {
                AttachSelectionBar(item, rootBorder);
            }

            ApplyRowState(item);
        };

        AttachRowState(item);
    }

    /// <summary>
    /// 层级缩进落在模板头部容器（PART_Header：箭头 + 图标 + 文本整行）上：
    /// 按父链上的 TreeViewItem 层数每级右移 <see cref="IndentPerLevel"/>，箭头与图标作为整体平移；
    /// 背景 Border 不挂缩进，行背景仍整行铺满。
    /// </summary>
    private static void ApplyLevelIndent(TreeViewItem item, INameScope? nameScope)
    {
        var level = 0;
        for (var parent = item.Parent; parent is not null; parent = (parent as Control)?.Parent)
        {
            if (parent is TreeViewItem)
            {
                level++;
            }
        }

        var header = nameScope?.Find<Avalonia.Controls.Grid>("PART_Header")
            ?? item.GetVisualDescendants()
                .OfType<Avalonia.Controls.Grid>()
                .FirstOrDefault(static grid => grid.Name == "PART_Header");
        if (header is null)
        {
            return;
        }

        header.Margin = new Avalonia.Thickness(level * IndentPerLevel, 0, 0, 0);
    }

    /// <summary>
    /// 三角容器右缘负 margin：容器的 ControlTheme 把 Margin 锁为 12,0,12,0，应用样式优先级压不住，
    /// 模板应用后按 LocalValue 把右 margin 回收 2px；作用在容器上，展开与叶子（箭头隐藏）层级口径一致。
    /// 箭头尺寸、每级缩进与行高均不动。
    /// </summary>
    private static void ApplyChevronTrailingGap(INameScope? nameScope)
    {
        var container = nameScope?.Find<Panel>("PART_ExpandCollapseChevronContainer");
        if (container is not null)
        {
            container.Margin = new Avalonia.Thickness(12, 0, 12 + ChevronTrailingGap, 0);
        }
    }

    /// <summary>
    /// 选中行左缘 3px 高亮条：贴行最左，只随选中态显隐。
    /// 不改模板原件，只在背景 Border 的容器里叠一条竖条，避免动 Fluent 模板结构。
    /// </summary>
    /// <summary>选中条回读键：存在 item.Resources 里，避免占用节点的 Tag（Tag 归双击解析用）。</summary>
    internal const string SelectionBarKey = "datasurf.selection-bar";

    private static void AttachSelectionBar(TreeViewItem item, Border rootBorder)
    {
        if (item.Resources.ContainsKey(SelectionBarKey) || rootBorder.Child is not Control content)
        {
            return;
        }

        var bar = new Border
        {
            Width = 3,
            Background = Palette.Accent,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            IsVisible = item.IsSelected,
            IsHitTestVisible = false,
        };
        item.PropertyChanged += (_, e) =>
        {
            if (e.Property == TreeViewItem.IsSelectedProperty)
            {
                bar.IsVisible = item.IsSelected;
            }
        };

        if (content is Panel panel)
        {
            panel.Children.Add(bar);
            item.Resources[SelectionBarKey] = bar;
            return;
        }

        rootBorder.Child = null;
        var wrapper = new Avalonia.Controls.Grid();
        wrapper.Children.Add(content);
        wrapper.Children.Add(bar);
        rootBorder.Child = wrapper;
        item.Resources[SelectionBarKey] = bar;
    }

    /// <summary>载入数据源并重建结构树节点。</summary>
    /// <param name="session">当前会话。</param>
    /// <param name="title">数据源标题。</param>
    /// <param name="saved">已保存连接列表，可为空。</param>
    /// <param name="hidden">初始隐藏的对象名，可为空。</param>
    /// <param name="hiddenChanged">隐藏集合变化时的回调，可为空。</param>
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

    /// <summary>按外壳提供的汇总刷新各数据源行的 N/M 徽标；无汇总或未连上时隐藏。</summary>
    public void RefreshFilterBadges()
    {
        foreach (var (node, badge) in _filterBadges)
        {
            if (node.Tag is not SavedConnection saved || _databaseFilterSummary is null)
            {
                badge.Badge.IsVisible = false;
                continue;
            }

            var summary = _databaseFilterSummary(saved);
            if (summary is null)
            {
                badge.Badge.IsVisible = false;
                continue;
            }

            badge.Badge.Text = summary.Value.Shown + "/" + summary.Value.Total;
            badge.Badge.IsVisible = true;
        }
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
            // 先挂占位，模板才会给 schema 画出展开三角；展开时再载入真实对象组。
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
                var manage = new MenuItem { Header = "修改角色…", Icon = Icons.View("role", Tokens.IconSize, Palette.Muted) };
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

            var filterBadge = new TextBlock
            {
                Foreground = Palette.Faint,
                FontSize = 12,
                Margin = new Thickness(6, 0, 0, 0),
                IsVisible = false,
            };
            var filterButton = new Button
            {
                Content = filterBadge,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(2),
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            };
            filterButton.PointerPressed += (_, e) => e.Handled = true;
            ToolTip.SetTip(filterButton, Ui.T("Database Filter Badge Tooltip"));
            filterButton.Click += async (_, _) =>
            {
                if (_chooseDatabases is not null)
                {
                    await _chooseDatabases(connection);
                }
            };
            header.Children.Add(filterButton);
            _filterBadges[node] = new FilterBadge(filterButton, filterBadge);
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

    /// <summary>展开容器：抓对象清单并只建类型分组节点；对象节点留到分组展开时按需物化。</summary>
    private async Task LoadObjectsAsync(IDbSession session, ContainerInfo container, TreeViewItem parent)
    {
        IReadOnlyList<DbObject> objects;
        if (_containerObjectCache.TryGetValue(container.Name, out var cached))
        {
            objects = cached;
        }
        else
        {
            try
            {
                objects = await session.GetObjectsAsync(container.Name, CancellationToken.None);
            }
            catch (ProviderException ex)
            {
                parent.Items.Add(FailureNode(parent, "读取失败：" + ex.Message, () => SafeLoadObjectsAsync(session, container, parent)));
                return;
            }

            _containerObjectCache[container.Name] = objects;
        }

        foreach (var group in objects
                     .GroupBy(static o => o.Kind)
                     .OrderBy(static g => GroupRank(g.Key))
                     .ThenBy(static g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            var groupItems = group.ToArray();
            var groupNode = Node(GroupLabel(group.Key), Palette.Muted, GroupIcon(group.Key), count: groupItems.Length.ToString(),
                tip: GroupLabel(group.Key) + " · " + groupItems.Length + " 项");
            groupNode.Tag = new SchemaGroupRef(container.Name, group.Key);
            parent.Items.Add(groupNode);

            var groupLoaded = false;
            groupNode.Expanded += async (_, _) =>
            {
                if (groupLoaded)
                {
                    return;
                }

                groupLoaded = true;
                await SafeLoadGroupObjectsAsync(session, container, groupItems, groupNode);
            };
        }
    }

    private async Task SafeLoadGroupObjectsAsync(
        IDbSession session,
        ContainerInfo container,
        IReadOnlyList<DbObject> items,
        TreeViewItem groupNode)
    {
        try
        {
            await LoadGroupObjectsAsync(session, container, items, groupNode);
        }
        catch (Exception ex)
        {
            groupNode.Items.Add(FailureNode(
                groupNode,
                Describe(ex),
                () => SafeLoadGroupObjectsAsync(session, container, items, groupNode)));
        }
    }

    /// <summary>展开类型分组：物化这一组的对象节点；列/键/索引仍留到对象展开时读取。</summary>
    private async Task LoadGroupObjectsAsync(
        IDbSession session,
        ContainerInfo container,
        IReadOnlyList<DbObject> items,
        TreeViewItem groupNode)
    {
        foreach (var item in items.OrderBy(static o => o.Name))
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

            // 展开时先给个占位，保证三角能点开，再异步载入真实内容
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
        var snapshot = _snapshotResolver?.Invoke();

        IReadOnlyList<ColumnInfo> columns;
        if (snapshot?.ColumnDetails.TryGetValue(item.Name, out var snapshotColumns) == true)
        {
            columns = snapshotColumns;
        }
        else
        {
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
        if (snapshot?.ForeignKeyDetails.TryGetValue(item.Name, out var snapshotForeignKeys) == true)
        {
            foreignKeys = snapshotForeignKeys;
        }
        else
        {
            try
            {
                foreignKeys = await session.GetForeignKeysAsync(container.Name, item.Name, CancellationToken.None);
            }
            catch (ProviderException)
            {
                foreignKeys = Array.Empty<ForeignKeyInfo>();
            }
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
        if (snapshot?.IndexDetails.TryGetValue(item.Name, out var snapshotIndexes) == true)
        {
            indexes = snapshotIndexes;
        }
        else
        {
            try
            {
                indexes = await session.GetIndexesAsync(container.Name, item.Name, CancellationToken.None);
            }
            catch (ProviderException)
            {
                indexes = Array.Empty<IndexInfo>();
            }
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

    /// <summary>读取失败时给出一行原因和一个重试键，其他已加载的节点照旧能看。</summary>
    private static TreeViewItem FailureNode(TreeViewItem owner, string message, Func<Task> retry)
    {
        var panel = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = Tokens.GroupGap,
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
    private TreeViewItem FlatNode(string text, IBrush brush, string? icon = null, bool bold = false, Control? glyph = null)
    {
        var node = Node(text, brush, icon, bold, glyph);
        if (node.Header is StackPanel header)
        {
            header.Margin = new Avalonia.Thickness(-16, 0, 2, 0);
        }

        return node;
    }

    private TreeViewItem Node(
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
            Spacing = Tokens.IconTextGap,
            Margin = new Avalonia.Thickness(0, 0),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        };

        if (glyph is not null)
        {
            header.Children.Add(glyph);
        }
        else if (icon is not null)
        {
            header.Children.Add(Icons.View(icon, UiScale.Apply(Tokens.IconSize, ZoomPercent), brush));
        }

        var label = new TextBlock
        {
            Tag = "tree-label",
            Text = text,
            FontSize = UiScale.Apply(13, ZoomPercent),
            Foreground = brush,
            FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        };
        header.Children.Add(label);

        if (count is not null)
        {
            var countBlock = new TextBlock
            {
                Tag = "tree-count",
                Text = count,
                FontSize = UiScale.Apply(11, ZoomPercent),
                Foreground = Palette.Faint,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            };
            header.Children.Add(new Border
            {
                BorderBrush = Palette.Border,
                BorderThickness = new Avalonia.Thickness(1),
                CornerRadius = new Avalonia.CornerRadius(3),
                Padding = new Avalonia.Thickness(4, 1),
                Margin = new Avalonia.Thickness(2, 0, 0, 0),
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                Child = countBlock,
            });
        }

        var item = new TreeViewItem
        {
            Header = header,
            MinHeight = UiScale.Apply(BaseRowHeight, ZoomPercent),
        };
        AttachFullBleed(item);
        Labels.AddOrUpdate(item, text);
        // 每个节点都挂自己的说明，否则 Avalonia 会把连接节点的“已连接”提示继承给整棵子树。
        ToolTip.SetTip(item, tip ?? text);
        return item;
    }
}
