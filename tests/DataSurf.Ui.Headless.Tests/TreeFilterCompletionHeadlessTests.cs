using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Core.Results.GridParity;
using DataSurf.Desktop.Schema.Tree;
using DataSurf.Desktop.Schema.Tree.Completion;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 结构树本地过滤框键入补全无头实测：键入即弹候选、上下键移动、回车 / Tab 写入、
/// Esc 关闭；候选只来自已加载树节点与本框历史，不造死数据。
/// </summary>
public sealed class TreeFilterCompletionHeadlessTests
{
    private sealed class Harness
    {
        public SchemaTree Tree { get; }

        public FilterCompletionBox Box { get; }

        public FilterHistory History { get; } = new();

        public Harness(params ObjectRef[] objects)
        {
            Tree = new SchemaTree(
                report: _ => { },
                openTable: (_, _) => { },
                openDefinition: _ => Task.CompletedTask,
                generateSelect: _ => { });

            foreach (var reference in objects)
            {
                var node = Tree.DebugNodeForTest(reference.Name);
                node.ObjectRef = reference;
                Tree.AddRowForTest(node);
            }

            Box = new FilterCompletionBox("filter");
            Box.History = History;
            Box.CompletionSource = () => TreeFilterCandidates.Build(Tree.LoadedObjects(), History.Entries);
        }

        public void Arrange()
        {
            var window = new Window { Content = Box };
            window.Show();
            window.Measure(new Size(320, 200));
            window.Arrange(new Rect(0, 0, 320, 200));
            Dispatcher.UIThread.RunJobs();
        }
    }

    [Fact]
    public async Task TypingPrefix_OpensCompletionWithLoadedTreeNodes()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var harness = new Harness(
                    new ObjectRef("public", "users", "table"),
                    new ObjectRef("public", "orders", "table"));
                harness.Arrange();

                harness.Box.TypeCharForTest("us");

                return new
                {
                    isOpen = harness.Box.CompletionIsOpenForTest,
                    count = harness.Box.CompletionCandidateCountForTest,
                    items = harness.Box.CompletionItemsForTest.Select(static item => item.Text).ToArray(),
                };
            },
            CancellationToken.None);

        Assert.True(report.isOpen);
        Assert.Equal(1, report.count);
        Assert.Equal(new[] { "users" }, report.items);
    }

    [Fact]
    public async Task EnterAcceptsSelectedCandidate_ReplacesPrefix()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var harness = new Harness(
                    new ObjectRef("public", "users", "table"),
                    new ObjectRef("public", "orders", "table"));
                harness.Arrange();

                harness.Box.TypeCharForTest("u");
                var wasOpen = harness.Box.CompletionIsOpenForTest;
                harness.Box.RaiseKeyForTest(Key.Return);

                return new { wasOpen, text = harness.Box.Text };
            },
            CancellationToken.None);

        Assert.True(report.wasOpen);
        Assert.Equal("users", report.text);
    }

    [Fact]
    public async Task TabAcceptsSelectedCandidate_ReplacesPrefix()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var harness = new Harness(
                    new ObjectRef("public", "users", "table"),
                    new ObjectRef("public", "orders", "table"));
                harness.Arrange();

                harness.Box.TypeCharForTest("o");
                var wasOpen = harness.Box.CompletionIsOpenForTest;
                harness.Box.RaiseKeyForTest(Key.Tab);

                return new { wasOpen, text = harness.Box.Text };
            },
            CancellationToken.None);

        Assert.True(report.wasOpen);
        Assert.Equal("orders", report.text);
    }

    [Fact]
    public async Task EscapeClosesPopup_KeepsTypedText()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var harness = new Harness(new ObjectRef("public", "users", "table"));
                harness.Arrange();

                harness.Box.TypeCharForTest("u");
                var wasOpen = harness.Box.CompletionIsOpenForTest;
                harness.Box.RaiseKeyForTest(Key.Escape);

                return new { wasOpen, isOpen = harness.Box.CompletionIsOpenForTest, text = harness.Box.Text };
            },
            CancellationToken.None);

        Assert.True(report.wasOpen);
        Assert.False(report.isOpen);
        Assert.Equal("u", report.text);
    }

    [Fact]
    public async Task DownArrow_MovesSelectionToNextCandidate()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var harness = new Harness(
                    new ObjectRef("public", "user_log", "view"),
                    new ObjectRef("public", "users", "table"));
                harness.Arrange();

                harness.Box.TypeCharForTest("u");
                var items = harness.Box.CompletionItemsForTest.Select(static item => item.Text).ToArray();
                var first = harness.Box.CompletionSelectedTextForTest;
                harness.Box.RaiseKeyForTest(Key.Down);
                var second = harness.Box.CompletionSelectedTextForTest;

                return new { items, first, second };
            },
            CancellationToken.None);

        Assert.Equal(2, report.items.Length);
        Assert.Equal(report.items[0], report.first);
        Assert.Equal(report.items[1], report.second);
    }

    [Fact]
    public async Task HistoryEntry_AppearsAsHistoryCandidate()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var harness = new Harness(new ObjectRef("public", "users", "table"));
                harness.Arrange();
                harness.History.Add("user_archive", 10);

                harness.Box.TypeCharForTest("user");

                var items = harness.Box.CompletionItemsForTest.ToArray();
                return new
                {
                    count = items.Length,
                    historyItems = items.Where(static item => item.Kind == "history").Select(static item => item.Text).ToArray(),
                    objectItems = items.Where(static item => item.Kind != "history").Select(static item => item.Text).ToArray(),
                };
            },
            CancellationToken.None);

        Assert.Equal(new[] { "user_archive" }, report.historyItems);
        Assert.Equal(new[] { "users" }, report.objectItems);
    }

    [Fact]
    public async Task EnterWithClosedPopup_RecordsHistoryEntry()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var harness = new Harness();
                harness.Arrange();

                harness.Box.Text = "orders*";
                harness.Box.RaiseKeyForTest(Key.Return);

                return new { entries = harness.History.Entries };
            },
            CancellationToken.None);

        Assert.Equal(new[] { "orders*" }, report.entries);
    }

    [Fact]
    public async Task Candidates_OnlyLoadedTreeNodes_NoFabricatedNames()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var harness = new Harness(
                    new ObjectRef("public", "users", "table"),
                    new ObjectRef("public", "orders", "table"),
                    new ObjectRef("public", "sessions", "view"));
                harness.Arrange();

                var candidates = TreeFilterCandidates.Build(harness.Tree.LoadedObjects(), Array.Empty<string>());
                return candidates.Select(static item => item.Text).OrderBy(static text => text, StringComparer.OrdinalIgnoreCase).ToArray();
            },
            CancellationToken.None);

        Assert.Equal(new[] { "orders", "sessions", "users" }, report);
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }
}
