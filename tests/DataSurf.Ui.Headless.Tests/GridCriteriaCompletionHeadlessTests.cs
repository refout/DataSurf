using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Core.Results.GridParity;
using DataSurf.Desktop.Grid.Filtering;
using DataSurf.Desktop.Grid.View;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 列头「编辑条件」对话框无头实测：值位给当前结果集该列去重样本前 N=20 个，按前缀过滤，
/// 长值视觉截断但写回原值；值框可录入「列 运算符 值」覆盖列选择；提交表达式与主筛选框同引擎同行数。
/// </summary>
public sealed class GridCriteriaCompletionHeadlessTests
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
    public async Task TypingPrefix_OpensCompletionWithMatchingColumnNames()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var dialog = Arrange(new[] { "id", "name", "email" });
                var box = dialog.ValueBoxForTest;

                box.TypeCharForTest("em");

                return new
                {
                    isOpen = box.CompletionIsOpenForTest,
                    count = box.CompletionCandidateCountForTest,
                    items = box.CompletionItemsForTest.Select(static item => item.Text).ToArray(),
                };
            },
            CancellationToken.None);

        Assert.True(report.isOpen);
        Assert.Equal(1, report.count);
        Assert.Equal(new[] { "email" }, report.items);
    }

    [Fact]
    public async Task EnterAcceptsSelectedCandidate_ReplacesPrefixAndCloses()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var dialog = Arrange(new[] { "id", "name" });
                var box = dialog.ValueBoxForTest;

                box.TypeCharForTest("i");
                var wasOpen = box.CompletionIsOpenForTest;
                box.RaiseKeyForTest(Key.Return);

                return new
                {
                    wasOpen,
                    text = box.Text,
                    isOpen = box.CompletionIsOpenForTest,
                };
            },
            CancellationToken.None);

        Assert.True(report.wasOpen);
        Assert.Equal("id", report.text);
        Assert.False(report.isOpen);
    }

    [Fact]
    public async Task EscapeClosesPopup_KeepsTypedText()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var dialog = Arrange(new[] { "id", "name" });
                var box = dialog.ValueBoxForTest;

                box.TypeCharForTest("n");
                var wasOpen = box.CompletionIsOpenForTest;
                box.RaiseKeyForTest(Key.Escape);

                return new
                {
                    wasOpen,
                    isOpen = box.CompletionIsOpenForTest,
                    text = box.Text,
                };
            },
            CancellationToken.None);

        Assert.True(report.wasOpen);
        Assert.False(report.isOpen);
        Assert.Equal("n", report.text);
    }

    [Fact]
    public async Task SingleColumnSource_DoesNotOpenCompletion()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var dialog = Arrange(new[] { "id" });
                var box = dialog.ValueBoxForTest;

                box.TypeCharForTest("i");

                return new
                {
                    isOpen = box.CompletionIsOpenForTest,
                    count = box.CompletionCandidateCountForTest,
                };
            },
            CancellationToken.None);

        Assert.False(report.isOpen);
        Assert.Equal(0, report.count);
    }

    [Fact]
    public async Task EmptyColumnSource_DoesNotOpenCompletion()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var dialog = Arrange(Array.Empty<string>());
                var box = dialog.ValueBoxForTest;

                box.TypeCharForTest("x");

                return new
                {
                    isOpen = box.CompletionIsOpenForTest,
                    count = box.CompletionCandidateCountForTest,
                };
            },
            CancellationToken.None);

        Assert.False(report.isOpen);
        Assert.Equal(0, report.count);
    }

    [Fact]
    public async Task ValueCandidates_AreDistinctSampleTopN_TruncatedAtTwenty()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var names = Enumerable.Range(1, 25).Select(static i => "value" + i).ToArray();
                var rows = names.Select(static name => new object?[] { 0, name }).ToArray();
                var dialog = Arrange(new[] { "id", "name" }, rows, "name");

                var items = dialog.SampleCandidatesForTest();

                return new
                {
                    count = items.Count,
                    texts = items.Select(static item => item.Text).ToArray(),
                    distinct = items.Select(static item => item.Text).Distinct().Count(),
                };
            },
            CancellationToken.None);

        Assert.Equal(20, report.count);
        Assert.Equal(20, report.distinct);
        Assert.Equal(Enumerable.Range(1, 20).Select(static i => "value" + i).ToArray(), report.texts);
    }

    [Fact]
    public async Task ValueCandidates_PrefixFilterNarrowsSampleSet()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var rows = new object?[][]
                {
                    new object?[] { 1, "Alice" },
                    new object?[] { 2, "Anna" },
                    new object?[] { 3, "albert" },
                    new object?[] { 4, "Bob" },
                };
                var dialog = Arrange(new[] { "id", "name" }, rows, "name");
                var box = dialog.ValueBoxForTest;

                box.Text = "name = ";
                box.TypeCharForTest("a");

                return new
                {
                    isOpen = box.CompletionIsOpenForTest,
                    items = box.CompletionItemsForTest.Select(static item => item.Text).ToArray(),
                };
            },
            CancellationToken.None);

        Assert.True(report.isOpen);
        Assert.Equal(new[] { "albert", "Alice", "Anna" }, report.items);
    }

    [Fact]
    public async Task AcceptCandidate_WritesBackOriginal_LongValueNotTruncated()
    {
        var longValue = "A very long sample value that exceeds the display width and must survive writeback intact";
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var rows = new object?[][]
                {
                    new object?[] { 1, longValue },
                    new object?[] { 2, "short" },
                };
                var dialog = Arrange(new[] { "id", "name" }, rows, "name");
                var box = dialog.ValueBoxForTest;

                box.Text = "name = ";
                box.TypeCharForTest("A");
                box.RaiseKeyForTest(Key.Return);

                return new
                {
                    text = box.Text,
                    isOpen = box.CompletionIsOpenForTest,
                };
            },
            CancellationToken.None);

        Assert.False(report.isOpen);
        Assert.Equal("name = " + longValue, report.text);
        Assert.EndsWith(longValue, report.text);
    }

    [Fact]
    public async Task PredicateInValueBox_OverridesSelectedColumn_EvaluatedAgainstNewColumn()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var result = FixtureResult();
                var dialog = Arrange(result.Columns.Select(static c => c.Name).ToArray(), result.Rows, "id");
                var box = dialog.ValueBoxForTest;

                box.Text = "name = Alice";
                var criteria = dialog.BuildCriteriaForTest();

                var expression = ExpressionFilter.Parse(criteria.Expression, result.Columns);
                var matched = result.Rows
                    .Where(row => ExpressionFilter.Matches(expression, result.Columns, row))
                    .Select(static row => (string)row[1]!)
                    .ToArray();

                return new
                {
                    criteria.Column,
                    criteria.Expression,
                    matched,
                };
            },
            CancellationToken.None);

        Assert.Equal("name", report.Column);
        Assert.Equal("name = Alice", report.Expression);
        Assert.Equal(new[] { "Alice" }, report.matched);
    }

    [Fact]
    public async Task EmptyResultSet_ValuePositionDoesNotOpenPopup()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var dialog = Arrange(new[] { "name", "email" }, Array.Empty<object?[]>(), "name");
                var box = dialog.ValueBoxForTest;

                box.Text = "name = ";
                box.TypeCharForTest("a");

                return new
                {
                    isOpen = box.CompletionIsOpenForTest,
                    count = box.CompletionCandidateCountForTest,
                };
            },
            CancellationToken.None);

        Assert.False(report.isOpen);
        Assert.Equal(0, report.count);
    }

    [Fact]
    public async Task SubmittedExpression_MatchesMainFilterEngine_SameRowCount()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var window = new Window();
                var grid = HostInWindow(window);
                grid.SetResult(FixtureResult());

                var baseline = grid.VisibleRowCount;

                grid.SetFilter("id > 100");
                var mainFilterRows = grid.VisibleRowCount;

                grid.SetFilter("");
                grid.SetColumnCondition(0, "id > 100");
                var conditionRows = grid.VisibleRowCount;

                return new { baseline, mainFilterRows, conditionRows };
            },
            CancellationToken.None);

        Assert.Equal(4, report.baseline);
        Assert.Equal(2, report.mainFilterRows);
        Assert.Equal(2, report.conditionRows);
    }

    private static GridCriteriaDialog Arrange(IReadOnlyList<string> names, IReadOnlyList<object?[]>? rows = null, string column = "name")
    {
        EnsureTheme();
        var columns = names
            .Select(static (name, index) => new ColumnInfo(name, "character varying", false, index))
            .ToArray();
        var dialog = new GridCriteriaDialog(column, string.Empty, columns, rows);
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
