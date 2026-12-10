using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Abstractions;
using DataSurf.Desktop.Grid.View;
using FluentIcons.Avalonia.Fluent;
using FluentIcons.Common;
using IoPath = System.IO.Path;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 列头排序标记 / 筛选漏斗无头回归：图标一律走 FluentIcons 控件，方框尺寸不超过列名文字；
/// 单键只画箭头、双键级别号跟随列名字号；最小列宽下列名优先截断，图标不被压扁或越界。
/// 字符 / 手绘几何不得回退，源码禁字扫描在 <see cref="源码不含字符或三角字形充当图标"/>。
/// 本类读 ResultGridView 缩放派生的列头静态尺寸，挂进不并行的静态口径集合
/// （见 <see cref="ShellWindowStaticStateCollection"/>），避免与外壳构造用例互相踩状态。
/// </summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class ResultGridViewHeaderIconHeadlessTests
{
    private static readonly char[] TriangleGlyphs = ['▲', '▼', '▽', '△', '▴', '▵', '▾', '▿'];

    private static readonly char[] PagingGlyphs = ['«', '‹', '›', '»', '⟳', '⚙'];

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
    public async Task 漏斗与未排序槽均为FluentIcon且字形枚举正确()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                LoadSample(grid);

                var idle = grid.SortSlotContentForTest(0);
                var idleIcons = new[] { idle! }.Concat(idle!.GetVisualDescendants()).OfType<FluentIcon>().ToArray();
                var funnel = grid.HeaderFunnelIconForTest(0);
                return new
                {
                    IdleIconCount = idleIcons.Length,
                    IdleUp = idleIcons.Any(icon => icon.Icon == Icon.ArrowSortUp),
                    IdleDown = idleIcons.Any(icon => icon.Icon == Icon.ArrowSortDown),
                    FunnelIcon = funnel?.Icon,
                };
            },
            CancellationToken.None);

        Assert.Equal(2, report.IdleIconCount);
        Assert.True(report.IdleUp);
        Assert.True(report.IdleDown);
        Assert.NotNull(report.FunnelIcon);
        Assert.Equal(Icon.Filter, report.FunnelIcon);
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
                    FunnelWidth = grid.HeaderFunnelIconForTest(0)?.Width,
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
                var arrow = IconWithTag(content, "sort-arrow");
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
                var arrow = IconWithTag(content, "sort-arrow");
                var number = new[] { content! }.Concat(content!.GetVisualDescendants())
                    .OfType<TextBlock>().FirstOrDefault(node => int.TryParse(node.Text, out _));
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
    public async Task 漏斗为FluentIcon填充剪影且收在十二方框内()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                ResultGridView.ZoomPercent = 100;
                var window = new Window();
                var grid = HostInWindow(window);
                LoadSample(grid);

                var funnel = grid.HeaderFunnelIconForTest(0);
                return new
                {
                    FunnelIcon = funnel?.Icon,
                    ForegroundIsSet = funnel?.Foreground is not null,
                    FunnelWidth = funnel?.Width,
                    FunnelHeight = funnel?.Height,
                    BoxSize = ResultGridView.HeaderIconBoxSize,
                };
            },
            CancellationToken.None);

        Assert.NotNull(report.FunnelIcon);
        Assert.Equal(Icon.Filter, report.FunnelIcon);
        Assert.True(report.ForegroundIsSet);
        Assert.Equal(report.BoxSize, report.FunnelWidth!.Value, 6);
        Assert.Equal(report.BoxSize, report.FunnelHeight!.Value, 6);
    }

    [Fact]
    public async Task 源码不含字符或三角字形充当图标()
    {
        var session = HeadlessFixture.Session;
        var sources = await session.Dispatch(
            () =>
            {
                var root = FindRepoRoot();
                return new[]
                {
                    new
                    {
                        Text = File.ReadAllText(IoPath.Combine(root, "src", "DataSurf.Desktop", "Grid", "View", "ResultGridView.Rendering.cs")),
                        Glyphs = TriangleGlyphs,
                    },
                    new
                    {
                        Text = File.ReadAllText(IoPath.Combine(root, "src", "DataSurf.Desktop", "Grid", "View", "ResultGridView.P3FloatingBar.cs")),
                        Glyphs = PagingGlyphs,
                    },
                    new
                    {
                        Text = File.ReadAllText(IoPath.Combine(root, "src", "DataSurf.Desktop", "Grid", "Editing", "CellMaximizedBar.cs")),
                        Glyphs = new[] { '‹', '›' },
                    },
                };
            },
            CancellationToken.None);

        foreach (var source in sources)
        {
            foreach (var glyph in source.Glyphs)
            {
                Assert.DoesNotContain(glyph, source.Text);
            }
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
                    FunnelWidth = grid.HeaderFunnelIconForTest(0)?.Width,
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
