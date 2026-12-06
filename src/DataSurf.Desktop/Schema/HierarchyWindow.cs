using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema;

/// <summary>层次视图种类：调用层次（例程/对象依赖上下游）与类型层次（子类型/父类型）。</summary>
internal enum HierarchyKind
{
    Call,
    Type,
}

/// <summary>层次方向：上游（谁依赖我）/下游（我依赖谁）/双向。</summary>
internal enum HierarchyDirection
{
    Both,
    Upstream,
    Downstream,
}

/// <summary>
/// 对象依赖/引用层次窗口：以当前对象为根，分上游（引用者）与下游（被引用）两棵子树。
/// 数据全部来自 <see cref="SchemaDependencies"/> 真实系统目录；目录不覆盖的方言如实提示，
/// 不列空树冒充实现。双击表/视图节点交回外壳打开数据页。
/// </summary>
internal sealed class HierarchyWindow : Window
{
    private readonly Action<string, string>? _openTable;
    private readonly IDbSession _session;
    private readonly ObjectRef _root;
    private readonly TreeView _tree = new();
    private readonly TextBlock _status = new();
    private readonly TextBlock _textHint;
    private IReadOnlyList<HierarchyNode> _upstream = Array.Empty<HierarchyNode>();
    private IReadOnlyList<HierarchyNode> _downstream = Array.Empty<HierarchyNode>();
    private bool _unsupported;

    internal HierarchyWindow(
        Action<string, string>? openTable,
        IDbSession session,
        ObjectRef root,
        HierarchyKind kind,
        HierarchyDirection direction)
    {
        _openTable = openTable;
        _session = session;
        _root = root;

        Title = (kind == HierarchyKind.Call ? "调用层次" : "类型层次") + " · " + root.Name;
        Width = 720;
        Height = 520;
        MinWidth = 480;
        MinHeight = 320;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _status.FontSize = 11;
        _status.Foreground = Palette.Muted;
        _status.Margin = new Thickness(12, 10, 12, 4);
        _textHint = new TextBlock
        {
            FontSize = 11,
            Foreground = Palette.Faint,
            Margin = new Thickness(12, 0, 12, 8),
            TextWrapping = TextWrapping.Wrap,
            Text = kind == HierarchyKind.Call
                ? "上游：哪些例程/视图依赖当前例程；下游：当前例程引用了哪些对象。"
                : "子类型（上游）：哪些对象依赖当前对象；父类型（下游）：当前对象依赖了哪些对象。",
        };

        _tree.Background = Brushes.Transparent;
        _tree.DoubleTapped += OnDoubleTapped;

        var rootPanel = new DockPanel();
        DockPanel.SetDock(_status, Dock.Top);
        DockPanel.SetDock(_textHint, Dock.Top);
        rootPanel.Children.Add(_status);
        rootPanel.Children.Add(_textHint);
        rootPanel.Children.Add(_tree);
        Content = rootPanel;

        Opened += async (_, _) => await LoadAsync(direction);
    }

    /// <summary>自检用构造：不挂外壳打开回调，只回读节点与提示文案。</summary>
    internal static HierarchyWindow ForTest(
        IDbSession session,
        ObjectRef root,
        HierarchyKind kind,
        HierarchyDirection direction) =>
        new(null, session, root, kind, direction);

    internal IReadOnlyList<HierarchyNode> UpstreamForTest => _upstream;

    internal IReadOnlyList<HierarchyNode> DownstreamForTest => _downstream;

    internal bool IsUnsupportedForTest => _unsupported;

    internal string? StatusTextForTest => _status.Text;

    /// <summary>自检用：异步加载一次层次数据。</summary>
    internal Task LoadForTestAsync(HierarchyDirection direction) => LoadAsync(direction);

    private async Task LoadAsync(HierarchyDirection direction)
    {
        if (!SchemaDependencies.SupportsCatalog(_session.Dialect))
        {
            _unsupported = true;
            _status.Text = "当前方言不提供对象依赖目录查询，层次视图不可用。";
            _tree.ItemsSource = null;
            return;
        }

        IReadOnlyList<DependencyEntry> entries;
        try
        {
            entries = await SchemaDependencies.LoadAsync(
                _session,
                _root.Container,
                _root.Name,
                _root.Kind,
                CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            _status.Text = "读取依赖目录失败：" + ex.Message;
            return;
        }

        _upstream = HierarchyModel.Upstream(entries);
        _downstream = HierarchyModel.Downstream(entries);
        BuildTree(direction);
        _status.Text = "上游（谁引用我） " + _upstream.Count + " · 下游（我引用谁） " + _downstream.Count;
    }

    private void BuildTree(HierarchyDirection direction)
    {
        var rootItem = new TreeViewItem
        {
            Header = new TextBlock
            {
                Text = _root.Name + " (" + _root.Kind + ")",
                FontWeight = FontWeight.SemiBold,
            },
            Tag = _root,
            IsExpanded = true,
        };

        if (direction is HierarchyDirection.Both or HierarchyDirection.Upstream)
        {
            rootItem.Items.Add(BuildGroup("引用者 · 上游（谁依赖我）", _upstream));
        }

        if (direction is HierarchyDirection.Both or HierarchyDirection.Downstream)
        {
            rootItem.Items.Add(BuildGroup("被引用 · 下游（我依赖谁）", _downstream));
        }

        _tree.ItemsSource = new[] { rootItem };
    }

    private static TreeViewItem BuildGroup(string title, IReadOnlyList<HierarchyNode> nodes)
    {
        var group = new TreeViewItem
        {
            Header = new TextBlock
            {
                Text = title + "（" + nodes.Count + "）",
                Foreground = Palette.Faint,
            },
            IsExpanded = true,
        };

        foreach (var node in nodes)
        {
            group.Items.Add(new TreeViewItem
            {
                Header = Format(node),
                Tag = node,
            });
        }

        return group;
    }

    private static string Format(HierarchyNode node)
    {
        var suffix = "  [" + node.Kind + "]";
        if (!string.IsNullOrEmpty(node.Detail))
        {
            return node.QualifiedName + suffix + "  (" + node.Detail + ")";
        }

        return node.QualifiedName + suffix;
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (_tree.SelectedItem is not TreeViewItem { Tag: HierarchyNode node })
        {
            return;
        }

        if (!HierarchyModel.OpensAsTable(node.Kind) || _openTable is null)
        {
            return;
        }

        _openTable(node.Container, node.Name);
    }
}
