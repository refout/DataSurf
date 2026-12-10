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
/// 列头排序指示槽无头回归：单键只画方向箭头、不画级别号；多键按 ORDER BY 位置标 1、2；
/// 清除排序后箭头与级别号一起退回未排序占位。间距 / 字号的像素级复核不在无头环境做，挂待实拍。
/// 本类读 ResultGridView 缩放派生的列头静态字号，挂进不并行的静态口径集合
/// （见 <see cref="ShellWindowStaticStateCollection"/>），避免与外壳构造用例互相踩状态。
/// </summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class ResultGridViewSortMarkerHeadlessTests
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

    private sealed record Marker(bool HasArrow, string? LevelText, double? LevelFontSize);

    private static Marker Inspect(Control? content)
    {
        if (content is null)
        {
            return new Marker(false, null, null);
        }

        var hasArrow = false;
        string? levelText = null;
        double? levelFontSize = null;
        var all = new[] { content }.Concat(content.GetVisualDescendants());
        foreach (var node in all)
        {
            if (node is FluentIcon icon && icon.Tag as string == "sort-arrow")
            {
                hasArrow = true;
            }

            if (node is TextBlock block && int.TryParse(block.Text, out _))
            {
                levelText = block.Text;
                levelFontSize = block.FontSize;
            }
        }

        return new Marker(hasArrow, levelText, levelFontSize);
    }

    [Fact]
    public async Task 单键升序只画箭头不画级别号()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SortOrders = new[] { ("id", false) };
                grid.SetResult(SampleResult());

                return Inspect(grid.SortSlotContentForTest(0));
            },
            CancellationToken.None);

        Assert.True(report.HasArrow);
        Assert.Null(report.LevelText);
        Assert.Null(report.LevelFontSize);
    }

    [Fact]
    public async Task 单键降序只画箭头不画级别号()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SortOrders = new[] { ("id", true) };
                grid.SetResult(SampleResult());

                return Inspect(grid.SortSlotContentForTest(0));
            },
            CancellationToken.None);

        Assert.True(report.HasArrow);
        Assert.Null(report.LevelText);
        Assert.Null(report.LevelFontSize);
    }

    [Fact]
    public async Task 双键按ORDERBY位置标1和2且数字跟随列名字号()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SortOrders = new[] { ("id", false), ("name", false) };
                grid.SetResult(SampleResult());

                return new
                {
                    First = Inspect(grid.SortSlotContentForTest(0)),
                    Second = Inspect(grid.SortSlotContentForTest(1)),
                    FontSize = ResultGridView.HeaderLabelFontSize,
                };
            },
            CancellationToken.None);

        Assert.True(report.First.HasArrow);
        Assert.Equal("1", report.First.LevelText);
        Assert.Equal(report.FontSize, report.First.LevelFontSize);

        Assert.True(report.Second.HasArrow);
        Assert.Equal("2", report.Second.LevelText);
        Assert.Equal(report.FontSize, report.Second.LevelFontSize);
    }

    [Fact]
    public async Task 清除排序后箭头与级别号一起消失()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SortOrders = new[] { ("id", false), ("name", false) };
                grid.SetResult(SampleResult());
                var before = Inspect(grid.SortSlotContentForTest(0));

                grid.SortOrders = Array.Empty<(string Column, bool Descending)>();
                grid.SetResult(SampleResult());
                var after = Inspect(grid.SortSlotContentForTest(0));

                return new { before, after };
            },
            CancellationToken.None);

        Assert.True(report.before.HasArrow);
        Assert.Equal("1", report.before.LevelText);

        Assert.False(report.after.HasArrow);
        Assert.Null(report.after.LevelText);
        Assert.Null(report.after.LevelFontSize);
    }
}
