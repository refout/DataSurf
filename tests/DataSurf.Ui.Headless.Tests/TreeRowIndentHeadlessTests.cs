using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Desktop.Schema.Tree;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 结构树层级缩进回归：箭头、图标、文本作为整体按层级右移，每级净位移 18±1px；
/// 同层箭头—图标间距不随层级增大；行背景 Border 仍整行铺满（X=0、宽度等于面板）。
/// </summary>
public sealed class TreeRowIndentHeadlessTests
{
    private const double PanelWidth = 300;

    private static SchemaTree NewTree() =>
        new(_ => { }, (_, _) => { }, _ => Task.CompletedTask, _ => { });

    private sealed record RowGeometry(int Level, double ArrowX, double IconX, double TextX);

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
                child.Items.Add(grandchild);
                root.Items.Add(child);
                root.IsExpanded = true;
                child.IsExpanded = true;
                tree.View.Items.Add(root);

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

        // 同层箭头—图标间距基线恒定，不随层级增大。
        var gaps = rows
            .Where(static row => !double.IsNaN(row.ArrowX))
            .Select(static row => row.IconX - row.ArrowX)
            .ToArray();
        Assert.True(gaps.Length >= 2, "至少两级带展开三角的行可回读箭头位置");
        Assert.True(gaps.Max() - gaps.Min() <= 2, $"箭头—图标间距随层级发散：[{string.Join(", ", gaps)}]");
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
                root.Items.Add(child);
                root.IsExpanded = true;
                tree.View.Items.Add(root);

                var window = new Window { Content = tree.View };
                window.Show();
                window.Measure(new Size(PanelWidth, 400));
                window.Arrange(new Rect(0, 0, PanelWidth, 400));
                Dispatcher.UIThread.RunJobs();

                var layoutRoot = child.GetVisualDescendants()
                    .OfType<Border>()
                    .FirstOrDefault(static border => border.Name == "PART_LayoutRoot");
                return layoutRoot is null ? (double.NaN, double.NaN) : (layoutRoot.Bounds.X, layoutRoot.Bounds.Width);
            },
            CancellationToken.None);

        Assert.Equal(0, geometry.Item1, 0.5);
        Assert.Equal(PanelWidth, geometry.Item2, 0.5);
    }

    private static RowGeometry MeasureRow(TreeViewItem item, Visual root)
    {
        var arrow = item.GetVisualDescendants()
            .OfType<ToggleButton>()
            .FirstOrDefault(static button => button.Name == "PART_ExpandCollapseChevron");
        var header = item.Header as Panel;
        var icon = header?.Children.FirstOrDefault(static control => control is not TextBlock) as Control;
        var text = header?.Children.OfType<TextBlock>()
            .FirstOrDefault(static block => block.Tag as string == "tree-label");

        double X(Control? control) =>
            control is null ? double.NaN : control.TranslatePoint(new Point(0, 0), root)?.X ?? double.NaN;

        return new RowGeometry(item.Level, X(arrow), X(icon), X(text));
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
