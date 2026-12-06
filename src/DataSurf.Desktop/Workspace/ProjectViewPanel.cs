using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Schema;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Workspace;

/// <summary>
/// 对象 / 项目视图面板：连接 → schema → 表 / 视图 / 例程的树形导航。
/// 取数复用会话目录查询（<see cref="IDbSession.GetContainersAsync"/> 与
/// <see cref="IDbSession.GetObjectsAsync"/>），不另写一套对象 SQL；
/// 双击表 / 视图走既有数据页路径，双击例程走既有 DDL 预览路径。
/// </summary>
internal sealed class ProjectViewPanel : Border
{
    private readonly Action<string, string> _openTable;
    private readonly Action<ObjectRef> _openDefinition;
    private readonly Action<string>? _openDdlInConsole;
    private readonly Action<string> _report;

    private readonly ProjectViewModel _viewModel = new();
    private readonly TreeView _view = new();
    private readonly TextBox _filter = new() { PlaceholderText = Ui.T("Filter Object Name Wildcard") };
    private readonly TextBlock _summary = new();
    private readonly Dictionary<ProjectNode, TreeViewItem> _items = new();

    private IDbSession? _session;
    private string? _connectionName;
    private IReadOnlyList<SavedConnection> _saved = Array.Empty<SavedConnection>();

    /// <summary>用户关掉面板时触发，供外壳同步菜单勾选。</summary>
    public event Action? Closed;

    /// <summary>面板打开时请外壳把当前会话快照喂进来；外壳回调里再调 <see cref="LoadAsync"/>。</summary>
    public event Action? EnsureLoaded;

    public ProjectViewPanel(
        Action<string, string> openTable,
        Action<ObjectRef> openDefinition,
        Action<string> report,
        Action<string>? openDdlInConsole = null)
    {
        _openTable = openTable;
        _openDefinition = openDefinition;
        _report = report;
        _openDdlInConsole = openDdlInConsole;

        Width = 300;
        IsVisible = false;
        Background = Palette.Surface;
        BorderBrush = Palette.Border;
        BorderThickness = new Thickness(1, 0, 0, 0);

        _view.Background = Brushes.Transparent;
        _view.SelectionChanged += (_, _) => OnSelectionChanged();
        _view.AddHandler(InputElement.DoubleTappedEvent, OnDoubleTapped, RoutingStrategies.Bubble);
        _view.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        _view.AddHandler(Control.ContextRequestedEvent, OnContextRequested, RoutingStrategies.Tunnel);

        _filter.TextChanged += (_, _) => ApplyFilter(_filter.Text);
        _summary.FontSize = 11;
        _summary.Foreground = Palette.Faint;
        _summary.Margin = new Thickness(12, 4, 12, 6);
        _summary.TextTrimming = TextTrimming.CharacterEllipsis;

        var body = new DockPanel();
        var header = BuildHeader();
        DockPanel.SetDock(header, Dock.Top);
        body.Children.Add(header);
        var toolbar = BuildToolbar();
        DockPanel.SetDock(toolbar, Dock.Top);
        body.Children.Add(toolbar);
        DockPanel.SetDock(_filter, Dock.Top);
        body.Children.Add(_filter);
        DockPanel.SetDock(_summary, Dock.Bottom);
        body.Children.Add(_summary);
        body.Children.Add(_view);

        Child = body;
    }

    private Control BuildHeader()
    {
        var title = new TextBlock
        {
            Text = Ui.T("Project View"),
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var close = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("close", 14, Palette.Muted),
            VerticalAlignment = VerticalAlignment.Center,
        };
        close.Click += (_, _) => HidePanel();

        var header = new DockPanel { Margin = new Thickness(12, 8, 6, 4), LastChildFill = false };
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        header.Children.Add(title);
        return header;
    }

    private Control BuildToolbar()
    {
        var refresh = ToolButton("refresh", Ui.T("Refresh Metadata"), () => _ = RefreshAsync());
        var expandAll = ToolButton("expand-all", Ui.T("Expand All"), ExpandAll);
        var collapseAll = ToolButton("collapse-all", Ui.T("Collapse All"), CollapseAll);
        var hideEmpty = ToggleToolButton("filter", Ui.T("Hide Empty Schema"), () => HideEmptySchemas, value => SetHideEmptySchemas(value));
        var sortName = ToolButton("sort-up", Ui.T("Sort by Name"), () => SetSortMode(ProjectSortMode.Name));
        var sortType = ToolButton("sort-down", Ui.T("Sort by Type"), () => SetSortMode(ProjectSortMode.Type));
        var options = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("more", 14, Palette.Muted),
            Flyout = BuildOptionsFlyout(),
        };
        ToolTip.SetTip(options, Ui.T("View Options"));

        var bar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            Margin = new Thickness(8, 0, 8, 4),
            Children = { refresh, expandAll, collapseAll, hideEmpty, sortName, sortType, options },
        };
        return bar;
    }

    private MenuFlyout BuildOptionsFlyout()
    {
        var flyout = new MenuFlyout();
        flyout.Items.Add(ToggleItem("Hide Empty Schema", () => HideEmptySchemas, SetHideEmptySchemas));
        flyout.Items.Add(ToggleItem("Pin Containers", () => FoldersAlwaysOnTop, SetFoldersAlwaysOnTop));
        flyout.Items.Add(ToggleItem("Follow Selection Source", () => AutoscrollToSource, SetAutoscrollToSource));
        flyout.Items.Add(ToggleItem("Write Back Selection from Source", () => AutoscrollFromSource, SetAutoscrollFromSource));
        flyout.Items.Add(ToggleItem("Single-Click Expand Directory", () => OpenDirectoriesWithSingleClick, SetOpenDirectoriesWithSingleClick));
        return flyout;
    }

    private static MenuItem ToggleItem(string key, Func<bool> state, Action<bool> onChange)
    {
        var item = new MenuItem { Header = (state() ? "✓ " : string.Empty) + Ui.T(key) };
        item.Click += (_, _) =>
        {
            var next = !state();
            onChange(next);
            item.Header = (next ? "✓ " : string.Empty) + Ui.T(key);
        };
        return item;
    }

    private static Button ToolButton(string icon, string tip, Action onClick)
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View(icon, 14, Palette.Muted),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(button, tip);
        button.Click += (_, _) => onClick();
        return button;
    }

    private static ToggleButton ToggleToolButton(string icon, string tip, Func<bool> state, Action<bool> onChange)
    {
        var button = new ToggleButton
        {
            Classes = { "icon" },
            Content = Icons.View(icon, 14, Palette.Muted),
            IsChecked = state(),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(button, tip);
        button.IsCheckedChanged += (_, _) => onChange(button.IsChecked == true);
        return button;
    }

    /// <summary>面板当前是否可见。</summary>
    public bool IsOpen => IsVisible;

    /// <summary>打开面板、刷新树并把焦点交给过滤框。</summary>
    public void ShowPanel()
    {
        IsVisible = true;
        EnsureLoaded?.Invoke();
        if (_viewModel.Roots.Count == 0 && _session is not null)
        {
            _ = LoadAsync(_session, _connectionName, _saved);
        }

        _filter.Focus();
    }

    /// <summary>关闭面板并触发 <see cref="Closed"/>。</summary>
    public void HidePanel()
    {
        IsVisible = false;
        Closed?.Invoke();
    }

    // ------------------------------------------------------------------ 数据装配

    /// <summary>载入当前会话的连接、schema 与对象节点。</summary>
    public async Task LoadAsync(IDbSession? session, string? connectionName, IReadOnlyList<SavedConnection> saved)
    {
        _session = session;
        _connectionName = connectionName;
        _saved = saved ?? Array.Empty<SavedConnection>();
        {
            _viewModel.Roots.Clear();
            _items.Clear();
            _view.Items.Clear();

            if (session is null)
            {
                _view.Items.Add(LeafNode(Ui.T("Not Connected"), Palette.Muted));
                _summary.Text = Ui.T("Connect To Browse Objects");
                return;
            }

            var root = new ProjectNode(ProjectNodeKind.Connection, connectionName ?? session.Descriptor.DisplayName);
            _viewModel.Roots.Add(root);
            var rootItem = BuildNodeItem(root);
            _view.Items.Add(rootItem);
            root.IsExpanded = true;
            rootItem.IsExpanded = true;

            IReadOnlyList<ContainerInfo> containers;
            try
            {
                containers = await session.GetContainersAsync(CancellationToken.None);
            }
            catch (ProviderException ex)
            {
                _report(Ui.T("Schema Read Failed", ex.Message));
                _view.Items.Add(LeafNode(Ui.T("Read Failed", ex.Message), Palette.Error));
                return;
            }

            foreach (var container in containers.OrderBy(static c => c.Name, StringComparer.OrdinalIgnoreCase))
            {
                var schemaNode = new ProjectNode(ProjectNodeKind.Schema, container.Name, container.Name);
                root.Children.Add(schemaNode);
                var schemaItem = BuildNodeItem(schemaNode);
                rootItem.Items.Add(schemaItem);

                IReadOnlyList<DbObject> objects;
                try
                {
                    objects = await session.GetObjectsAsync(container.Name, CancellationToken.None);
                }
                catch (ProviderException ex)
                {
                    schemaItem.Items.Add(LeafNode(Ui.T("Read Failed", ex.Message), Palette.Error));
                    continue;
                }

                foreach (var item in objects)
                {
                    var kind = ProjectViewModel.Classify(item.Kind);
                    var objectNode = new ProjectNode(kind, item.Name, container.Name, item.Name, item.Kind);
                    schemaNode.Children.Add(objectNode);
                    schemaItem.Items.Add(BuildNodeItem(objectNode));
                }
            }

            ApplyHideEmptySchemas();
            _viewModel.SortAll();
            RefreshVisibility();
            _summary.Text = Ui.T("Schema Object Summary", root.Children.Count, CountObjects(root));
        }
    }

    /// <summary>强制刷新：重读目录元数据，不重连。</summary>
    public Task RefreshAsync() => LoadAsync(_session, _connectionName, _saved);

    // ------------------------------------------------------------------ 树动作本体

    /// <summary>全部折叠到连接层。</summary>
    public void CollapseAll() => SetExpanded(_view.Items, expand: false);

    /// <summary>展开连接与 schema 层；对象节点是叶子，不再下钻。</summary>
    public void ExpandAll() => SetExpanded(_view.Items, expand: true);

    /// <summary>按名定位：展开祖先链并选中命中节点，返回是否找到。</summary>
    public bool LocateByName(string name)
    {
        var node = _viewModel.FindByName(name);
        if (node is null || !_items.TryGetValue(node, out var item))
        {
            return false;
        }

        ExpandAncestors(node);
        item.IsSelected = true;
        item.BringIntoView();
        return true;
    }

    /// <summary>把编辑器当前对象回写到树选中（AutoscrollFromSource 本体）。</summary>
    public bool SyncFromDocument(string? container, string? objectName)
    {
        if (string.IsNullOrEmpty(objectName))
        {
            return false;
        }

        var node = container is null
            ? _viewModel.FindByName(objectName)
            : _viewModel.FindObject(container, objectName);
        if (node is null || !_items.TryGetValue(node, out var item))
        {
            return false;
        }

        ExpandAncestors(node);
        item.IsSelected = true;
        item.BringIntoView();
        return true;
    }

    /// <summary>编辑选中对象的源定义：取 DDL 文本交控制台打开（ProjectViewEditSource 本体）。</summary>
    public async Task EditSelectedSourceAsync()
    {
        var node = SelectedNode();
        if (node?.ObjectName is null || _session is null)
        {
            _report(Ui.T("Select An Object First"));
            return;
        }

        string? ddl;
        try
        {
            ddl = await SchemaDefinition.GetAsync(
                _session, node.Container ?? string.Empty, node.ObjectName, node.RawKind ?? node.Kind.ToString(), CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            _report(Ui.T("Ddl Read Failed", ex.Message));
            return;
        }

        if (string.IsNullOrWhiteSpace(ddl))
        {
            _report(Ui.T("No Readable Definition", node.Name));
            return;
        }

        _openDdlInConsole?.Invoke(ddl);
        _report(Ui.T("Opened Definition in Console", node.Name));
    }

    // ------------------------------------------------------------------ 选项开关本体

    public bool HideEmptySchemas => _viewModel.Options.HideEmptySchemas;

    public bool FoldersAlwaysOnTop => _viewModel.Options.FoldersAlwaysOnTop;

    public bool AutoscrollToSource => _viewModel.Options.AutoscrollToSource;

    public bool AutoscrollFromSource => _viewModel.Options.AutoscrollFromSource;

    public bool OpenDirectoriesWithSingleClick => _viewModel.Options.OpenDirectoriesWithSingleClick;

    public ProjectSortMode SortMode => _viewModel.Options.SortMode;

    public void SetHideEmptySchemas(bool value)
    {
        _viewModel.Options.HideEmptySchemas = value;
        ApplyHideEmptySchemas();
        RefreshVisibility();
    }

    public void SetFoldersAlwaysOnTop(bool value)
    {
        _viewModel.Options.FoldersAlwaysOnTop = value;
        _viewModel.SortAll();
    }

    public void SetAutoscrollToSource(bool value) => _viewModel.Options.AutoscrollToSource = value;

    public void SetAutoscrollFromSource(bool value) => _viewModel.Options.AutoscrollFromSource = value;

    public void SetOpenDirectoriesWithSingleClick(bool value) => _viewModel.Options.OpenDirectoriesWithSingleClick = value;

    public void SetSortMode(ProjectSortMode mode)
    {
        _viewModel.Options.SortMode = mode;
        _viewModel.SortAll();
    }

    // ------------------------------------------------------------------ 选中与激活

    private ProjectNode? SelectedNode() =>
        _view.SelectedItem is TreeViewItem { Tag: ProjectNode node } ? node : null;

    private void OnSelectionChanged()
    {
        if (_viewModel.Options.AutoscrollToSource)
        {
            ActivateSelected();
        }
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e) => ActivateSelected();

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ActivateSelected();
            e.Handled = true;
        }
    }

    /// <summary>激活选中节点：表 / 视图开数据页，例程与其他对象开 DDL 预览。</summary>
    private void ActivateSelected()
    {
        var node = SelectedNode();
        if (node is null)
        {
            return;
        }

        if (node.Kind is ProjectNodeKind.Table or ProjectNodeKind.View)
        {
            _openTable(node.Container ?? string.Empty, node.Name);
            return;
        }

        OpenSelectedDefinition();
    }

    /// <summary>例程 / 其他对象：走外壳挂接的 DDL 预览路径。</summary>
    private void OpenSelectedDefinition()
    {
        var node = SelectedNode();
        if (node is null)
        {
            return;
        }

        _openDefinition(new ObjectRef(node.Container ?? string.Empty, node.Name, node.RawKind ?? node.Kind.ToString()));
    }

    private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (SelectedNode() is null)
        {
            return;
        }

        var open = new MenuItem { Header = Ui.T("Open") };
        open.Click += (_, _) => ActivateSelected();
        var ddl = new MenuItem { Header = Ui.T("View DDL…") };
        ddl.Click += (_, _) => OpenSelectedDefinition();
        var edit = new MenuItem { Header = Ui.T("Edit Source Definition…") };
        edit.Click += (_, _) => _ = EditSelectedSourceAsync();
        var copy = new MenuItem { Header = Ui.T("Copy Name") };
        copy.Click += async (_, _) =>
        {
            var node = SelectedNode();
            if (node is not null)
            {
                await ClipboardText.SetAsync(_view, node.Name);
            }
        };

        _view.ContextMenu = new ContextMenu { Items = { open, ddl, edit, copy } };
    }

    private void OnItemPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!_viewModel.Options.OpenDirectoriesWithSingleClick)
        {
            return;
        }

        if (sender is TreeViewItem { Tag: ProjectNode { IsContainer: true } item })
        {
            item.IsExpanded = !item.IsExpanded;
        }
    }

    // ------------------------------------------------------------------ 过滤与可见性

    private void ApplyFilter(string? pattern)
    {
        var visible = _viewModel.ApplyFilter(pattern);
        RefreshVisibility();
        _summary.Text = Ui.T("Objects Filtered Summary", visible);
    }

    private void ApplyHideEmptySchemas()
    {
        if (!_viewModel.Options.HideEmptySchemas)
        {
            return;
        }

        foreach (var root in _viewModel.Roots)
        {
            root.Children.RemoveAll(static schema => schema.Children.Count == 0);
        }
    }

    private void RefreshVisibility()
    {
        foreach (var node in _viewModel.Roots.SelectMany(Walk))
        {
            if (_items.TryGetValue(node, out var item))
            {
                item.IsVisible = node.Visible;
                if (node.Visible && !node.IsContainer)
                {
                    continue;
                }

                if (node.Visible && node.Children.Count > 0)
                {
                    item.IsExpanded = true;
                }
            }
        }
    }

    // ------------------------------------------------------------------ 节点构建

    private TreeViewItem BuildNodeItem(ProjectNode node)
    {
        var item = new TreeViewItem { Header = BuildHeader(node), Tag = node };
        item.PointerPressed += OnItemPointerPressed;
        _items[node] = item;
        ToolTip.SetTip(item, node.Name);
        return item;
    }

    private static StackPanel BuildHeader(ProjectNode node)
    {
        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            Margin = new Thickness(2, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };

        header.Children.Add(Icons.View(KindIcon(node.Kind), 15, BrushFor(node.Kind)));
        header.Children.Add(new TextBlock
        {
            Text = node.Name,
            FontSize = 13,
            Foreground = Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return header;
    }

    private static TreeViewItem LeafNode(string text, IBrush brush)
    {
        var item = new TreeViewItem();
        item.Header = new TextBlock
        {
            Text = text,
            FontSize = 12,
            Foreground = brush,
            Margin = new Thickness(6, 4, 0, 0),
        };
        return item;
    }

    private static string KindIcon(ProjectNodeKind kind) => kind switch
    {
        ProjectNodeKind.Connection => "database",
        ProjectNodeKind.Schema => "folder",
        ProjectNodeKind.Table => "table",
        ProjectNodeKind.View => "view",
        ProjectNodeKind.Routine => "function",
        _ => "file-text",
    };

    private static IBrush BrushFor(ProjectNodeKind kind) => kind switch
    {
        ProjectNodeKind.Table => Palette.Text,
        ProjectNodeKind.View => Palette.Text,
        ProjectNodeKind.Routine => Palette.Text,
        ProjectNodeKind.Schema => Palette.Muted,
        ProjectNodeKind.Connection => Palette.TextStrong,
        _ => Palette.Muted,
    };

    private static void SetExpanded(IEnumerable<object?> items, bool expand)
    {
        foreach (var entry in items)
        {
            if (entry is not TreeViewItem node)
            {
                continue;
            }

            node.IsExpanded = expand;
            SetExpanded(node.Items, expand);
        }
    }

    private void ExpandAncestors(ProjectNode node)
    {
        var trail = Ancestors(node);
        foreach (var ancestor in trail)
        {
            if (_items.TryGetValue(ancestor, out var item))
            {
                item.IsExpanded = true;
            }
        }
    }

    private List<ProjectNode> Ancestors(ProjectNode node)
    {
        var trail = new List<ProjectNode>();
        var current = node;
        while (current is not null)
        {
            trail.Add(current);
            current = _viewModel.Roots.SelectMany(Walk)
                .FirstOrDefault(candidate => candidate.Children.Contains(current));
        }

        trail.Reverse();
        return trail;
    }

    private static int CountObjects(ProjectNode node)
    {
        var count = node.IsContainer ? 0 : 1;
        foreach (var child in node.Children)
        {
            count += CountObjects(child);
        }

        return count;
    }

    private static IEnumerable<ProjectNode> Walk(ProjectNode node)
    {
        yield return node;
        foreach (var child in node.Children)
        {
            foreach (var nested in Walk(child))
            {
                yield return nested;
            }
        }
    }

    // ------------------------------------------------------------------ 自检回读

    internal int RootCountForTest => _viewModel.Roots.Count;

    internal int NodeCountForTest => _viewModel.Roots.Sum(static root => Walk(root).Count());

    internal int VisibleObjectCountForTest => _viewModel.VisibleObjectCount();

    internal string? SelectedObjectNameForTest => SelectedNode()?.Name;

    internal ProjectNode? SelectedNodeForTest => SelectedNode();

    internal bool FilterFocusedForTest => _filter.IsFocused;

    internal int ApplyFilterForTest(string text)
    {
        _filter.Text = text;
        return _viewModel.ApplyFilter(text);
    }

    internal bool LocateForTest(string name) => LocateByName(name);

    internal Task RefreshForTestAsync() => RefreshAsync();

    internal Task EditSelectedSourceForTestAsync() => EditSelectedSourceAsync();

    internal void ActivateSelectedForTest() => ActivateSelected();

    internal ProjectNode? FirstNodeForTest(Func<ProjectNode, bool> predicate) =>
        _viewModel.Roots.SelectMany(Walk).FirstOrDefault(predicate);

    /// <summary>自检：当前是否所有节点都处于收起状态。</summary>
    internal bool AllCollapsedForTest => !AnyExpanded(_view.Items);

    /// <summary>自检：容器节点是否全部展开。</summary>
    internal bool ContainersExpandedForTest => AllContainersExpanded(_view.Items);

    private static bool AnyExpanded(IEnumerable<object?> items)
    {
        foreach (var entry in items)
        {
            if (entry is not TreeViewItem node)
            {
                continue;
            }

            if (node.IsExpanded || AnyExpanded(node.Items))
            {
                return true;
            }
        }

        return false;
    }

    private static bool AllContainersExpanded(IEnumerable<object?> items)
    {
        foreach (var entry in items)
        {
            if (entry is not TreeViewItem node)
            {
                continue;
            }

            if (node.Tag is ProjectNode { IsContainer: true } && !node.IsExpanded)
            {
                return false;
            }

            if (!AllContainersExpanded(node.Items))
            {
                return false;
            }
        }

        return true;
    }
}
