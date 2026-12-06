using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace DataSurf.Desktop.Schema.Tree;

/// <summary>
/// 结构树分组面板：文件夹归类、对象归属、同级排序与缩进层级都在内存态模型上改。
/// 模型只保存在当前会话，重启不保留；主结构树的数据库目录层级不动。
/// </summary>
internal sealed class TreeGroupingPanel : Window
{
    private readonly TreeView _view = new();
    private readonly TreeGroupingModel _model = new();
    private readonly CheckBox _sortName = new() { Content = "按名称", IsChecked = true };
    private readonly CheckBox _sortType = new() { Content = "按类型" };
    private readonly CheckBox _foldersFirst = new() { Content = "文件夹置顶", IsChecked = true };

    private GroupNode? _selected;

    private TreeGroupingPanel()
    {
        Title = "结构树分组";
        Width = 460;
        Height = 560;
        MinWidth = 360;
        MinHeight = 420;
        Background = Palette.Background;

        var toolbar = BuildToolbar();
        _view.SelectionChanged += (_, _) => _selected = _view.SelectedItem as GroupNode;
        _view.DoubleTapped += (_, _) => { };

        var body = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(toolbar, Dock.Top);
        body.Children.Add(toolbar);
        body.Children.Add(_view);
        Content = body;

        _sortName.IsCheckedChanged += (_, _) => ApplyLayout();
        _sortType.IsCheckedChanged += (_, _) => ApplyLayout();
        _foldersFirst.IsCheckedChanged += (_, _) => ApplyLayout();
    }

    /// <summary>打开分组面板并载入结构树已加载对象。</summary>
    public static TreeGroupingPanel ShowFor(Window? owner, IEnumerable<ObjectRef> references)
    {
        var panel = new TreeGroupingPanel();
        panel._model.Load(references);
        panel.RenderModel();
        if (owner is not null)
        {
            panel.Show(owner);
        }
        else
        {
            panel.Show();
        }

        return panel;
    }

    /// <summary>自检用：分组模型本体。</summary>
    internal TreeGroupingModel ModelForTest => _model;

    /// <summary>自检用：当前选中节点。</summary>
    internal GroupNode? SelectedForTest => _selected;

    /// <summary>自检用：把指定节点设为选中并回写模型选择。</summary>
    internal void SelectForTest(GroupNode node) => _selected = node;

    /// <summary>ConfigureLayout：按当前勾选重排。</summary>
    internal void ApplyLayout()
    {
        var layout = new TreeGroupingLayout(
            _sortName.IsChecked == true,
            _sortType.IsChecked == true,
            _foldersFirst.IsChecked == true);
        _model.ApplyLayout(layout);
        RenderModel();
    }

    /// <summary>CreateNewFolder：在选中节点下（或根层级）新建文件夹。</summary>
    internal GroupNode CreateFolder(string title)
    {
        var parent = _selected is { IsFolder: true } ? _selected : null;
        var folder = _model.AddFolder(title, parent);
        RenderModel();
        return folder;
    }

    /// <summary>MoveToGroup：把选中对象归入指定文件夹。</summary>
    internal bool MoveSelectedToGroup(GroupNode folder) =>
        _selected is not null && _model.MoveToGroup(_selected, folder);

    /// <summary>ForestNodeMoveToTheTopLevelAction：选中节点移到顶层。</summary>
    internal void MoveSelectedToTopLevel()
    {
        if (_selected is not null)
        {
            _model.MoveToTopLevel(_selected);
            RenderModel();
        }
    }

    /// <summary>ForestNodeShiftUpAction：同级上移。</summary>
    internal bool ShiftSelectedUp() => _selected is not null && _model.ShiftUp(_selected) && RenderAndTrue();

    /// <summary>ForestNodeShiftDownAction：同级下移。</summary>
    internal bool ShiftSelectedDown() => _selected is not null && _model.ShiftDown(_selected) && RenderAndTrue();

    /// <summary>ForestNodeShiftLeftAction：降级到祖父层级。</summary>
    internal bool ShiftSelectedLeft() => _selected is not null && _model.ShiftLeft(_selected) && RenderAndTrue();

    /// <summary>ForestNodeShiftRightAction：缩进归入前一个文件夹。</summary>
    internal bool ShiftSelectedRight() => _selected is not null && _model.ShiftRight(_selected) && RenderAndTrue();

    private bool RenderAndTrue()
    {
        RenderModel();
        return true;
    }

    private Control BuildToolbar()
    {
        var up = new Button { Content = "上移", MinWidth = 64 };
        var down = new Button { Content = "下移", MinWidth = 64 };
        var left = new Button { Content = "降级", MinWidth = 64 };
        var right = new Button { Content = "归入", MinWidth = 64 };
        var top = new Button { Content = "顶层", MinWidth = 64 };
        var folder = new Button { Content = "新建文件夹", MinWidth = 80 };

        up.Click += (_, _) => ShiftSelectedUp();
        down.Click += (_, _) => ShiftSelectedDown();
        left.Click += (_, _) => ShiftSelectedLeft();
        right.Click += (_, _) => ShiftSelectedRight();
        top.Click += (_, _) => MoveSelectedToTopLevel();
        folder.Click += (_, _) =>
        {
            var name = "文件夹 " + (_model.Roots.Count(static n => n.IsFolder) + 1);
            CreateFolder(name);
        };

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(10, 8, 10, 6),
            Children = { up, down, left, right, top, folder, _sortName, _sortType, _foldersFirst },
        };
        return row;
    }

    private void RenderModel()
    {
        _view.ItemsSource = _model.Roots.Select(BuildItem).ToList();
    }

    private static TreeViewItem BuildItem(GroupNode node)
    {
        var item = new TreeViewItem
        {
            Header = node.Title,
            Tag = node,
            IsExpanded = true,
        };
        foreach (var child in node.Children)
        {
            item.Items.Add(BuildItem(child));
        }

        return item;
    }
}
