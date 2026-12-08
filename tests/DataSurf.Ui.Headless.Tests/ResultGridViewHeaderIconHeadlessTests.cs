using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Abstractions;
using DataSurf.Desktop.Grid.View;
using Path = Avalonia.Controls.Shapes.Path;
using IoPath = System.IO.Path;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 列头排序标记 / 筛选漏斗无头回归：图标一律矢量 Path 渲染，方框尺寸不超过列名文字；
/// 单键只画箭头、双键级别号跟随列名字号；最小列宽下列名优先截断，图标不被压扁或越界。
/// </summary>
public sealed class ResultGridViewHeaderIconHeadlessTests
{
    private static readonly char[] ForbiddenGlyphs = ['▲', '▼', '▽', '△', '▴', '▵', '▾', '▿'];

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

    private static QueryResult LoadSample(ResultGridView grid, params (string Column, bool Descending)[] orders)
    {
        grid.SortOrders = orders;
        var result = SampleResult();
        grid.SetResult(result);
        return result;
    }

    [Fact]
    public async Task 漏斗与未排序槽均为矢量Path且路径非空()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                LoadSample(grid);

                var idle = grid.SortSlotContentForTest(0) as Path;
                var funnel = grid.HeaderFunnelPathForTest(0);
                return new
                {
                    IdleIsPath = idle is not null,
                    IdleData = idle?.Data,
                    FunnelIsPath = funnel is not null,
                    FunnelData = funnel?.Data,
                };
            },
            CancellationToken.None);

        Assert.True(report.IdleIsPath);
        Assert.NotNull(report.IdleData);
        Assert.True(report.FunnelIsPath);
        Assert.NotNull(report.FunnelData);
    }

    [Fact]
    public async Task 图标方框尺寸不超过列名字号()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                ResultGridView.ZoomPercent = 100;
                var window = new Window();
                var grid = HostInWindow(window);
                LoadSample(grid, ("id", false));

                return new
                {
                    IconWidth = grid.HeaderIconBoxWidthForTest(0),
                    FunnelWidth = grid.HeaderFunnelPathForTest(0)?.Width,
                    LabelFontSize = grid.HeaderLabelForTest(0)?.FontSize,
                    BoxSize = ResultGridView.HeaderIconBoxSize,
                    LabelSize = ResultGridView.HeaderLabelFontSize,
                };
            },
            CancellationToken.None);

        Assert.Equal(report.BoxSize, report.IconWidth!.Value, 6);
        Assert.Equal(report.BoxSize, report.FunnelWidth!.Value, 6);
        Assert.True(report.IconWidth!.Value <= report.LabelSize, "排序图标高度超过列名文字");
        Assert.True(report.FunnelWidth!.Value <= report.LabelSize, "漏斗图标高度超过列名文字");
        Assert.Equal(report.LabelSize, report.LabelFontSize!.Value, 6);
    }

    [Fact]
    public async Task 单键排序只画箭头不产生数字节点()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                LoadSample(grid, ("id", false));

                var content = grid.SortSlotContentForTest(0);
                var nodes = new[] { content! }.Concat(content!.GetVisualDescendants()).ToArray();
                var arrow = nodes.OfType<Path>().FirstOrDefault(node => node.Tag as string == "sort-arrow");
                var numbers = nodes.OfType<TextBlock>().Where(node => int.TryParse(node.Text, out _)).ToArray();
                return new { HasArrow = arrow is not null, NumberCount = numbers.Length };
            },
            CancellationToken.None);

        Assert.True(report.HasArrow);
        Assert.Equal(0, report.NumberCount);
    }

    [Fact]
    public async Task 双键级别号字号等于列名字号且箭头仍在方框内()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                LoadSample(grid, ("id", false), ("name", false));

                var content = grid.SortSlotContentForTest(0);
                var nodes = new[] { content! }.Concat(content!.GetVisualDescendants()).ToArray();
                var arrow = nodes.OfType<Path>().FirstOrDefault(node => node.Tag as string == "sort-arrow");
                var number = nodes.OfType<TextBlock>().FirstOrDefault(node => int.TryParse(node.Text, out _));
                return new
                {
                    ArrowWidth = arrow?.Width,
                    NumberText = number?.Text,
                    NumberFontSize = number?.FontSize,
                    LabelFontSize = ResultGridView.HeaderLabelFontSize,
                };
            },
            CancellationToken.None);

        Assert.Equal("1", report.NumberText);
        Assert.Equal(report.LabelFontSize, report.NumberFontSize!.Value, 6);
        Assert.True(report.ArrowWidth!.Value <= ResultGridView.HeaderIconBoxSize + 0.01);
    }

    [Fact]
    public async Task 漏斗为填充剪影无描边且收在十二方框内()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                ResultGridView.ZoomPercent = 100;
                var window = new Window();
                var grid = HostInWindow(window);
                LoadSample(grid);

                var funnel = grid.HeaderFunnelPathForTest(0);
                return new
                {
                    FunnelIsPath = funnel is not null,
                    FillIsSet = funnel?.Fill is not null,
                    StrokeIsSet = funnel?.Stroke is not null,
                    FunnelWidth = funnel?.Width,
                    FunnelHeight = funnel?.Height,
                    BoxSize = ResultGridView.HeaderIconBoxSize,
                };
            },
            CancellationToken.None);

        Assert.True(report.FunnelIsPath);
        Assert.True(report.FillIsSet);
        Assert.False(report.StrokeIsSet);
        Assert.Equal(report.BoxSize, report.FunnelWidth!.Value, 6);
        Assert.Equal(report.BoxSize, report.FunnelHeight!.Value, 6);
    }

    [Fact]
    public async Task 源码不含三角字符充当图标()
    {
        var session = HeadlessFixture.Session;
        var source = await session.Dispatch(
            () =>
            {
                var root = FindRepoRoot();
                var file = IoPath.Combine(root, "src", "DataSurf.Desktop", "Grid", "View", "ResultGridView.Rendering.cs");
                return File.ReadAllText(file);
            },
            CancellationToken.None);

        foreach (var glyph in ForbiddenGlyphs)
        {
            Assert.DoesNotContain(glyph, source);
        }
    }

    [Fact]
    public async Task 最小列宽下列名优先截断图标不被压扁()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                LoadSample(grid, ("id", false));

                grid.SetColumnWidthForTest(0, 40);
                window.Measure(new Size(800, 400));
                window.Arrange(new Rect(0, 0, 800, 400));
                Dispatcher.UIThread.RunJobs();

                var label = grid.HeaderLabelForTest(0);
                return new
                {
                    Trimming = label?.TextTrimming,
                    IconWidth = grid.HeaderIconBoxWidthForTest(0),
                    FunnelWidth = grid.HeaderFunnelPathForTest(0)?.Width,
                    BoxSize = ResultGridView.HeaderIconBoxSize,
                };
            },
            CancellationToken.None);

        Assert.Equal(TextTrimming.CharacterEllipsis, report.Trimming);
        Assert.Equal(report.BoxSize, report.IconWidth!.Value, 6);
        Assert.Equal(report.BoxSize, report.FunnelWidth!.Value, 6);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(IoPath.Combine(dir.FullName, "src")) &&
                Directory.Exists(IoPath.Combine(dir.FullName, "tests")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("未找到仓库根目录（需同时包含 src/ 与 tests/）。");
    }
}
