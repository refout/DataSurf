using Avalonia;
using Avalonia.Controls;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Abstractions;
using DataSurf.Desktop.Grid.View;
using FluentIcons.Avalonia.Fluent;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 表头图标 / 分页条字形字号解耦回归：Fluent 字形字号与点击热区方框分开取值，
/// 字形字号大于方框以补 Fluent 字形内部留白；方框仍收在 12×12，分页条方框 16。
/// 真实像素墨迹外接框（bbox）需在可运行宿主的自检里离屏出图后由
/// <c>tools/measure_header_icon_ink.py</c> 回读；无头会话默认用存根绘图后端，
/// 不承载真实字形栅格化，故这里只做装配与尺寸口径断言，不读控件 Width/Height 充当墨迹证据。
/// 本类读 ResultGridView 缩放派生的列头静态尺寸，挂进不并行的静态口径集合
/// （见 <see cref="ShellWindowStaticStateCollection"/>）。
/// </summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class ResultGridViewHeaderIconInkHeadlessTests
{
    private static QueryResult SampleResult() => new(
        new[]
        {
            new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true),
            new ColumnInfo("name", "text", true, 1),
            new ColumnInfo("amount", "numeric", true, 2),
        },
        new List<object?[]> { new object?[] { 1L, "x", 10m } },
        1,
        TimeSpan.Zero,
        null);

    private static ResultGridView HostInWindow(Window window)
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }

        var grid = new ResultGridView();
        window.Content = grid;
        window.Show();
        window.Measure(new Size(800, 400));
        window.Arrange(new Rect(0, 0, 800, 400));
        Dispatcher.UIThread.RunJobs();
        return grid;
    }

    private static FluentIcon? IconWithTag(Control? content, string tag)
    {
        if (content is null)
        {
            return null;
        }

        return new[] { content }.Concat(content.GetVisualDescendants())
            .OfType<FluentIcon>()
            .FirstOrDefault(icon => icon.Tag as string == tag);
    }

    [Fact]
    public async Task 表头漏斗与箭头字形字号与方框解耦且字形大于方框()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                ResultGridView.ZoomPercent = 100;
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SortOrders = new[] { ("id", false) };
                grid.SetResult(SampleResult());

                var funnel = grid.HeaderFunnelIconForTest(0);
                var slot = grid.SortSlotContentForTest(0);
                var arrow = IconWithTag(slot, "sort-arrow");

                return new
                {
                    FunnelWidth = funnel?.Width,
                    FunnelHeight = funnel?.Height,
                    FunnelGlyphSize = funnel?.FontSize,
                    ArrowWidth = arrow?.Width,
                    ArrowGlyphSize = arrow?.FontSize,
                    BoxSize = ResultGridView.HeaderIconBoxSize,
                    GlyphSize = ResultGridView.HeaderIconGlyphFontSize,
                };
            },
            CancellationToken.None);

        Assert.Equal(report.BoxSize, report.FunnelWidth!.Value, 6);
        Assert.Equal(report.BoxSize, report.FunnelHeight!.Value, 6);
        Assert.Equal(report.GlyphSize, report.FunnelGlyphSize!.Value, 6);
        Assert.True(report.FunnelGlyphSize!.Value > report.FunnelWidth!.Value, "漏斗字形字号未与方框解耦");

        Assert.Equal(report.BoxSize, report.ArrowWidth!.Value, 6);
        Assert.Equal(report.GlyphSize, report.ArrowGlyphSize!.Value, 6);
        Assert.True(report.ArrowGlyphSize!.Value > report.ArrowWidth!.Value, "箭头字形字号未与方框解耦");
    }

    [Fact]
    public async Task 分页条六个图标方框统一为十六()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                ResultGridView.ZoomPercent = 100;
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult());

                var nav = grid.PagingNavigationButtonsForTest;
                var buttons = new[] { nav.First, nav.Previous, nav.Next, nav.Last, nav.Reload, grid.PagingCustomizeButtonForTest };
                var icons = buttons
                    .Select(button => button?.Content as FluentIcon)
                    .Where(icon => icon is not null)
                    .Select(icon => new { icon!.Width, icon!.Height, icon.FontSize })
                    .ToArray();

                return new { IconCount = icons.Length, Icons = icons };
            },
            CancellationToken.None);

        Assert.Equal(6, report.IconCount);
        foreach (var icon in report.Icons)
        {
            Assert.Equal(16.0, icon.Width, 6);
            Assert.Equal(16.0, icon.Height, 6);
            Assert.Equal(16.0, icon.FontSize, 6);
        }
    }
}
