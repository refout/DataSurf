using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Tree;

/// <summary>
/// 节点模型构建与按需加载：根层连接节点、容器/分组/对象/子节点的异步装配与重试占位。
/// 子节点在模型树里挂按需加载器，展开时才填进可见集合，行控件由虚拟化列表 realize。
/// </summary>
internal sealed partial class SchemaTree
{
    /// <summary>只有表和视图能当数据看；序列、函数这些只提供定义。</summary>
    private static bool IsQueryable(string kind) =>
        kind.Equals("table", StringComparison.OrdinalIgnoreCase)
        || kind.Equals("view", StringComparison.OrdinalIgnoreCase);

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
        _roots.Clear();
        _connectionRows.Clear();

        // DataGrip 把每个数据源都留在树里：连上的那一条展开，其余仍然平铺在下面。
        SchemaNode? root = null;
        foreach (var connection in (saved ?? Array.Empty<SavedConnection>())
                     .OrderBy(static c => c.Name, StringComparer.OrdinalIgnoreCase))
        {
            var active = connection.Name.Equals(title, StringComparison.OrdinalIgnoreCase);
            var node = CreateSavedNode(connection, connectOnExpand: !active);
            if (active)
            {
                node.Children.Add(Placeholder("载入中…"));
                root = node;
            }

            _roots.Add(node);
        }

        if (root is null)
        {
            root = NewNode(
                SchemaNodeKind.Database,
                title,
                "database",
                bold: true,
                glyph: ProviderBrand.View(session.Descriptor.Id, 16),
                tip: title);
            _roots.Add(root);
        }

        SetConnectionState(title, TreeConnectionState.Connected);
        await LoadContainersAsync(session, root, () => LoadAsync(session, title, saved, hidden, hiddenChanged));
    }

    /// <summary>展开另一条已经连上的连接：只填这一棵子树，不动其它连接。</summary>
    public async Task LoadConnectionAsync(
        IDbSession session,
        SchemaNode root,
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
        foreach (var node in _connectionRows.Values)
        {
            if (node.Saved is not { } saved || _databaseFilterSummary is null || node.FilterBadgeText is null)
            {
                if (node.FilterBadgeText is { } badgeText)
                {
                    badgeText.IsVisible = false;
                }

                continue;
            }

            var summary = _databaseFilterSummary(saved);
            if (summary is null)
            {
                node.FilterBadgeText.IsVisible = false;
                continue;
            }

            node.FilterBadgeText.Text = summary.Value.Shown + "/" + summary.Value.Total;
            node.FilterBadgeText.IsVisible = true;
        }
    }

    private async Task LoadContainersAsync(IDbSession session, SchemaNode root, Func<Task> retry)
    {
        root.Children.Clear();
        root.Children.Add(Placeholder("载入中…"));

        IReadOnlyList<ContainerInfo> containers;
        try
        {
            containers = await session.GetContainersAsync(CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            _report("读取容器失败：" + ex.Message);
            root.Children.Clear();
            root.Children.Add(FailureNode(root, "读取失败：" + ex.Message, retry));
            root.IsExpanded = true;
            RebuildVisible();
            return;
        }

        root.Children.Clear();

        if (containers.Count == 0)
        {
            root.Children.Add(Placeholder("（无容器）"));
            root.IsExpanded = true;
            RebuildVisible();
            return;
        }

        var visible = containers
            .Where(static c => !c.Name.StartsWith("pg_toast", StringComparison.OrdinalIgnoreCase))
            .Where(c => !_hidden.Contains(c.Name, StringComparer.OrdinalIgnoreCase))
            .OrderByDescending(static c => c.Name.Equals("public", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (visible.Length == 0)
        {
            root.Children.Add(Placeholder("（模式都被隐藏了，右键任一根节点可恢复）"));
            root.IsExpanded = true;
            RebuildVisible();
            return;
        }

        CurrentContainer = visible[0].Name;
        var parent = root;

        // DataGrip 是 连接 → 数据库 → schema；PostgreSQL 连接固定在当前库上，这里把库这一层补出来。
        var database = _databaseName?.Invoke();
        if (session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(database))
        {
            var databaseNode = NewNode(
                SchemaNodeKind.Database,
                database,
                "database",
                count: visible.Length.ToString(),
                tip: "数据库 " + database + " · " + visible.Length + " 个 schema");
            databaseNode.Menu = BuildDatabaseMenu(database);
            databaseNode.IsExpanded = true;
            root.Children.Add(databaseNode);
            parent = databaseNode;
        }

        foreach (var container in visible)
        {
            var containerNode = NewNode(
                SchemaNodeKind.Container,
                container.Name,
                "folder",
                tip: "schema " + container.Name + " · 单击设为当前 schema");
            containerNode.SchemaRef = new SchemaRef(container.Name);
            containerNode.Menu = BuildContainerMenu(container, session);
            containerNode.Children.Add(Placeholder("载入中…"));
            containerNode.ChildrenLoader = () => SafeLoadObjectsAsync(session, container, containerNode);
            parent.Children.Add(containerNode);
        }

        if (session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase)
            && _manageRoles is not null)
        {
            var roleNode = NewNode(
                SchemaNodeKind.Role,
                "角色",
                "role",
                tip: "登录角色和用户 · 展开读取 pg_roles");
            roleNode.Menu = BuildRoleGroupMenu(session);
            roleNode.Children.Add(Placeholder("载入中…"));
            roleNode.ChildrenLoader = () => LoadRolesAsync(session, roleNode);
            parent.Children.Add(roleNode);
        }

        // 默认展开唯一容器，省一次点击
        if (visible.Length == 1)
        {
            parent.Children[0].IsExpanded = true;
        }

        root.IsExpanded = true;
        RebuildVisible();
    }

    private async Task LoadRolesAsync(IDbSession session, SchemaNode roleNode)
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
                var roleNodeRow = NewNode(
                    SchemaNodeKind.Role,
                    name,
                    "role",
                    tip: (login ? "登录角色" : "组角色") + " " + name);
                roleNodeRow.ObjectRef = new ObjectRef(string.Empty, name, "role");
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
                roleNodeRow.Menu = menu;
                roleNode.Children.Add(roleNodeRow);
            }

            if (roleNode.Children.Count == 0)
            {
                roleNode.Children.Add(Placeholder("（没有角色）"));
            }
        }
        catch (ProviderException ex)
        {
            roleNode.Children.Add(Placeholder("读取失败：" + ex.Message));
        }

        RebuildVisible();
    }

    /// <summary>未连接时直接把已保存的连接平铺出来：双击或右键“连接”即可打开。</summary>
    public void ShowSavedConnections(IReadOnlyList<SavedConnection> saved)
    {
        _session = null;
        _roots.Clear();
        _connectionRows.Clear();
        if (saved.Count == 0)
        {
            _roots.Add(NewNode(SchemaNodeKind.Database, "数据库", "database", bold: true));
            _roots.Add(Placeholder("没有已保存的连接，点上方“连接”新建"));
            RebuildVisible();
            return;
        }

        foreach (var connection in saved.OrderBy(static c => c.Name, StringComparer.OrdinalIgnoreCase))
        {
            _roots.Add(CreateSavedNode(connection, connectOnExpand: true));
        }

        RebuildVisible();
    }

    /// <summary>
    /// 一条已保存的连接。展开即按保存的配置连接。当前已连上的那一条不挂占位，
    /// 由 <see cref="LoadAsync"/> 填结构。
    /// </summary>
    private SchemaNode CreateSavedNode(SavedConnection connection, bool connectOnExpand)
    {
        var node = NewNode(
            SchemaNodeKind.SavedConnection,
            connection.Name,
            null,
            glyph: ProviderBrand.View(connection.ProviderId, 16),
            tip: connection.Name);
        node.Saved = connection;
        node.Menu = BuildSavedMenu(connection);
        _connectionRows[connection.Name] = node;

        SetConnectionState(connection.Name, TreeConnectionState.Idle);

        if (!connectOnExpand)
        {
            return node;
        }

        node.Children.Add(Placeholder("正在连接…"));
        node.ChildrenLoader = async () =>
        {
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
        if (!_connectionRows.TryGetValue(name, out var node))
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

        if (node.StateDot is { } dot)
        {
            dot.Background = brush;
            ToolTip.SetTip(dot, tip);
        }

        if (node.LabelBlock is { } label)
        {
            label.Foreground = state == TreeConnectionState.Idle ? Palette.Muted : Palette.Text;
        }

        if (node.RowContainer is { } row)
        {
            ToolTip.SetTip(row, name + " · " + tip);
        }
    }

    /// <summary>展开是 async void，异常必须就地收住；否则断线时整个进程会退出。</summary>
    private async Task SafeLoadObjectsAsync(IDbSession session, ContainerInfo container, SchemaNode parent)
    {
        try
        {
            parent.Children.Clear();
            await LoadObjectsAsync(session, container, parent);
        }
        catch (Exception ex)
        {
            parent.Children.Add(FailureNode(
                parent,
                Describe(ex),
                () => SafeLoadObjectsAsync(session, container, parent)));
            RebuildVisible();
        }
    }

    private async Task SafeLoadObjectChildrenAsync(
        IDbSession session,
        ContainerInfo container,
        DbObject item,
        SchemaNode objectNode)
    {
        try
        {
            await LoadObjectChildrenAsync(session, container, item, objectNode);
        }
        catch (Exception ex)
        {
            objectNode.Children.Clear();
            objectNode.Children.Add(FailureNode(
                objectNode,
                Describe(ex),
                () => SafeLoadObjectChildrenAsync(session, container, item, objectNode)));
            RebuildVisible();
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
    private async Task LoadObjectsAsync(IDbSession session, ContainerInfo container, SchemaNode parent)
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
                parent.Children.Add(FailureNode(parent, "读取失败：" + ex.Message, () => SafeLoadObjectsAsync(session, container, parent)));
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
            var groupNode = NewNode(
                SchemaNodeKind.Group,
                GroupLabel(group.Key),
                GroupIcon(group.Key),
                count: groupItems.Length.ToString(),
                tip: GroupLabel(group.Key) + " · " + groupItems.Length + " 项");
            groupNode.GroupRef = new SchemaGroupRef(container.Name, group.Key);
            groupNode.ChildrenLoader = () => SafeLoadGroupObjectsAsync(session, container, groupItems, groupNode);
            parent.Children.Add(groupNode);
        }
    }

    private async Task SafeLoadGroupObjectsAsync(
        IDbSession session,
        ContainerInfo container,
        IReadOnlyList<DbObject> items,
        SchemaNode groupNode)
    {
        try
        {
            await LoadGroupObjectsAsync(session, container, items, groupNode);
        }
        catch (Exception ex)
        {
            groupNode.Children.Add(FailureNode(
                groupNode,
                Describe(ex),
                () => SafeLoadGroupObjectsAsync(session, container, items, groupNode)));
            RebuildVisible();
        }
    }

    /// <summary>展开类型分组：物化这一组的对象节点；列/键/索引仍留到对象展开时读取。</summary>
    private async Task LoadGroupObjectsAsync(
        IDbSession session,
        ContainerInfo container,
        IReadOnlyList<DbObject> items,
        SchemaNode groupNode)
    {
        foreach (var item in items.OrderBy(static o => o.Name))
        {
            var objectNode = NewNode(
                SchemaNodeKind.Object,
                item.Name,
                ObjectIcon(item.Kind),
                tip: GroupLabel(item.Kind) + " " + item.Name + " · " + container.Name);
            var reference = new ObjectRef(container.Name, item.Name, item.Kind);
            objectNode.ObjectRef = reference;
            objectNode.Menu = BuildObjectMenu(reference, session);

            // 序列和函数没有列可展开，直接在节点上留空，不给三角
            if (!IsQueryable(item.Kind))
            {
                groupNode.Children.Add(objectNode);
                continue;
            }

            // 展开时先给个占位，保证三角能点开，再异步载入真实内容
            objectNode.Children.Add(Placeholder("载入中…"));
            objectNode.ChildrenLoader = () => SafeLoadObjectChildrenAsync(session, container, item, objectNode);
            groupNode.Children.Add(objectNode);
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
        SchemaNode objectNode)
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
                objectNode.Children.Clear();
                objectNode.Children.Add(FailureNode(
                    objectNode,
                    "读取失败：" + ex.Message,
                    () => SafeLoadObjectChildrenAsync(session, container, item, objectNode)));
                return;
            }
        }

        objectNode.Children.Clear();

        var columnsGroup = NewNode(SchemaNodeKind.Group, "列", "column", count: columns.Count.ToString());
        foreach (var column in columns)
        {
            var label = column.Name + "  " + column.TypeName
                        + (column.IsPrimaryKey ? "  PK" : string.Empty)
                        + (column.Nullable ? string.Empty : "  NOT NULL");
            var columnNode = NewNode(
                SchemaNodeKind.Column,
                label,
                "column",
                tip: "列 " + column.Name + " · " + column.TypeName
                     + (column.IsPrimaryKey ? " · 主键" : string.Empty)
                     + (column.Nullable ? string.Empty : " · 非空"));
            columnNode.Menu = BuildColumnMenu(column.Name);
            columnsGroup.Children.Add(columnNode);
        }

        objectNode.Children.Add(columnsGroup);

        var keys = columns.Where(static c => c.IsPrimaryKey).ToArray();
        if (keys.Length > 0)
        {
            var keyGroup = NewNode(SchemaNodeKind.Key, "主键 (" + keys.Length + ")", "key");
            foreach (var key in keys)
            {
                keyGroup.Children.Add(NewNode(
                    SchemaNodeKind.Key,
                    key.Name + "  " + key.TypeName,
                    "column"));
            }

            objectNode.Children.Add(keyGroup);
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
            var foreignGroup = NewNode(
                SchemaNodeKind.ForeignKey,
                "外键",
                "link",
                count: foreignKeys.Count.ToString());
            foreach (var key in foreignKeys)
            {
                foreignGroup.Children.Add(NewNode(
                    SchemaNodeKind.ForeignKey,
                    key.Column + " → " + key.RefTable + "." + key.RefColumn,
                    "link"));
            }

            objectNode.Children.Add(foreignGroup);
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
            var indexGroup = NewNode(SchemaNodeKind.Index, "索引", "index", count: indexes.Count.ToString());
            foreach (var index in indexes)
            {
                var label = index.Name + "  (" + string.Join(", ", index.Columns) + ")"
                            + (index.IsPrimary ? "  PK" : index.IsUnique ? "  UNIQUE" : string.Empty);
                indexGroup.Children.Add(NewNode(SchemaNodeKind.Index, label, "index"));
            }

            objectNode.Children.Add(indexGroup);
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
    private static SchemaNode FailureNode(SchemaNode owner, string message, Func<Task> retry)
    {
        var node = NewNode(SchemaNodeKind.Placeholder, message, null, tip: message);
        node.Retry = () =>
        {
            owner.Children.Remove(node);
            try
            {
                _ = retry();
            }
            catch (Exception ex)
            {
                owner.Children.Add(FailureNode(owner, Describe(ex), retry));
            }
        };

        return node;
    }

    private static SchemaNode Placeholder(string text) =>
        NewNode(SchemaNodeKind.Placeholder, text, null, tip: text);

    private static SchemaNode NewNode(
        SchemaNodeKind kind,
        string text,
        string? icon,
        bool bold = false,
        Control? glyph = null,
        string? count = null,
        string? tip = null) =>
        new(kind, text, icon, glyph, count, tip, bold);
}
