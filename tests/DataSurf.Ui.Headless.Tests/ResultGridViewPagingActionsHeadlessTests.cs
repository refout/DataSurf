using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Desktop.Grid.View;
using FluentIcons.Avalonia.Fluent;
using FluentIcons.Common;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 分页动作无头装配：首 / 上 / 下 / 末导航按 1-based 页位换算并在边界置灰，
/// Reload 触发重查事件，分页开关隐藏整条分页条但保留右下药丸，更改页面大小分组随预设生效。
/// </summary>
public sealed class ResultGridViewPagingActionsHeadlessTests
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
    public async Task NavigationUsesOneBasedPageAndGreysOutEdges()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult(13));
                grid.PageSize = 5;

                var (first, prev, next, last, _) = grid.PagingNavigationButtonsForTest;
                Assert.NotNull(first);
                Assert.NotNull(prev);
                Assert.NotNull(next);
                Assert.NotNull(last);

                var initial = new
                {
                    Page = grid.CurrentPage,
                    Count = grid.PageCount,
                    First = first!.IsEnabled,
                    Prev = prev!.IsEnabled,
                    Next = next!.IsEnabled,
                    Last = last!.IsEnabled,
                };

                next!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var page2 = new
                {
                    Page = grid.CurrentPage,
                    First = first.IsEnabled,
                    Prev = prev.IsEnabled,
                    Next = next.IsEnabled,
                    Last = last.IsEnabled,
                };

                next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var page3 = new
                {
                    Page = grid.CurrentPage,
                    Next = next.IsEnabled,
                    Last = last.IsEnabled,
                    First = first.IsEnabled,
                    Prev = prev.IsEnabled,
                };

                // 末页再点下一页：页码不动，按钮保持置灰。
                next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var stillLast = grid.CurrentPage;

                prev!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var back2 = grid.CurrentPage;

                first!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var back1 = new { Page = grid.CurrentPage, First = first.IsEnabled, Prev = prev.IsEnabled };

                last!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var toLast = grid.CurrentPage;

                return new { initial, page2, page3, stillLast, back2, back1, toLast };
            },
            CancellationToken.None);

        Assert.Equal(3, report.initial.Count);
        Assert.Equal(1, report.initial.Page);
        Assert.False(report.initial.First);
        Assert.False(report.initial.Prev);
        Assert.True(report.initial.Next);
        Assert.True(report.initial.Last);

        Assert.Equal(2, report.page2.Page);
        Assert.True(report.page2.First);
        Assert.True(report.page2.Prev);
        Assert.True(report.page2.Next);
        Assert.True(report.page2.Last);

        Assert.Equal(3, report.page3.Page);
        Assert.False(report.page3.Next);
        Assert.False(report.page3.Last);
        Assert.True(report.page3.First);
        Assert.True(report.page3.Prev);

        Assert.Equal(3, report.stillLast);
        Assert.Equal(2, report.back2);
        Assert.Equal(1, report.back1.Page);
        Assert.False(report.back1.First);
        Assert.False(report.back1.Prev);
        Assert.Equal(3, report.toLast);
    }

    [Fact]
    public async Task ReloadActionRaisesReloadRequested()
    {
        var session = HeadlessFixture.Session;
        var fired = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult(13));

                var reload = grid.PagingNavigationButtonsForTest.Reload;
                Assert.NotNull(reload);

                var count = 0;
                grid.ReloadRequested += () => count++;
                reload!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return count;
            },
            CancellationToken.None);

        Assert.Equal(1, fired);
    }

    [Fact]
    public async Task ShowPaginationToggleHidesBarButKeepsPill()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult(13));
                var pillBefore = grid.RowCountPillForTest;
                var visibleBefore = grid.PagingBarVisibleForTest;

                grid.TogglePagingBar();
                var hidden = new { Bar = grid.PagingBarVisibleForTest, Pill = grid.RowCountPillForTest };

                grid.TogglePagingBar();
                var restored = grid.PagingBarVisibleForTest;

                // 经 ▾ 浮层的分页开关项再切一次：隐藏整条，药丸保留。
                var flyout = pillBefore!.BuildDropdownFlyout();
                var toggle = flyout.Items
                    .OfType<MenuItem>()
                    .First(item => ((string)item.Header!).Contains("分页"));
                toggle.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                var viaFlyout = new { Bar = grid.PagingBarVisibleForTest, Pill = grid.RowCountPillForTest };

                return new { visibleBefore, hidden, restored, viaFlyout };
            },
            CancellationToken.None);

        Assert.True(report.visibleBefore);
        Assert.False(report.hidden.Bar);
        Assert.NotNull(report.hidden.Pill);
        Assert.True(report.restored);
        Assert.False(report.viaFlyout.Bar);
        Assert.NotNull(report.viaFlyout.Pill);
    }

    [Fact]
    public async Task ChangePageSizeGroupHeaderAndPresetApply()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult(13));
                var pill = grid.RowCountPillForTest!;
                var flyout = pill.BuildDropdownFlyout();

                var headers = flyout.Items
                    .OfType<MenuItem>()
                    .Select(static item => (string)item.Header!)
                    .ToList();
                var headerItem = flyout.Items.OfType<MenuItem>().First();

                var preset = flyout.Items
                    .OfType<MenuItem>()
                    .First(item => (string)item.Header! == "10");
                preset.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

                return new
                {
                    FirstHeader = headers[0],
                    HeaderEnabled = headerItem.IsEnabled,
                    PageSize = grid.PageSize,
                    PageCount = grid.PageCount,
                };
            },
            CancellationToken.None);

        Assert.Equal("更改页面大小", report.FirstHeader);
        Assert.False(report.HeaderEnabled);
        Assert.Equal(10, report.PageSize);
        Assert.Equal(2, report.PageCount);
    }

    [Fact]
    public async Task ClusterIsRightAlignedBottomRightAndHoldsBarAndPillTogether()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult(24));

                var cluster = grid.PagingClusterForTest;
                Assert.NotNull(cluster);
                var pill = grid.RowCountPillForTest;
                var bar = grid.PagingBarForTest;
                var status = grid.PagingStatusForTest;

                // 窄窗复核：整簇仍贴右，不回退居中、不换行。
                window.Measure(new Size(600, 400));
                window.Arrange(new Rect(0, 0, 600, 400));
                Dispatcher.UIThread.RunJobs();

                return new
                {
                    ClusterAlign = cluster!.HorizontalAlignment,
                    ClusterVertical = cluster.VerticalAlignment,
                    ClusterMargin = cluster.Margin,
                    PillParent = pill!.Parent,
                    BarParent = bar!.Parent,
                    BarParentInCluster = ReferenceEquals(bar!.Parent, cluster),
                    PillParentInCluster = ReferenceEquals(pill.Parent, cluster),
                    StatusInsideBar = ReferenceEquals(status!.Parent?.Parent, bar),
                    StatusWrap = status.TextWrapping,
                    ClusterChildCount = cluster.Children.Count,
                };
            },
            CancellationToken.None);

        Assert.Equal(HorizontalAlignment.Right, report.ClusterAlign);
        Assert.Equal(VerticalAlignment.Bottom, report.ClusterVertical);
        Assert.Equal(16, report.ClusterMargin.Right);
        Assert.Equal(16, report.ClusterMargin.Bottom);
        Assert.True(report.BarParentInCluster);
        Assert.True(report.PillParentInCluster);
        Assert.Same(report.BarParent, report.PillParent);
        Assert.True(report.StatusInsideBar);
        Assert.Equal(TextWrapping.NoWrap, report.StatusWrap);
        Assert.Equal(2, report.ClusterChildCount);
    }

    [Fact]
    public async Task NavigationButtonsUseFluentChevronIcons()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult(13));

                var (first, prev, next, last, reload) = grid.PagingNavigationButtonsForTest;
                return new
                {
                    First = (first?.Content as FluentIcon)?.Icon,
                    Previous = (prev?.Content as FluentIcon)?.Icon,
                    Next = (next?.Content as FluentIcon)?.Icon,
                    Last = (last?.Content as FluentIcon)?.Icon,
                    Reload = (reload?.Content as FluentIcon)?.Icon,
                };
            },
            CancellationToken.None);

        Assert.Equal(Icon.ChevronDoubleLeft, report.First);
        Assert.Equal(Icon.ChevronLeft, report.Previous);
        Assert.Equal(Icon.ChevronRight, report.Next);
        Assert.Equal(Icon.ChevronDoubleRight, report.Last);
        Assert.Equal(Icon.ArrowSync, report.Reload);
    }
}
