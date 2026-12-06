using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Grid.Actions;
/// <summary>
/// 树形表：按选中列把结果分组，展开后逐行看同级其他列。
/// 只读视图，不改结果也不重查；对应 DataGrip 的 TreeTable 视图。
/// </summary>
internal sealed class GridTreeWindow : Window
{
    internal sealed record Node(string Value, int Count, IReadOnlyList<string> Lines);

    private readonly TreeView _tree = new();

    private GridTreeWindow(string column, IReadOnlyList<Node> nodes)
    {
        Title = "树形表 · " + column;
        Width = 680;
        Height = 560;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _tree.Background = Brushes.Transparent;
        _tree.BorderThickness = new Thickness(1);
        _tree.BorderBrush = Palette.Border;
        foreach (var node in nodes)
        {
            var group = new TreeViewItem
            {
                Header = node.Value + "  (" + node.Count + ")",
                FontWeight = FontWeight.SemiBold,
                IsExpanded = nodes.Count <= 12,
            };
            foreach (var line in node.Lines)
            {
                group.Items.Add(new TreeViewItem
                {
                    Header = line,
                    FontWeight = FontWeight.Normal,
                });
            }

            _tree.Items.Add(group);
        }

        var hint = new TextBlock
        {
            Text = nodes.Count + " 组 · 共 " + nodes.Sum(node => node.Count) + " 行 · 只读",
            FontSize = 11,
            Foreground = Palette.Muted,
            Margin = new Thickness(12, 12, 12, 8),
        };
        var expand = new Button { Content = "全部展开", MinWidth = 90 };
        expand.Click += (_, _) => SetExpanded(true);
        var collapse = new Button { Content = "全部收起", MinWidth = 90 };
        collapse.Click += (_, _) => SetExpanded(false);
        var close = new Button { Content = "关闭", IsCancel = true, MinWidth = 80 };
        close.Click += (_, _) => Close();
        var footer = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(12, 8, 12, 12),
            Children = { expand, collapse, close },
        };

        Content = new DockPanel
        {
            Children =
            {
                hint,
                footer,
                _tree,
            },
        };
        DockPanel.SetDock(hint, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
    }

    private void SetExpanded(bool expanded)
    {
        foreach (var item in _tree.Items.OfType<TreeViewItem>())
        {
            item.IsExpanded = expanded;
        }
    }

    public static void ShowFor(string column, IReadOnlyList<Node> nodes, Window owner) =>
        new GridTreeWindow(column, nodes).Show(owner);

    internal static GridTreeWindow ForTest(string column, IReadOnlyList<Node> nodes) =>
        new(column, nodes);
}
