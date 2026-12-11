using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Core.Results.GridParity;
using DataSurf.Desktop.Grid.Filtering;
using DataSurf.Desktop.Grid.View;
using DataSurf.Desktop.Schema.Tree.Completion;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// D21 四期：条件对话框多行谓词（AND/OR 连接、上限 8、删行归位）与共享筛选表达式历史
/// （会话内存、去重、上限 20、↑/↓ 回填并执行）无头实测。
/// </summary>
public sealed class GridCriteriaMultiConditionHeadlessTests
{
    private static QueryResult FixtureResult()
    {
        var columns = new[]
        {
            new ColumnInfo("id", "integer", false, 0),
            new ColumnInfo("name", "character varying", false, 1),
        };
        var rows = new object?[][]
        {
            new object?[] { 1, "Alice" },
            new object?[] { 150, "Bob" },
            new object?[] { 120, "Anna" },
            new object?[] { 90, "albert" },
        };
        return new QueryResult(columns, rows, rows.Length, TimeSpan.Zero, null);
    }

    [Fact]
    public async Task TwoRowsAnd_CompoundsExpression_MatchesOneRow()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var result = FixtureResult();
                var dialog = Arrange(result);
                dialog.SetRowValueForTest(0, "id > 100");
                dialog.AddRowForTest();
                dialog.SetRowValueForTest(1, "name = Bob");
                dialog.SetRowConnectorForTest(1, isAnd: true);

                var criteria = dialog.BuildCriteriaForTest();

                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(result);
                grid.SetColumnCondition(0, criteria.Expression);

                return new { criteria.Expression, rows = grid.VisibleRowCount };
            },
            CancellationToken.None);

        Assert.Equal("id > 100 AND name = Bob", report.Expression);
        Assert.Equal(1, report.rows);
    }

    [Fact]
    public async Task TwoRowsOr_CompoundsExpression_MatchesThreeRows()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var result = FixtureResult();
                var dialog = Arrange(result);
                dialog.SetRowValueForTest(0, "id > 100");
                dialog.AddRowForTest();
                dialog.SetRowValueForTest(1, "name = Alice");
                dialog.SetRowConnectorForTest(1, isAnd: false);

                var criteria = dialog.BuildCriteriaForTest();

                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(result);
                grid.SetColumnCondition(0, criteria.Expression);

                return new { criteria.Expression, rows = grid.VisibleRowCount };
            },
            CancellationToken.None);

        Assert.Equal("id > 100 OR name = Alice", report.Expression);
        Assert.Equal(3, report.rows);
    }

    [Fact]
    public async Task DeleteFirstRow_ConnectorRepositioned_SingleRowResult()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var result = FixtureResult();
                var dialog = Arrange(result);
                dialog.SetRowValueForTest(0, "id > 100");
                dialog.AddRowForTest();
                dialog.SetRowValueForTest(1, "name = Bob");

                dialog.RemoveRowForTest(0);

                var criteria = dialog.BuildCriteriaForTest();
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(result);
                grid.SetColumnCondition(0, criteria.Expression);

                return new
                {
                    rowCount = dialog.RowCountForTest,
                    connectorVisible = dialog.RowConnectorVisibleForTest(0),
                    criteria.Expression,
                    rows = grid.VisibleRowCount,
                };
            },
            CancellationToken.None);

        Assert.Equal(1, report.rowCount);
        Assert.False(report.connectorVisible);
        Assert.Equal("name = Bob", report.Expression);
        Assert.Equal(1, report.rows);
    }

    [Fact]
    public async Task AtLimit_AddDisabled_HintEqualsResxValue()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var result = FixtureResult();
                var dialog = Arrange(result);
                for (var i = 1; i < GridCriteriaDialog.MaxConditionRows; i++)
                {
                    dialog.AddRowForTest();
                }

                return new
                {
                    rowCount = dialog.RowCountForTest,
                    addEnabled = dialog.AddRowButtonEnabledForTest,
                    hint = dialog.LimitHintTextForTest,
                };
            },
            CancellationToken.None);

        Assert.Equal(GridCriteriaDialog.MaxConditionRows, report.rowCount);
        Assert.False(report.addEnabled);
        Assert.Equal(DataSurf.Desktop.Localization.Ui.T("Grid Criteria Limit Reached", GridCriteriaDialog.MaxConditionRows), report.hint);
    }

    [Fact]
    public async Task HistorySelect_WritesBackAndApplies_SameRowCountAsDirectInput()
    {
        FilterHistoryStore.FilterExpression.Clear();
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var result = FixtureResult();
                var window = new Window();
                var grid = new ResultGridView();
                var box = new FilterCompletionBox(string.Empty)
                {
                    History = FilterHistoryStore.FilterExpression,
                    HistoryCapacity = FilterHistoryStore.FilterExpressionHistoryLimit,
                };
                bool handlerRan = false;
                box.Box.TextChanged += (_, _) => { handlerRan = true; grid.SetFilter(box.Text); };
                window.Content = new StackPanel { Children = { box, grid } };
                window.Show();
                window.Measure(new Size(800, 400));
                window.Arrange(new Rect(0, 0, 800, 400));
                Dispatcher.UIThread.RunJobs();
                grid.SetResult(result);

                FilterHistoryStore.FilterExpression.Add("id > 100", FilterHistoryStore.FilterExpressionHistoryLimit);

                grid.SetFilter("id > 100");
                var direct = grid.VisibleRowCount;
                grid.SetFilter("");
                box.RaiseKeyForTest(Key.Down);
                Dispatcher.UIThread.RunJobs();

                return new
                {
                    writtenBack = box.Text,
                    afterHistory = grid.VisibleRowCount,
                    direct,
                    handlerRan,
                };
            },
            CancellationToken.None);

        Assert.Equal("id > 100", report.writtenBack);
        Assert.True(report.handlerRan);
        Assert.Equal(report.direct, report.afterHistory);
        Assert.Equal(2, report.direct);

        Assert.Equal("id > 100", report.writtenBack);
        Assert.Equal(report.direct, report.afterHistory);
        Assert.Equal(2, report.direct);
    }

    [Fact]
    public async Task DialogSubmit_ExpressionEntersSharedHistory()
    {
        FilterHistoryStore.FilterExpression.Clear();
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var result = FixtureResult();
                var dialog = Arrange(result);
                dialog.SetRowValueForTest(0, "name = Alice");
                var criteria = dialog.BuildCriteriaForTest();
                dialog.RecordToHistoryForTest(criteria);

                return FilterHistoryStore.FilterExpression.Entries;
            },
            CancellationToken.None);

        Assert.Contains("name = Alice", report);
    }

    [Fact]
    public async Task EmptyHistory_UpDown_NoCrash_NoChange()
    {
        FilterHistoryStore.FilterExpression.Clear();
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var box = new FilterCompletionBox(string.Empty)
                {
                    History = FilterHistoryStore.FilterExpression,
                };
                box.RaiseKeyForTest(Key.Up);
                box.RaiseKeyForTest(Key.Down);

                return box.Text;
            },
            CancellationToken.None);

        Assert.Empty(report);
    }

    private static GridCriteriaDialog Arrange(QueryResult result)
    {
        EnsureTheme();
        var dialog = new GridCriteriaDialog(
            "id",
            string.Empty,
            result.Columns,
            result.Rows);
        dialog.Show();
        dialog.Measure(new Size(420, 220));
        dialog.Arrange(new Rect(0, 0, 420, 220));
        Dispatcher.UIThread.RunJobs();
        return dialog;
    }

    private static ResultGridView HostInWindow(Window window)
    {
        EnsureTheme();
        var grid = new ResultGridView();
        window.Content = grid;
        window.Show();
        window.Measure(new Size(800, 400));
        window.Arrange(new Rect(0, 0, 800, 400));
        Dispatcher.UIThread.RunJobs();
        return grid;
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }
}
