using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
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
/// 左侧结构树。拍平成单层缩进列表接虚拟化面板：连接后只建容器与类型分组行，
/// 对象、列/键/索引留到展开时物化；展开折叠只改模型的可见集合，只 realize 可见行。
/// </summary>
internal sealed partial class SchemaTree
{
    private readonly SchemaListBox _view;

    /// <summary>可见行集合：模型树按展开态拍平后的当前展示层，ListBox 只对这份集合 realize 行。</summary>
    private readonly ObservableCollection<SchemaNode> _visibleRows = new();

    /// <summary>当前 IDE 缩放百分比；外壳启动与改设置时落这个静态口径，节点新建与重排都按它换算。</summary>
    public static int ZoomPercent { get; set; } = UiScale.DefaultPercent;

    /// <summary>树节点行高基数（DIP），与既有行高口径一致。</summary>
    internal const double BaseRowHeight = 24;

    /// <summary>结构树每级缩进（DIP），对齐 DataGrip 实测每级净位移；箭头与图标作为整体按层级右移。</summary>
    internal const double IndentPerLevel = 18;

    private readonly Action<string> _report;
    private readonly Action<string, string> _openTable;
    private readonly Func<ObjectRef, Task> _openDefinition;
    private readonly Action<ObjectRef> _generateSelect;
    private readonly Action<ObjectRef>? _importData;
    private readonly Action<ObjectRef>? _editSchema;
    private readonly Action<DataSurf.Core.Actions.CustomAction, ObjectRef>? _runAction;
    private readonly Func<Task>? _reload;
    private readonly Func<SavedConnection, SchemaNode?, Task>? _connectSaved;
    private readonly Func<Task>? _disconnect;
    private readonly Func<string>? _databaseName;
    private readonly Func<SavedConnection, Task>? _editConnection;
    private readonly Func<SavedConnection, Task>? _chooseSchemas;
    private readonly Func<SavedConnection, Task>? _chooseDatabases;
    private readonly Func<SavedConnection, (int Shown, int Total)?>? _databaseFilterSummary;
    private readonly Func<SchemaSnapshot?>? _snapshotResolver;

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

    /// <summary>数据源行模型，按连接名索引。</summary>
    private readonly Dictionary<string, SchemaNode> _connectionRows = new(StringComparer.OrdinalIgnoreCase);

    private IDbSession? _session;

    /// <summary>容器对象清单缓存：首次展开容器时抓一次，树重建时复用；结构改写、强制重读或断开时清空。</summary>
    private readonly Dictionary<string, IReadOnlyList<DbObject>> _containerObjectCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>模型树根行；可见列表由这棵树按展开态拍平。</summary>
    private readonly List<SchemaNode> _roots = new();

    public SchemaTree(
        Action<string> report,
        Action<string, string> openTable,
        Func<ObjectRef, Task> openDefinition,
        Action<ObjectRef> generateSelect,
        Action<ObjectRef>? importData = null,
        Action<ObjectRef>? editSchema = null,
        Action<DataSurf.Core.Actions.CustomAction, ObjectRef>? runAction = null,
        Func<Task>? reload = null,
        Func<SavedConnection, SchemaNode?, Task>? connectSaved = null,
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

        _view = new SchemaListBox
        {
            Owner = this,
            Background = Palette.Surface,
            Focusable = true,
            ItemsSource = _visibleRows,
        };
        _view.ItemTemplate = new FuncDataTemplate<SchemaNode>((node, _) => BuildRowContent(node), true);
        InitializeRowState();

        // 双击挂在列表这一层而不是每个行上：模板会吃掉节点上的按下事件，
        // 逐行订阅时灵时不灵；挂在这里从事件源往上找行模型，稳定得多。
        _view.AddHandler(InputElement.DoubleTappedEvent, OnTreeDoubleTapped, RoutingStrategies.Bubble, true);
        // ListBoxItem 模板会吃掉右键，只挂 ContextMenu 属性在实机上不弹；这里统一在列表上接管。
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

    private readonly DispatcherTimer _typeSearchReset = new() { Interval = TimeSpan.FromSeconds(1.4) };
    private string _typeSearch = string.Empty;

    /// <summary>当前在树里选中的表/视图等对象；工具栏的 DDL、预览按钮靠它取目标。</summary>
    public ObjectRef? SelectedObject =>
        (_view.SelectedItem as SchemaNode)?.ObjectRef;

    /// <summary>列表宿主；外壳订阅选中变化、取选中项、设可见性与聚焦都走它。</summary>
    public ListBox View => _view;

    /// <summary>工具窗激活：把焦点交给树；有选中项时落到对应行容器上。</summary>
    internal void FocusTree()
    {
        _view.Focus();
        if (_view.SelectedItem is SchemaNode { RowContainer: { } item })
        {
            item.Focus();
        }
    }

    /// <summary>IDE 缩放变化后，把现存行的行高与字号按新系数重排；不重建数据。</summary>
    internal void ApplyZoom()
    {
        foreach (var node in _visibleRows)
        {
            ApplyNodeZoom(node);
        }
    }

    private static void ApplyNodeZoom(SchemaNode node)
    {
        // TODO(idezoom): 现存行的 FluentIcon 宽高在构造时按系数烤定，这里只回排行高与字号；
        // 若实测要求缩放后旧行图标同步变大，需先补 100% 基线图标尺寸依据，再按系数回改图标宽高。
        if (node.RowContainer is { } item)
        {
            item.MinHeight = node.RowHeight;
        }

        if (node.LabelBlock is { } label)
        {
            label.FontSize = node.LabelFontSize;
        }
    }

    /// <summary>已经加载出来的对象节点，全局搜索按这批建索引（未展开的层不在内）。</summary>
    public IEnumerable<ObjectRef> LoadedObjects()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var root in _roots)
        {
            foreach (var reference in Walk(root))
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

    private static IEnumerable<ObjectRef> Walk(SchemaNode node)
    {
        if (node.ObjectRef is { } reference)
        {
            yield return reference;
        }

        foreach (var child in node.Children)
        {
            foreach (var nested in Walk(child))
            {
                yield return nested;
            }
        }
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
        foreach (var root in _roots)
        {
            Visible(root, token, isRoot: true);
        }

        RebuildVisible();
        return FilterHitCount;

        bool Visible(SchemaNode node, string filter, bool isRoot)
        {
            var selfMatch = filter.Length == 0 || NameMatcher.Matches(node.Label, filter);
            var childMatch = false;
            foreach (var child in node.Children)
            {
                if (Visible(child, filter, isRoot: false))
                {
                    childMatch = true;
                }
            }

            var visible = isRoot || selfMatch || childMatch;
            node.IsFilterVisible = visible;
            if (filter.Length > 0 && selfMatch && !isRoot)
            {
                FilterHitCount++;
            }

            // 只展开容器与分组：展开对象节点会去拉列，搜索时不该顺手打一堆结构查询
            if (filter.Length > 0 && !isRoot && (selfMatch || childMatch) && node.ObjectRef is null)
            {
                node.IsExpanded = true;
            }

            return visible;
        }
    }

    /// <summary>停用 / 恢复数据源行的灰显：配置保留，只是节点变灰、状态点置灰。</summary>
    public void SetRowGrayed(string connectionName, bool grayed)
    {
        if (!_connectionRows.TryGetValue(connectionName, out var node))
        {
            return;
        }

        node.Grayed = grayed;
        if (node.LabelBlock is { } label)
        {
            label.Foreground = grayed ? Palette.Faint : Palette.Muted;
        }

        if (node.StateDot is { } dot)
        {
            dot.Background = Palette.Faint;
        }

        if (node.RowContainer is { } row)
        {
            ToolTip.SetTip(row, connectionName + (grayed ? " · 已停用" : string.Empty));
        }
    }

    /// <summary>树重建后按停用名单重新灰显对应数据源行。</summary>
    public void ApplyDeactivatedStates(IEnumerable<string> deactivated)
    {
        foreach (var name in deactivated)
        {
            SetRowGrayed(name, true);
        }
    }

    /// <summary>把模型树按当前展开态拍平到可见行集合；只对这份集合 realize 行控件。</summary>
    private void RebuildVisible()
    {
        _visibleRows.Clear();
        foreach (var root in _roots)
        {
            AppendVisible(root);
        }
    }

    private void AppendVisible(SchemaNode node)
    {
        if (!node.IsFilterVisible)
        {
            return;
        }

        _visibleRows.Add(node);
        if (!node.IsExpanded)
        {
            return;
        }

        foreach (var child in node.Children)
        {
            AppendVisible(child);
        }
    }

    private static IBrush RowTextBrush(SchemaNode node) => node.Kind switch
    {
        SchemaNodeKind.SavedConnection => node.Grayed ? Palette.Faint : Palette.Muted,
        SchemaNodeKind.Container or SchemaNodeKind.Group => Palette.Muted,
        SchemaNodeKind.Database => Palette.TextStrong,
        SchemaNodeKind.Object => Palette.Text,
        SchemaNodeKind.Placeholder => Palette.Faint,
        _ => Palette.Muted,
    };

    private static IBrush RowIconBrush(SchemaNode node) => node.Kind switch
    {
        SchemaNodeKind.Group => Palette.Muted,
        SchemaNodeKind.Placeholder => Palette.Faint,
        _ => Palette.Muted,
    };

    /// <summary>构造一行内容：缩进按层级算，箭头槽位 / 图标 / 标签 / 计数 / 标记点 / 选中条各归其位。</summary>
    private Control BuildRowContent(SchemaNode node)
    {
        var header = new Avalonia.Controls.Grid
        {
            Margin = new Thickness(node.Level * IndentPerLevel, 0, 0, 0),
            ColumnDefinitions = new ColumnDefinitions
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
            },
            VerticalAlignment = VerticalAlignment.Center,
        };

        var chevronPath = new Avalonia.Controls.Shapes.Path
        {
            Fill = Palette.Muted,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Data = ChevronGeometry(node.IsExpanded),
        };
        var chevron = new ToggleButton
        {
            Name = "PART_ExpandCollapseChevron",
            Width = 12,
            Height = 12,
            IsVisible = node.HasChildren,
            IsChecked = node.IsExpanded,
            Focusable = false,
            Margin = new Thickness(0),
            Content = chevronPath,
        };
        chevron.IsCheckedChanged += (_, _) => chevronPath.Data = ChevronGeometry(chevron.IsChecked == true);
        chevron.Click += (_, _) => _ = ToggleNodeAsync(node);

        var chevronContainer = new Panel
        {
            Margin = new Thickness(12, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Children = { chevron },
        };

        var presenter = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.IconTextGap,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var iconBox = UiScale.Apply(Tokens.IconSize, ZoomPercent);
        if (node.Glyph is { } glyph)
        {
            var glyphSlot = new Panel
            {
                Width = iconBox,
                Height = iconBox,
                VerticalAlignment = VerticalAlignment.Center,
            };
            DetachFromParent(glyph);
            glyphSlot.Children.Add(glyph);
            if (node.Kind == SchemaNodeKind.SavedConnection)
            {
                node.StateDot ??= new Border
                {
                    Width = 7,
                    Height = 7,
                    CornerRadius = new CornerRadius(Tokens.RadiusBrand),
                    Background = Palette.Faint,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Bottom,
                };
                DetachFromParent(node.StateDot);
                glyphSlot.Children.Add(node.StateDot);
            }

            presenter.Children.Add(glyphSlot);
        }
        else if (node.IconName is { } iconName)
        {
            presenter.Children.Add(Icons.View(iconName, iconBox, RowIconBrush(node)));
        }

        if (node.ColorDot is { } colorDot)
        {
            DetachFromParent(colorDot);
            presenter.Children.Add(colorDot);
        }

        var label = new TextBlock
        {
            Tag = "tree-label",
            Text = node.Label,
            FontSize = node.LabelFontSize,
            FontWeight = node.Bold ? FontWeight.SemiBold : FontWeight.Normal,
            Foreground = RowTextBrush(node),
            VerticalAlignment = VerticalAlignment.Center,
        };
        node.LabelBlock = label;
        presenter.Children.Add(label);

        if (node.Count is { } countText)
        {
            var countBlock = new Border
            {
                CornerRadius = new CornerRadius(Tokens.Radius),
                Padding = new Thickness(Tokens.Space2, 0, Tokens.Space2, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            var countTextBlock = new TextBlock
            {
                Tag = "tree-count",
                Text = countText,
                FontSize = UiScale.Apply(11, ZoomPercent),
                Foreground = Palette.Muted,
                VerticalAlignment = VerticalAlignment.Center,
            };
            countBlock.Child = countTextBlock;
            presenter.Children.Add(countBlock);
        }

        if (node.Kind == SchemaNodeKind.SavedConnection)
        {
            var badge = new Button
            {
                Padding = new Thickness(Tokens.Space2, 0, Tokens.Space2, 0),
                IsVisible = false,
            };
            var badgeText = new TextBlock
            {
                Tag = "tree-badge",
                FontSize = UiScale.Apply(11, ZoomPercent),
                Foreground = Palette.Muted,
                VerticalAlignment = VerticalAlignment.Center,
            };
            badge.Content = badgeText;
            badge.Click += (_, _) => OnFilterBadgeClick(node);
            node.FilterBadgeButton = badge;
            node.FilterBadgeText = badgeText;
            presenter.Children.Add(badge);
        }

        Avalonia.Controls.Grid.SetColumn(chevronContainer, 0);
        Avalonia.Controls.Grid.SetColumn(presenter, 1);
        header.Children.Add(chevronContainer);
        header.Children.Add(presenter);

        var bar = new Border
        {
            Width = 3,
            Background = Palette.Accent,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsHitTestVisible = false,
            IsVisible = false,
        };
        node.SelectionBar = bar;

        var root = new Avalonia.Controls.Grid
        {
            Background = Brushes.Transparent,
            Children = { bar, header },
        };
        ToolTip.SetTip(root, node.Tip);
        return root;
    }

    /// <summary>三角方向几何：收起朝右，展开朝下，口径对齐 Fluent TreeViewItem 箭头路径。</summary>
    private static Geometry ChevronGeometry(bool expanded) =>
        StreamGeometry.Parse(expanded
            ? "M0,1 L10,10 20,1 19,0 10,8 1,0 Z"
            : "M 1,0 10,10 l -9,10 -1,-1 L 8,10 -0,1 Z");

    /// <summary>把控件从当前视觉父级摘除；虚拟化行回收重建时避免把已父化控件重复挂进面板。</summary>
    private static void DetachFromParent(Control control)
    {
        if (control.GetVisualParent() is Panel panel)
        {
            panel.Children.Remove(control);
        }
    }

    /// <summary>筛选徽标点击：交给外壳打开对应数据源的筛选对话框。</summary>
    private void OnFilterBadgeClick(SchemaNode node)
    {
        if (node.Saved is { } saved)
        {
            _chooseSchemas?.Invoke(saved);
        }
    }

    /// <summary>虚拟化列表容器：行 realize / 回收时挂接与清出行态引用。</summary>
    private sealed class SchemaListBox : ListBox
    {
        public required SchemaTree Owner { get; init; }

        // 子类不另起样式键：沿用 ListBox 的 Fluent 模板与虚拟化面板，避免主题按派生类型查找落空。
        protected override Type StyleKeyOverride => typeof(ListBox);

        protected override void PrepareContainerForItemOverride(Control container, object? item, int index)
        {
            base.PrepareContainerForItemOverride(container, item, index);
            if (container is ListBoxItem listItem && item is SchemaNode node)
            {
                Owner.AttachRowState(listItem, node);
            }
        }

        protected override void ClearContainerForItemOverride(Control container)
        {
            if (container is ListBoxItem listItem && listItem.DataContext is SchemaNode node)
            {
                Owner.DetachRowState(listItem, node);
            }

            base.ClearContainerForItemOverride(container);
        }
    }
}

/// <summary>结构树一行的层级类型；拍平到虚拟化列表后，缩进与是否展开三角都由它推导。</summary>
internal enum SchemaNodeKind
{
    SavedConnection,
    Database,
    Container,
    Group,
    Object,
    Column,
    Key,
    ForeignKey,
    Index,
    Role,
    Placeholder,
}

/// <summary>
/// 结构树的非可视行模型：容器 / 分组 / 对象 / 子节点统一拍成一行，
/// 展开折叠只改这份模型的可见集合，列表只对 realize 出来的行建控件。
/// </summary>
internal sealed class SchemaNode
{
    public SchemaNode(
        SchemaNodeKind kind,
        string label,
        string? iconName = null,
        Control? glyph = null,
        string? count = null,
        string? tip = null,
        bool bold = false)
    {
        Kind = kind;
        Label = label;
        IconName = iconName;
        Glyph = glyph;
        Count = count;
        Tip = tip ?? label;
        Bold = bold;
    }

    /// <summary>行层级类型。</summary>
    public SchemaNodeKind Kind { get; }

    /// <summary>显示名。</summary>
    public string Label { get; }

    /// <summary>图标语义名；<see cref="Glyph"/> 优先时忽略。</summary>
    public string? IconName { get; }

    /// <summary>连接品牌字形（已构造好的控件），用于数据源行。</summary>
    public Control? Glyph { get; }

    /// <summary>计数徽标文本，为空不画。</summary>
    public string? Count { get; }

    /// <summary>行提示。</summary>
    public string Tip { get; }

    /// <summary>是否加粗。</summary>
    public bool Bold { get; }

    /// <summary>对象身份；对象行回读选中态靠它。</summary>
    public ObjectRef? ObjectRef { get; set; }

    /// <summary>模式身份；容器行使用。</summary>
    public SchemaRef? SchemaRef { get; set; }

    /// <summary>类型分组身份；分组行使用。</summary>
    public SchemaGroupRef? GroupRef { get; set; }

    /// <summary>已保存连接身份；数据源行使用。</summary>
    public SavedConnection? Saved { get; set; }

    /// <summary>容器信息；容器行使用。</summary>
    public ContainerInfo? Container { get; set; }

    /// <summary>父节点；根节点为 <see langword="null"/>。</summary>
    public SchemaNode? Parent { get; set; }

    /// <summary>子节点；按需加载前为空。</summary>
    public List<SchemaNode> Children { get; } = new();

    /// <summary>当前是否展开。</summary>
    public bool IsExpanded { get; set; }

    /// <summary>子节点是否已经加载过。</summary>
    public bool IsLoaded { get; set; }

    /// <summary>过滤后是否可见；空过滤时恒为真。</summary>
    public bool IsFilterVisible { get; set; } = true;

    /// <summary>展开时触发的按需加载器；为空表示叶子行。</summary>
    public Func<Task>? ChildrenLoader { get; set; }

    /// <summary>失败行的重试动作；为空表示普通行。</summary>
    public Action? Retry { get; set; }

    /// <summary>是否可展开：连接 / 库 / 容器 / 分组 / 对象 / 角色行有子层。</summary>
    public bool HasChildren => Kind is
        SchemaNodeKind.SavedConnection or SchemaNodeKind.Database or SchemaNodeKind.Container
        or SchemaNodeKind.Group or SchemaNodeKind.Object or SchemaNodeKind.Role;

    // --- 行模板物化后回填的控件引用，供状态回写，不参与模型等价性判断。 ---

    /// <summary> realize 出来的列表项容器。</summary>
    public ListBoxItem? RowContainer { get; set; }

    /// <summary>数据源状态点。</summary>
    public Border? StateDot { get; set; }

    /// <summary>标签文本块。</summary>
    public TextBlock? LabelBlock { get; set; }

    /// <summary>数据源筛选徽标按钮。</summary>
    public Button? FilterBadgeButton { get; set; }

    /// <summary>筛选徽标文本。</summary>
    public TextBlock? FilterBadgeText { get; set; }

    /// <summary>对象标记色圆点。</summary>
    public Border? ColorDot { get; set; }

    /// <summary>左缘选中高亮条（3px）。</summary>
    public Border? SelectionBar { get; set; }

    /// <summary>该行右键菜单（壳 + Opening 一次性填充）。</summary>
    public ContextMenu? Menu { get; set; }

    /// <summary>停用 / 恢复数据源行的灰显态。</summary>
    public bool Grayed { get; set; }

    /// <summary>层级深度，根为 0。</summary>
    public int Level => Parent?.Level + 1 ?? 0;

    /// <summary>当前缩放下的行高（DIP）。</summary>
    public double RowHeight => UiScale.Apply(SchemaTree.BaseRowHeight, SchemaTree.ZoomPercent);

    /// <summary>当前缩放下的标签字号。</summary>
    public double LabelFontSize => UiScale.Apply(13, SchemaTree.ZoomPercent);
}
