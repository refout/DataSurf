using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Desktop.Grid.View;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// ORDER BY 条无头交互：回车解析下推、失败保留原序并还原文本、Esc 放弃编辑、Alt+↓ 历史入口。
/// 解析规则本身由 Core 层 <c>OrderByExpressionTests</c> 覆盖，这里只验网格接线。
/// </summary>
public sealed class ResultGridViewOrderBarHeadlessTests
{
    private static QueryResult SampleResult() => new(
        new[]
        {
            new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true),
            new ColumnInfo("amount", "numeric", true, 1),
        },
        new List<object?[]> { new object?[] { 1L, 10m } },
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

    [Fact]
    public async Task EnterAppliesParsedOrderAndRecordsHistory()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult());
                grid.ClearOrderHistoryForTest();
                List<(string Column, bool Descending)>? orders = null;
                grid.OrderByReplaced += value => orders = value.ToList();
                grid.RefreshOrderBar();

                grid.SetOrderBarTextForTest("amount desc, id");
                grid.RaiseOrderBarKeyForTest(Key.Enter);

                return new
                {
                    orders,
                    barText = grid.OrderBarText,
                    historyFirst = grid.OrderHistoryEntriesForTest[0],
                };
            },
            CancellationToken.None);

        Assert.NotNull(report.orders);
        Assert.Equal(2, report.orders!.Count);
        Assert.Equal("amount", report.orders[0].Column);
        Assert.True(report.orders[0].Descending);
        Assert.Equal("id", report.orders[1].Column);
        Assert.False(report.orders[1].Descending);
        Assert.Equal("ORDER BY amount DESC, id", report.barText);
        Assert.Equal("amount DESC, id", report.historyFirst);
    }

    [Fact]
    public async Task InvalidColumnKeepsPreviousOrderAndRestoresText()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult());
                grid.ClearOrderHistoryForTest();
                var pushCount = 0;
                string? status = null;
                grid.OrderByReplaced += _ => pushCount++;
                grid.StatusRequested += message => status = message;
                grid.RefreshOrderBar();

                grid.SetOrderBarTextForTest("amount");
                grid.RaiseOrderBarKeyForTest(Key.Enter);
                var firstPush = pushCount;

                grid.SetOrderBarTextForTest("missing");
                grid.RaiseOrderBarKeyForTest(Key.Enter);

                return new { firstPush, pushCount, status, barText = grid.OrderBarText };
            },
            CancellationToken.None);

        Assert.Equal(1, report.firstPush);
        Assert.Equal(1, report.pushCount);
        Assert.False(string.IsNullOrEmpty(report.status));
        Assert.Equal("ORDER BY amount", report.barText);
    }

    [Fact]
    public async Task EscapeRestoresCommittedTextWithoutTouchingOrder()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult());
                grid.SortOrders = new[] { ("amount", true) };
                grid.RefreshOrderBar();

                grid.SetOrderBarTextForTest("id asc");
                grid.RaiseOrderBarKeyForTest(Key.Escape);

                return grid.OrderBarText;
            },
            CancellationToken.None);

        Assert.Equal("ORDER BY amount DESC", report);
    }

    [Fact]
    public async Task AltDownOpensHistoryWithRecordedEntry()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult());
                grid.ClearOrderHistoryForTest();
                grid.RefreshOrderBar();

                grid.SetOrderBarTextForTest("amount");
                grid.RaiseOrderBarKeyForTest(Key.Enter);
                var entriesBefore = grid.OrderHistoryEntriesForTest.ToArray();

                grid.RaiseOrderBarKeyForTest(Key.Down, KeyModifiers.Alt);

                return new { entriesBefore, isOpen = grid.OrderHistoryIsOpenForTest };
            },
            CancellationToken.None);

        Assert.Contains("amount", report.entriesBefore);
        Assert.True(report.isOpen);
    }
}
