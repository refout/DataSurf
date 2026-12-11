using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Desktop.Grid.Filtering;
using DataSurf.Desktop.Schema.Editor.Table;
using DataSurf.Desktop.Schema.Tree.Completion;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 全局筛选框（主筛选条）值位样本候选无头实测：与条件对话框共用同一 <see cref="ValueSampleProvider"/>，
/// 取当前结果集该列去重值前 20 个；前缀过滤、长值写回原值口径一致；空结果集值位不出浮层；
/// 两处同列同前缀候选集完全相同，防止漂移。
/// </summary>
public sealed class GridFilterValueCandidatesHeadlessTests
{
    [Fact]
    public async Task GlobalValueCandidates_TopTwentyDistinctFromTwentyFive()
    {
        var names = Enumerable.Range(1, 25).Select(static i => "value" + i).ToArray();
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var harness = Arrange(FixtureResult(names));
                var box = harness.Box;

                box.Text = "name = ";
                box.TypeCharForTest("v");

                return new
                {
                    count = box.CompletionCandidateCountForTest,
                    texts = box.CompletionItemsForTest.Select(static item => item.Text).ToArray(),
                    distinct = box.CompletionItemsForTest.Select(static item => item.Text).Distinct().Count(),
                };
            },
            CancellationToken.None);

        Assert.Equal(20, report.count);
        Assert.Equal(20, report.distinct);
        var expected = Enumerable.Range(1, 20).Select(static i => "value" + i).ToArray();
        Assert.Equal(
            expected.OrderBy(static value => value, StringComparer.OrdinalIgnoreCase).ToArray(),
            report.texts.OrderBy(static value => value, StringComparer.OrdinalIgnoreCase).ToArray());
    }

    [Fact]
    public async Task GlobalValueCandidates_PrefixFilterNarrowsSampleSet()
    {
        var rows = new object?[][]
        {
            new object?[] { 1, "Alice" },
            new object?[] { 2, "Anna" },
            new object?[] { 3, "albert" },
            new object?[] { 4, "Bob" },
        };
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var harness = Arrange(FixtureResult(rows));
                var box = harness.Box;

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
    public async Task AcceptGlobalCandidate_WritesBackOriginalLongValue()
    {
        var longValue = "A very long sample value that exceeds the display width and must survive writeback intact";
        var rows = new object?[][]
        {
            new object?[] { 1, longValue },
            new object?[] { 2, "short" },
        };
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var harness = Arrange(FixtureResult(rows));
                var box = harness.Box;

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
    public async Task EmptyResult_GlobalValuePositionDoesNotOpenPopup()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var harness = Arrange(FixtureResult(Array.Empty<string>()));
                var box = harness.Box;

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
    public async Task GlobalAndDialogValueCandidates_IdenticalSet()
    {
        var rows = new object?[][]
        {
            new object?[] { 1, "Alice" },
            new object?[] { 2, "Anna" },
            new object?[] { 3, "albert" },
            new object?[] { 4, "Bob" },
        };
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var harness = Arrange(FixtureResult(rows));
                var globalBox = harness.Box;
                globalBox.Text = "name = ";
                globalBox.TypeCharForTest("a");
                var globalItems = globalBox.CompletionItemsForTest.Select(static item => item.Text).ToArray();

                var dialog = ArrangeDialog(rows, "name");
                var dialogBox = dialog.ValueBoxForTest;
                dialogBox.Text = "name = ";
                dialogBox.TypeCharForTest("a");
                var dialogItems = dialogBox.CompletionItemsForTest.Select(static item => item.Text).ToArray();

                return new { globalItems, dialogItems };
            },
            CancellationToken.None);

        Assert.Equal(report.dialogItems, report.globalItems);
    }

    private sealed class Harness
    {
        public FilterCompletionBox Box { get; }

        public Harness(TableDocument document)
        {
            Box = new FilterCompletionBox("搜索当前结果");
            Box.CompletionSource = () => document.BuildGlobalCandidatesForTest(Box.Text);
        }
    }

    private static Harness Arrange(QueryResult result)
    {
        EnsureTheme();
        var document = new TableDocument(new ProbeSession(), "public", "users", 500, null);
        document.SetResultForTest(result);
        var harness = new Harness(document);
        var window = new Window { Content = harness.Box };
        window.Show();
        window.Measure(new Size(320, 200));
        window.Arrange(new Rect(0, 0, 320, 200));
        Dispatcher.UIThread.RunJobs();
        return harness;
    }

    private static GridCriteriaDialog ArrangeDialog(IReadOnlyList<object?[]> rows, string column)
    {
        EnsureTheme();
        var columns = new[]
        {
            new ColumnInfo("id", "integer", false, 0),
            new ColumnInfo("name", "character varying", false, 1),
        };
        var dialog = new GridCriteriaDialog(column, string.Empty, columns, rows);
        dialog.Show();
        dialog.Measure(new Size(420, 220));
        dialog.Arrange(new Rect(0, 0, 420, 220));
        Dispatcher.UIThread.RunJobs();
        return dialog;
    }

    private static QueryResult FixtureResult(IReadOnlyList<string> names)
    {
        var columns = new[]
        {
            new ColumnInfo("id", "integer", false, 0),
            new ColumnInfo("name", "character varying", false, 1),
        };
        var rows = names
            .Select(static (name, index) => new object?[] { index + 1, name })
            .ToArray();
        return new QueryResult(columns, rows, rows.Length, TimeSpan.Zero, null);
    }

    private static QueryResult FixtureResult(object?[][] rows)
    {
        var columns = new[]
        {
            new ColumnInfo("id", "integer", false, 0),
            new ColumnInfo("name", "character varying", false, 1),
        };
        return new QueryResult(columns, rows, rows.Length, TimeSpan.Zero, null);
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }

    private sealed class ProbeSession : IDbSession
    {
        public ProviderDescriptor Descriptor { get; } = new("postgres", "PostgreSQL", Capabilities.SchemaBrowse);

        public bool ReadOnly => false;

        public Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken) =>
            Task.FromResult(QueryResult.Empty(TimeSpan.Zero));

        public Task<IReadOnlyList<ContainerInfo>> GetContainersAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ContainerInfo>>(Array.Empty<ContainerInfo>());

        public Task<IReadOnlyList<DbObject>> GetObjectsAsync(string container, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DbObject>>(Array.Empty<DbObject>());

        public Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(
            string container,
            string objectName,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ColumnInfo>>(Array.Empty<ColumnInfo>());

        public Task PingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
