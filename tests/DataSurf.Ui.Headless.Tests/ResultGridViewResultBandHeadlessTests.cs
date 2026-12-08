using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Desktop.Grid.View;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 结果区布局无头断言：默认状态没有高度大于 0 的聚合条 / 底部占位容器，网格占满可用高度；
/// 聚合视图是可选浮层，启用后才浮出且不永久压缩网格，关闭后高度立即恢复；分页药丸留在覆盖层并贴右下角。
/// </summary>
public sealed class ResultGridViewResultBandHeadlessTests
{
    private const double Width = 800;
    private const double Height = 400;
    private const double Tolerance = 1.0;

    private static QueryResult SampleResult(int rows, int columns)
    {
        var columnsList = Enumerable.Range(0, columns)
            .Select(index => new ColumnInfo("c" + index, "bigint", false, index, IsPrimaryKey: index == 0))
            .ToArray();
        var values = Enumerable.Range(1, rows)
            .Select(row => Enumerable.Range(0, columns).Select(column => (object?)(long)(row + column)).ToArray())
            .ToList<object?[]>();
        return new QueryResult(columnsList, values, rows, TimeSpan.Zero, null);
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
        Relayout(window);
        return grid;
    }

    private static void Relayout(Window window)
    {
        window.Measure(new Size(Width, Height));
        window.Arrange(new Rect(0, 0, Width, Height));
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public async Task DefaultStateHasNoBottomPlaceholderBandAndGridFillsHost()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult(rows: 1, columns: 2));
                Relayout(window);

                var content = grid.ResultContentPanelForTest!;
                var host = grid.ResultOverlayHostForTest!;
                var bar = grid.AggregateBarForTest!;
                var resultGrid = grid.ResultGridForTest!;

                var bottomDockedChildren = content.Children
                    .Where(child => DockPanel.GetDock(child) == Dock.Bottom)
                    .ToArray();

                return new
                {
                    BarParentIsOverlay = ReferenceEquals(bar.Parent, host),
                    BarParentIsContent = ReferenceEquals(bar.Parent, content),
                    BarVisible = bar.IsVisible,
                    BarHeight = bar.Height,
                    BarDesiredHeight = bar.DesiredSize.Height,
                    BottomDockedChildCount = bottomDockedChildren.Length,
                    HostHeight = host.Bounds.Height,
                    GridHeight = resultGrid.Bounds.Height,
                };
            },
            CancellationToken.None);

        // 聚合浮层挂在网格覆盖层，不再作为内容区底部 Dock 槽位。
        Assert.True(report.BarParentIsOverlay);
        Assert.False(report.BarParentIsContent);

        // 默认未启用：不可见、高度为 0，不留下任何高度大于 0 的底部占位容器。
        Assert.False(report.BarVisible);
        Assert.Equal(ResultGridView.AggregateBarHiddenHeight, report.BarHeight, Tolerance);
        Assert.Equal(0, report.BarDesiredHeight, Tolerance);
        Assert.Equal(0, report.BottomDockedChildCount);

        // 网格实际高度等于覆盖层（结果区可用）高度。
        Assert.Equal(report.HostHeight, report.GridHeight, Tolerance);
    }

    [Fact]
    public async Task AggregateOverlayFloatsWithoutPermanentCompressionThenRestores()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult(rows: 12, columns: 3));
                Relayout(window);

                var host = grid.ResultOverlayHostForTest!;
                var bar = grid.AggregateBarForTest!;
                var resultGrid = grid.ResultGridForTest!;

                var gridHeightHidden = resultGrid.Bounds.Height;
                var hostHeightHidden = host.Bounds.Height;

                grid.AggregationVisible = true;
                Relayout(window);
                var shownVisible = bar.IsVisible;
                var shownBarHeight = bar.Bounds.Height;
                var gridHeightShown = resultGrid.Bounds.Height;
                var hostHeightShown = host.Bounds.Height;

                grid.AggregationVisible = false;
                Relayout(window);
                var restoredVisible = bar.IsVisible;
                var restoredDesiredHeight = bar.DesiredSize.Height;
                var restoredGridHeight = resultGrid.Bounds.Height;
                var restoredHostHeight = host.Bounds.Height;

                return new
                {
                    gridHeightHidden,
                    hostHeightHidden,
                    shownVisible,
                    shownBarHeight,
                    gridHeightShown,
                    hostHeightShown,
                    restoredVisible,
                    restoredDesiredHeight,
                    restoredGridHeight,
                    restoredHostHeight,
                };
            },
            CancellationToken.None);

        // 启用后浮层出现且高度大于 0；网格与宿主高度不被永久压缩。
        Assert.True(report.shownVisible);
        Assert.True(report.shownBarHeight > 0);
        Assert.Equal(report.hostHeightHidden, report.hostHeightShown, Tolerance);
        Assert.Equal(report.gridHeightHidden, report.gridHeightShown, Tolerance);

        // 关闭后浮层布局占位归零，网格高度立即恢复到默认口径。
        Assert.False(report.restoredVisible);
        Assert.Equal(0, report.restoredDesiredHeight, Tolerance);
        Assert.Equal(report.hostHeightHidden, report.restoredHostHeight, Tolerance);
        Assert.Equal(report.gridHeightHidden, report.restoredGridHeight, Tolerance);
    }

    [Fact]
    public async Task PillResidesInOverlayHostAnchoredBottomRight()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult(rows: 5, columns: 2));
                Relayout(window);

                var host = grid.ResultOverlayHostForTest!;
                var cluster = grid.PagingClusterForTest!;
                var pill = grid.RowCountPillForTest!;
                Assert.NotNull(pill);

                return new
                {
                    PillParentIsCluster = ReferenceEquals(pill!.Parent, cluster),
                    ClusterParentIsOverlay = ReferenceEquals(cluster.Parent, host),
                    cluster.HorizontalAlignment,
                    cluster.VerticalAlignment,
                    HostWidth = host.Bounds.Width,
                    HostHeight = host.Bounds.Height,
                    ClusterRight = cluster.Bounds.Right,
                    ClusterBottom = cluster.Bounds.Bottom,
                    MarginRight = cluster.Margin.Right,
                    MarginBottom = cluster.Margin.Bottom,
                };
            },
            CancellationToken.None);

        Assert.True(report.PillParentIsCluster);
        Assert.True(report.ClusterParentIsOverlay);
        Assert.Equal(HorizontalAlignment.Right, report.HorizontalAlignment);
        Assert.Equal(VerticalAlignment.Bottom, report.VerticalAlignment);

        // 整簇命中矩形贴覆盖层右下角（右 / 下各留 16px 边距），浮在网格之上，不挤压网格高度。
        Assert.Equal(report.HostWidth - report.MarginRight, report.ClusterRight, Tolerance);
        Assert.Equal(report.HostHeight - report.MarginBottom, report.ClusterBottom, Tolerance);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(37, 3)]
    public async Task SparseAndDenseResultsHaveNoDeadBottomBand(int rows, int columns)
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult(rows, columns));
                Relayout(window);

                var content = grid.ResultContentPanelForTest!;
                var host = grid.ResultOverlayHostForTest!;
                var bar = grid.AggregateBarForTest!;
                var resultGrid = grid.ResultGridForTest!;

                var bottomPlaceholderBands = content.Children
                    .Where(child => DockPanel.GetDock(child) == Dock.Bottom && child.IsVisible && child.Bounds.Height > 0)
                    .ToArray();

                return new
                {
                    BarDesiredHeight = bar.DesiredSize.Height,
                    BottomPlaceholderBandCount = bottomPlaceholderBands.Length,
                    HostHeight = host.Bounds.Height,
                    GridHeight = resultGrid.Bounds.Height,
                };
            },
            CancellationToken.None);

        Assert.Equal(0, report.BarDesiredHeight, Tolerance);
        Assert.Equal(report.HostHeight, report.GridHeight, Tolerance);

        // 底部 Dock 槽位不允许出现可见且有高度的死白带；顶部 ORDER BY 条不在本断言范围内。
        Assert.Equal(0, report.BottomPlaceholderBandCount);
    }
}
