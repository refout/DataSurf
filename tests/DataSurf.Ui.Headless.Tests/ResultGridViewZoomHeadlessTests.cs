using Avalonia;
using Avalonia.Controls;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Abstractions;
using DataSurf.Desktop.Grid.View;
using DataSurf.Desktop.Schema.Tree;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// IDE 缩放无头回归：网格行高、表头、类型字形字号、排序级别号字号、列宽估算与结构树行高
/// 全部按「基值 × 系数」重排版；字号与行高同比例放大，比例不劣化。
/// 本类改写 ResultGridView/SchemaTree 进程级缩放静态，用例结束后恢复原值，
/// 并挂进不并行的静态口径集合（见 <see cref="ShellWindowStaticStateCollection"/>）。
/// </summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class ResultGridViewZoomHeadlessTests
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

    private sealed record GridSnapshot(
        double RowHeight,
        double HeaderHeight,
        double GlyphFontSize,
        double LevelNumberFontSize,
        double EstimatedWidth,
        double CellFontSize);

    private static GridSnapshot CaptureGrid(ResultGridView grid)
    {
        double? sortFont = null;
        var content = grid.SortSlotContentForTest(1);
        if (content is not null)
        {
            foreach (var node in new[] { content }.Concat(content.GetVisualDescendants()))
            {
                if (node is TextBlock block && int.TryParse(block.Text, out _))
                {
                    sortFont = block.FontSize;
                }
            }
        }

        return new GridSnapshot(
            grid.ParityRowHeightForTest,
            grid.ParityHeaderHeightForTest,
            grid.TypeGlyphFontSizeForTest(0) ?? 0,
            sortFont ?? 0,
            ResultGridView.DebugEstimateColumnWidthForTest(10),
            grid.ParityCellFontSizeForTest);
    }

    [Theory]
    [InlineData(100, 28, 26, 9, 13, 170, 12)]
    [InlineData(150, 42, 39, 13.5, 19.5, 255, 18)]
    [InlineData(200, 56, 52, 18, 26, 340, 24)]
    public async Task GridLayoutScalesByFactor(
        int percent,
        double rowHeight,
        double headerHeight,
        double glyphFontSize,
        double levelNumberFontSize,
        double estimatedWidth,
        double cellFontSize)
    {
        var session = HeadlessFixture.Session;
        var snapshot = await session.Dispatch(
            () =>
            {
                var restoreZoom = ResultGridView.ZoomPercent;
                ResultGridView.ZoomPercent = percent;
                var window = new Window();
                try
                {
                    var grid = HostInWindow(window);
                    grid.SortOrders = new[] { ("id", false), ("name", false) };
                    grid.SetResult(SampleResult());
                    return CaptureGrid(grid);
                }
                finally
                {
                    ResultGridView.ZoomPercent = restoreZoom;
                }
            },
            CancellationToken.None);

        Assert.Equal(rowHeight, snapshot.RowHeight, 6);
        Assert.Equal(headerHeight, snapshot.HeaderHeight, 6);
        Assert.Equal(glyphFontSize, snapshot.GlyphFontSize, 6);
        Assert.Equal(levelNumberFontSize, snapshot.LevelNumberFontSize, 6);
        Assert.Equal(estimatedWidth, snapshot.EstimatedWidth, 6);
        Assert.Equal(cellFontSize, snapshot.CellFontSize, 6);
    }

    [Fact]
    public async Task CellTextRatioDoesNotDegradeUnderZoom()
    {
        var session = HeadlessFixture.Session;
        foreach (var percent in new[] { 100, 150, 200 })
        {
            var snapshot = await session.Dispatch(
                () =>
                {
                    var restoreZoom = ResultGridView.ZoomPercent;
                    ResultGridView.ZoomPercent = percent;
                    var window = new Window();
                    try
                    {
                        var grid = HostInWindow(window);
                        grid.SetResult(SampleResult());
                        return CaptureGrid(grid);
                    }
                    finally
                    {
                        ResultGridView.ZoomPercent = restoreZoom;
                    }
                },
                CancellationToken.None);

            // 字号与行高同比例放大：字号/行高比例保持 12/28，不出现字号被行高裁切的劣化。
            Assert.True(snapshot.CellFontSize <= snapshot.RowHeight, $"percent={percent} 字号超过行高");
            Assert.True(snapshot.GlyphFontSize <= snapshot.RowHeight, $"percent={percent} 字形字号超过行高");
            Assert.Equal(12.0 / 28.0, snapshot.CellFontSize / snapshot.RowHeight, 6);
        }
    }

    private sealed record TreeSnapshot(double RowHeight, double LabelFontSize);

    private static TreeSnapshot CaptureTree(SchemaTree tree)
    {
        var node = tree.DebugNodeForTest("users");
        var label = node.Header is Panel header
            ? header.Children.OfType<TextBlock>().FirstOrDefault()
            : null;
        return new TreeSnapshot(node.MinHeight, label?.FontSize ?? 0);
    }

    [Theory]
    [InlineData(100, 24, 13)]
    [InlineData(150, 36, 19.5)]
    [InlineData(200, 48, 26)]
    public async Task TreeRowAndLabelScaleByFactor(int percent, double rowHeight, double labelFontSize)
    {
        var session = HeadlessFixture.Session;
        var snapshot = await session.Dispatch(
            () =>
            {
                var restoreZoom = SchemaTree.ZoomPercent;
                SchemaTree.ZoomPercent = percent;
                try
                {
                    var tree = new SchemaTree(_ => { }, (_, _) => { }, _ => Task.CompletedTask, _ => { });
                    return CaptureTree(tree);
                }
                finally
                {
                    SchemaTree.ZoomPercent = restoreZoom;
                }
            },
            CancellationToken.None);

        Assert.Equal(rowHeight, snapshot.RowHeight, 6);
        Assert.Equal(labelFontSize, snapshot.LabelFontSize, 6);
    }
}
