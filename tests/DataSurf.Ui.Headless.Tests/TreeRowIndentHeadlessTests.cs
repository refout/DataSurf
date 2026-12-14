using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Desktop.Schema.Tree;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 结构树层级缩进回归：箭头、图标、文本作为整体按层级右移，每级净位移 18±1px；
/// 同层箭头—图标间距不随层级增大；行背景仍整行铺满（X=0、宽度等于面板）。
/// 拍平行模型 + 虚拟化列表口径下，几何只从已 realize 行的行容器回读，未 realize 行不参与量测。
/// </summary>
public sealed class TreeRowIndentHeadlessTests
{
    private const double PanelWidth = 300;

    private static SchemaTree NewTree()
    {
        // 本用例断言的是 100% 缩放下的基准行高；其它缩放用例会把静态口径留在
        // 150%/200%，同一程序集串行执行时也会串进来，必须先归位再建树。
        SchemaTree.ZoomPercent = 100;
        return new SchemaTree(_ => { }, (_, _) => { }, _ => Task.CompletedTask, _ => { });
    }

    private sealed record RowGeometry(int Level, double ArrowX, double IconX, double TextX, double MinHeight);

    [Fact]
    public async Task IndentShiftsArrowIconTextTogether_PerLevelEighteen()
    {
        var rows = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var tree = NewTree();
                var root = tree.DebugNodeForTest("root");
                var child = tree.DebugNodeForTest("child");
                var grandchild = tree.DebugNodeForTest("grandchild");
                Attach(child, root);
                Attach(grandchild, child);
                root.IsExpanded = true;
                child.IsExpanded = true;
                tree.AddRowForTest(root);

                var window = new Window { Content = tree.View };
                window.Show();
                window.Measure(new Size(PanelWidth, 400));
                window.Arrange(new Rect(0, 0, PanelWidth, 400));
                Dispatcher.UIThread.RunJobs();

                return new[]
                {
                    MeasureRow(root, window),
                    MeasureRow(child, window),
                    MeasureRow(grandchild, window),
                };
            },
            CancellationToken.None);

        Assert.Equal(3, rows.Length);
        Assert.Equal(0, rows[0].Level);
        Assert.Equal(1, rows[1].Level);
        Assert.Equal(2, rows[2].Level);

        // 图标与文本每级净位移 18±1；箭头在有展开三角的层级同步平移。
        for (var i = 1; i < rows.Length; i += 1)
        {
            var previous = rows[i - 1];
            var current = rows[i];
            AssertInRange(current.IconX - previous.IconX, 17, 19, $"L{previous.Level}→L{current.Level} 图标位移");
            AssertInRange(current.TextX - previous.TextX, 17, 19, $"L{previous.Level}→L{current.Level} 文本位移");
            if (!double.IsNaN(previous.ArrowX) && !double.IsNaN(current.ArrowX))
            {
                AssertInRange(current.ArrowX - previous.ArrowX, 17, 19, $"L{previous.Level}→L{current.Level} 箭头位移");
            }
        }

        // 行高保持 24±1（BaseRowHeight=24，未随本次间距调整改动）。
        foreach (var row in rows)
        {
            AssertInRange(row.MinHeight, 23, 25, $"L{row.Level} 行高");
        }

        // 同层箭头—图标间距落在 DataGrip 口径 21–23px，且三层恒定不随层级发散。
        var gaps = rows
            .Where(static row => !double.IsNaN(row.ArrowX))
            .Select(static row => row.IconX - row.ArrowX)
            .ToArray();
        Assert.True(gaps.Length >= 2, "至少两级带展开三角的行可回读箭头位置");
        foreach (var gap in gaps)
        {
            AssertInRange(gap, 21, 23, "箭头—图标间距");
        }

        Assert.True(gaps.Max() - gaps.Min() <= 1, $"箭头—图标间距跨层发散：[{string.Join(", ", gaps)}]");
    }

    [Fact]
    public async Task IndentedRowBackgroundStillFullBleeds()
    {
        var geometry = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var tree = NewTree();
                var root = tree.DebugNodeForTest("root");
                var child = tree.DebugNodeForTest("child");
                Attach(child, root);
                root.IsExpanded = true;
                tree.AddRowForTest(root);

                var window = new Window { Content = tree.View };
                window.Show();
                window.Measure(new Size(PanelWidth, 400));
                window.Arrange(new Rect(0, 0, PanelWidth, 400));
                Dispatcher.UIThread.RunJobs();

                var row = child.RowContainer;
                return row is null ? (double.NaN, double.NaN) : (row.Bounds.X, row.Bounds.Width);
            },
            CancellationToken.None);

        Assert.Equal(0, geometry.Item1, 0.5);
        Assert.Equal(PanelWidth, geometry.Item2, 0.5);
    }

    [Fact]
    public async Task SelectionBarIsThreePixelsAndLeftAligned()
    {
        var bar = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var tree = NewTree();
                var root = tree.DebugNodeForTest("root");
                var child = tree.DebugNodeForTest("child");
                Attach(child, root);
                root.IsExpanded = true;
                tree.SetSelectedForTest(root);
                tree.AddRowForTest(root);

                var window = new Window { Content = tree.View };
                window.Show();
                window.Measure(new Size(PanelWidth, 400));
                window.Arrange(new Rect(0, 0, PanelWidth, 400));
                Dispatcher.UIThread.RunJobs();

                if (root.SelectionBar is { } selectionBar)
                {
                    return (selectionBar.Width, selectionBar.HorizontalAlignment, selectionBar.Bounds.X);
                }

                return (double.NaN, HorizontalAlignment.Stretch, double.NaN);
            },
            CancellationToken.None);

        AssertInRange(bar.Item1, 2.5, 3.5, "选中条宽度");
        Assert.Equal(HorizontalAlignment.Left, bar.Item2);
        Assert.Equal(0, bar.Item3, 0.5);
    }

    private static void Attach(SchemaNode child, SchemaNode parent)
    {
        child.Parent = parent;
        parent.Children.Add(child);
    }

    private static RowGeometry MeasureRow(SchemaNode node, Visual root)
    {
        var item = node.RowContainer;
        var arrow = item?.GetVisualDescendants()
            .OfType<ToggleButton>()
            .FirstOrDefault(static button => button.Name == "PART_ExpandCollapseChevron");
        var header = item?.GetVisualDescendants()
            .OfType<StackPanel>()
            .FirstOrDefault();
        var icon = header?.Children.FirstOrDefault(static control => control is not ToggleButton
            && control is not Border && control is not TextBlock) as Control;
        var text = header?.Children.OfType<TextBlock>()
            .FirstOrDefault(static block => block.Tag as string == "tree-label");

        double X(Control? control) =>
            control is null ? double.NaN : control.TranslatePoint(new Point(0, 0), root)?.X ?? double.NaN;

        return new RowGeometry(node.Level, X(arrow), X(icon), X(text), node.RowHeight);
    }

    private static void AssertInRange(double value, double min, double max, string label)
    {
        Assert.True(value >= min && value <= max, $"{label}={value:F1} 超出 [{min},{max}]");
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }
}
