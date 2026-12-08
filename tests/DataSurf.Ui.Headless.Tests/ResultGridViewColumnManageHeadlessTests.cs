using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Desktop.Grid.Manage;
using DataSurf.Desktop.Grid.View;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 列管理面板无头回归：隐藏后列数与可见序、快照恢复、取消回滚、搜索不改勾选、
/// 全不选时冻结列夹紧，以及右键菜单与 Ctrl+F12 命中同一入口。
/// 面板像素细节不在无头环境核验，挂待实拍。
/// </summary>
public sealed class ResultGridViewColumnManageHeadlessTests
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

    private static int[] VisibleIndexes(ResultGridView grid) =>
        Enumerable.Range(0, grid.ColumnCount).Where(grid.IsColumnVisible).ToArray();

    [Fact]
    public async Task 隐藏一列后总列数不变可见列序符合预期()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult());

                grid.SetColumnVisible(1, false);

                return new { grid.ColumnCount, Visible = VisibleIndexes(grid), grid.HiddenColumnCount };
            },
            CancellationToken.None);

        Assert.Equal(3, report.ColumnCount);
        Assert.Equal(new[] { 0, 2 }, report.Visible);
        Assert.Equal(1, report.HiddenColumnCount);
    }

    [Fact]
    public async Task 恢复默认后勾选与快照一致()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult());
                var model = new ColumnManageModel(grid.ColumnManageEntries());

                grid.ApplyColumnVisibility(new Dictionary<int, bool> { [1] = false, [2] = false });
                var beforeRestore = VisibleIndexes(grid);

                model.RestoreSnapshot();
                grid.ApplyColumnVisibility(model.Snapshot);

                return new { beforeRestore, afterRestore = VisibleIndexes(grid), checks = model.Current };
            },
            CancellationToken.None);

        Assert.Equal(new[] { 0 }, report.beforeRestore);
        Assert.Equal(new[] { 0, 1, 2 }, report.afterRestore);
        Assert.All(report.checks.Values, Assert.True);
    }

    [Fact]
    public async Task 取消回滚还原可见性与勾选状态()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult());
                var model = new ColumnManageModel(grid.ColumnManageEntries());

                model.SetChecked(1, false);
                model.SetChecked(2, false);
                grid.SetColumnVisible(1, false);
                grid.SetColumnVisible(2, false);
                var previewVisible = VisibleIndexes(grid);

                // 取消路径：先还原视图可见性，再把勾选表退回快照。
                grid.ApplyColumnVisibility(model.Snapshot);
                model.RestoreSnapshot();

                return new
                {
                    previewVisible,
                    rolledBackVisible = VisibleIndexes(grid),
                    check1 = model.IsChecked(1),
                    check2 = model.IsChecked(2),
                };
            },
            CancellationToken.None);

        Assert.Equal(new[] { 0 }, report.previewVisible);
        Assert.Equal(new[] { 0, 1, 2 }, report.rolledBackVisible);
        Assert.True(report.check1);
        Assert.True(report.check2);
    }

    [Fact]
    public async Task 搜索过滤只影响列表显示不改动勾选状态()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult());
                var model = new ColumnManageModel(grid.ColumnManageEntries());

                model.SetChecked(1, false);
                var matchedById = model.Filter("id").Select(static entry => entry.Index).ToArray();
                var matchedByName = model.Filter("NAME").Select(static entry => entry.Index).ToArray();
                var all = model.Filter(string.Empty).Count;

                return new
                {
                    matchedById,
                    matchedByName,
                    all,
                    check1StillUnchecked = !model.IsChecked(1),
                    check0 = model.IsChecked(0),
                    check2 = model.IsChecked(2),
                };
            },
            CancellationToken.None);

        Assert.Equal(new[] { 0 }, report.matchedById);
        Assert.Equal(new[] { 1 }, report.matchedByName);
        Assert.Equal(3, report.all);
        Assert.True(report.check1StillUnchecked);
        Assert.True(report.check0);
        Assert.True(report.check2);
    }

    [Fact]
    public async Task 全不选后允许全隐藏冻结列数夹紧到零且无异常()
    {
        // 策略口径：与 DataGrid 行为一致，允许零可见列；冻结列数大于剩余可见列数时夹到可见列数，不抛异常。
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult());
                grid.FreezeFirstColumn(true);
                var frozenBefore = grid.PinnedColumnCount;

                var model = new ColumnManageModel(grid.ColumnManageEntries());
                model.CheckAll(false);
                grid.ApplyColumnVisibility(model.Current);

                return new
                {
                    frozenBefore,
                    visible = VisibleIndexes(grid),
                    frozenAfter = grid.PinnedColumnCount,
                };
            },
            CancellationToken.None);

        Assert.Equal(1, report.frozenBefore);
        Assert.Empty(report.visible);
        Assert.Equal(0, report.frozenAfter);
    }

    [Fact]
    public async Task 右键菜单项与CtrlF12命中同一入口()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(SampleResult());
                var openerCalls = new List<ColumnManageModel>();
                grid.ManageDialogOpenerForTest = (_, _, model) =>
                {
                    openerCalls.Add(model);
                    return Task.FromResult<bool?>(true);
                };

                grid.DebugInvokeHeaderMenuItem("ManageColumns");
                grid.RaiseManageColumnsKeyForTest(Key.F12, KeyModifiers.Control);
                // 不带修饰键的 F12 不应触发。
                grid.RaiseManageColumnsKeyForTest(Key.F12, KeyModifiers.None);
                Dispatcher.UIThread.RunJobs();

                return new { grid.ManageColumnsEntryCountForTest, openerCalls.Count };
            },
            CancellationToken.None);

        Assert.Equal(2, report.ManageColumnsEntryCountForTest);
        Assert.Equal(2, report.Count);
    }
}
