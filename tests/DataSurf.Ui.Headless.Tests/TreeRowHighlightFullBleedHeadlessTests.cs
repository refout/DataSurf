using Avalonia;
using Avalonia.Controls;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Desktop.Schema.Tree;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 结构树行背景整行铺满回归：背景 Border 左右到面板边界，不留白缝；层级缩进只作用于内层标题列。
/// 缩放改变行高后铺满关系保持；过滤框与树顶之间保留非零垂直间距。
/// 本类改写 SchemaTree 进程级缩放静态，用例结束后恢复原值，
/// 并挂进不并行的静态口径集合（见 <see cref="ShellWindowStaticStateCollection"/>）。
/// </summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class TreeRowHighlightFullBleedHeadlessTests
{
    private const double PanelWidth = 300;

    private static SchemaTree NewTree() =>
        new(_ => { }, (_, _) => { }, _ => Task.CompletedTask, _ => { });

    private static Border? LayoutRoot(TreeViewItem item) =>
        item.GetVisualDescendants().OfType<Border>()
            .FirstOrDefault(b => b.Name == "PART_LayoutRoot");

    private static (double X, double Width) ArrangeAndMeasure(SchemaTree tree, TreeViewItem node)
    {
        var window = new Window { Content = tree.View };
        window.Show();
        window.Measure(new Size(PanelWidth, 400));
        window.Arrange(new Rect(0, 0, PanelWidth, 400));
        Dispatcher.UIThread.RunJobs();

        var root = LayoutRoot(node);
        return root is null ? (double.NaN, double.NaN) : (root.Bounds.X, root.Bounds.Width);
    }

    [Fact]
    public async Task RowBackgroundFullBleedsToPanelEdges()
    {
        var geometry = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var tree = NewTree();
                var root = tree.DebugNodeForTest("root");
                var child = tree.DebugNodeForTest("child");
                root.Items.Add(child);
                root.IsExpanded = true;
                tree.View.Items.Add(root);

                return ArrangeAndMeasure(tree, child);
            },
            CancellationToken.None);

        Assert.Equal(0, geometry.X, 0.5);
        Assert.Equal(PanelWidth, geometry.Width, 0.5);
    }

    [Theory]
    [InlineData(100, 24)]
    [InlineData(150, 36)]
    [InlineData(200, 48)]
    public async Task FullBleedHoldsUnderZoom(int percent, double rowHeight)
    {
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var restoreZoom = SchemaTree.ZoomPercent;
                SchemaTree.ZoomPercent = percent;
                try
                {
                    var tree = NewTree();
                    var node = tree.DebugNodeForTest("users");
                    tree.View.Items.Add(node);

                    var geometry = ArrangeAndMeasure(tree, node);
                    return (node.MinHeight, geometry.X, geometry.Width);
                }
                finally
                {
                    SchemaTree.ZoomPercent = restoreZoom;
                }
            },
            CancellationToken.None);

        Assert.Equal(rowHeight, snapshot.MinHeight, 0.5);
        Assert.Equal(0, snapshot.X, 0.5);
        Assert.Equal(PanelWidth, snapshot.Width, 0.5);
    }

    [Fact]
    public async Task FilterRowKeepsNonZeroGapAboveTree()
    {
        var gapBottom = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var row = ShellWindow.BuildTreeFilterRowPanel(out _, out _);
                var panel = (StackPanel)row.Child!;
                return panel.Margin.Bottom;
            },
            CancellationToken.None);

        Assert.True(gapBottom > 0, "过滤框与树顶之间的垂直间距不应为零");
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }
}
