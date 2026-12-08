using Avalonia;
using Avalonia.Controls;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Desktop.Grid.Paging;
using DataSurf.Desktop.Grid.View;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 右下角行数药丸无头装配：行数文本随行数同步、三段结构顺序固定、
/// ▾ 复用既有每页条数/位置菜单、⋮ 挂既有行计数动作，无动作时不造空菜单。
/// </summary>
public sealed class ResultGridViewRowPillHeadlessTests
{
    private static QueryResult SampleResult(int rows)
    {
        var values = Enumerable.Range(1, rows)
            .Select(static i => new object?[] { (long)i })
            .ToList<object?[]>();
        return new QueryResult(
            new[] { new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true) },
            values,
            rows,
            TimeSpan.Zero,
            null);
    }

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

    [Fact]
    public async Task RowCountTextFollowsVisibleRows()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);

                grid.SetResult(SampleResult(2));
                var two = grid.RowCountPillText;

                grid.SetResult(SampleResult(0));
                var zero = grid.RowCountPillText;

                grid.SetResult(SampleResult(13));
                var thirteen = grid.RowCountPillText;

                return new { two, zero, thirteen };
            },
            CancellationToken.None);

        Assert.Equal("2 行", report.two);
        Assert.Equal("0 行", report.zero);
        Assert.Equal("13 行", report.thirteen);
    }

    [Fact]
    public async Task PillSegmentsAreTextDropdownOverflowInFixedOrder()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult(2));

                var pill = grid.RowCountPillForTest;
                Assert.NotNull(pill);

                var segments = pill!.Segments.Children.ToList();
                return new
                {
                    ChildCount = segments.Count,
                    FirstKind = segments[0].GetType().Name,
                    SecondKind = segments[1].GetType().Name,
                    DividerKind = segments[2].GetType().Name,
                    ThirdKind = segments[3].GetType().Name,
                    DropdownGlyph = (string)((Button)segments[1]).Content!,
                    OverflowGlyph = (string)((Button)segments[3]).Content!,
                    ButtonCount = segments.OfType<Button>().Count(),
                    RowCountText = pill.RowCountText.Text,
                    RowCountTip = ToolTip.GetTip(pill.RowCountText),
                };
            },
            CancellationToken.None);

        // 文本段、▾ 段、分隔竖线、⋮ 段；分隔线不计入三段。
        Assert.Equal(4, report.ChildCount);
        Assert.Equal("TextBlock", report.FirstKind);
        Assert.Equal("Button", report.SecondKind);
        Assert.Equal("Border", report.DividerKind);
        Assert.Equal("Button", report.ThirdKind);
        Assert.Equal("▾", report.DropdownGlyph);
        Assert.Equal("⋮", report.OverflowGlyph);
        Assert.Equal(2, report.ButtonCount);
        Assert.Equal("2 行", report.RowCountText);

        // 行数只走第一段文本，不挂 tooltip 之类的旁路。
        Assert.Null(report.RowCountTip);
    }

    [Fact]
    public async Task DropdownFlyoutCarriesPageSizeAndPositionOptions()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult(2));

                var pill = grid.RowCountPillForTest!;
                var dropdown = pill.BuildDropdownFlyout();
                var overflow = pill.BuildOverflowFlyout();

                return new
                {
                    DropdownMenuCount = dropdown.Items.OfType<MenuItem>().Count(),
                    DropdownSeparatorCount = dropdown.Items.OfType<Separator>().Count(),
                    DropdownHeaders = dropdown.Items.OfType<MenuItem>().Select(static item => (string)item.Header!).ToList(),
                    OverflowMenuCount = overflow.Items.OfType<MenuItem>().Count(),
                    OverflowHeaders = overflow.Items.OfType<MenuItem>().Select(static item => (string)item.Header!).ToList(),
                };
            },
            CancellationToken.None);

        // 更改页面大小分组标题 + 6 个预设 + All + 自定义 + 设为默认；分页开关 + 4 个落点 + 隐藏。
        Assert.Equal(16, report.DropdownMenuCount);
        Assert.Equal(3, report.DropdownSeparatorCount);
        Assert.Contains(report.DropdownHeaders, static header => header.Contains("500"));
        Assert.Equal("更改页面大小", report.DropdownHeaders[0]);
        Assert.Contains(report.DropdownHeaders, static header => header.Contains("分页"));

        // ⋮ 挂既有行计数动作：复制行计数、首行、末行，三项非空。
        Assert.Equal(3, report.OverflowMenuCount);
        Assert.NotEmpty(report.OverflowHeaders);
    }

    [Fact]
    public async Task OverflowWithoutActionsBuildsEmptyFlyoutWithoutPlaceholder()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                // 未挂接任何溢出动作的裸控件：浮层为空，点击不弹空菜单。
                var bar = new GridPagingBar();
                return bar.BuildOverflowFlyout().Items.Count;
            },
            CancellationToken.None);

        Assert.Equal(0, report);
    }
}
