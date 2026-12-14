using Avalonia;
using Avalonia.Controls;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Desktop.Schema.Tree;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 结构树行背景整行铺满回归：背景左右到面板边界，不留白缝；层级缩进只作用于内层标题列。
/// 缩放改变行高后铺满关系保持；过滤框与树顶之间保留非零垂直间距。
/// 拍平行模型 + 虚拟化列表口径下，几何从已 realize 行的行容器回读。
/// </summary>
public sealed class TreeRowHighlightFullBleedHeadlessTests
{
    private const double PanelWidth = 300;

    private static SchemaTree NewTree() =>
        new(_ => { }, (_, _) => { }, _ => Task.CompletedTask, _ => { });

    private static (double X, double Width) ArrangeAndMeasure(SchemaTree tree, SchemaNode node)
    {
        var window = new Window { Content = tree.View };
        window.Show();
        window.Measure(new Size(PanelWidth, 400));
        window.Arrange(new Rect(0, 0, PanelWidth, 400));
        Dispatcher.UIThread.RunJobs();

        var row = node.RowContainer;
        return row is null ? (double.NaN, double.NaN) : (row.Bounds.X, row.Bounds.Width);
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
                child.Parent = root;
                root.Children.Add(child);
                root.IsExpanded = true;
                tree.AddRowForTest(root);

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
                SchemaTree.ZoomPercent = percent;
                var tree = NewTree();
                var node = tree.DebugNodeForTest("users");
                tree.AddRowForTest(node);

                var geometry = ArrangeAndMeasure(tree, node);
                return (node.RowHeight, geometry.X, geometry.Width);
            },
            CancellationToken.None);

        Assert.Equal(rowHeight, snapshot.RowHeight, 0.5);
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
