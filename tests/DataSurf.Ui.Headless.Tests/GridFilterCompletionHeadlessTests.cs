using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Desktop.Schema.Editor.Table;
using DataSurf.Desktop.Schema.Tree.Completion;
using DataSurf.Editor;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 结果网格本地筛选框键入补全无头实测：候选只来自当前结果集列名与已键入前缀；
/// 回车 / Tab 接受候选并落地筛选，Esc 关闭且不改已输入文本；空源或单列不出浮层。
/// </summary>
public sealed class GridFilterCompletionHeadlessTests
{
    [Fact]
    public async Task TypingPrefix_OpensCompletionWithMatchingColumnNames()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var harness = new Harness("id", "name", "email");
                harness.Arrange();

                harness.Box.TypeCharForTest("em");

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
        Assert.Equal(new[] { "email" }, report.items);
    }

    [Fact]
    public async Task EnterAcceptsSelectedCandidate_ReplacesPrefixAndCloses()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var harness = new Harness("id", "name");
                harness.Arrange();

                harness.Box.TypeCharForTest("i");
                var wasOpen = harness.Box.CompletionIsOpenForTest;
                harness.Box.RaiseKeyForTest(Key.Return);

                return new { wasOpen, text = harness.Box.Text, isOpen = harness.Box.CompletionIsOpenForTest };
            },
            CancellationToken.None);

        Assert.True(report.wasOpen);
        Assert.Equal("id", report.text);
        Assert.False(report.isOpen);
    }

    [Fact]
    public async Task TabAcceptsSelectedCandidate_ReplacesPrefixAndCloses()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var harness = new Harness("id", "name");
                harness.Arrange();

                harness.Box.TypeCharForTest("n");
                var wasOpen = harness.Box.CompletionIsOpenForTest;
                harness.Box.RaiseKeyForTest(Key.Tab);

                return new { wasOpen, text = harness.Box.Text, isOpen = harness.Box.CompletionIsOpenForTest };
            },
            CancellationToken.None);

        Assert.True(report.wasOpen);
        Assert.Equal("name", report.text);
        Assert.False(report.isOpen);
    }

    [Fact]
    public async Task EscapeClosesPopup_KeepsTypedText()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                var harness = new Harness("id", "name");
                harness.Arrange();

                harness.Box.TypeCharForTest("n");
                var wasOpen = harness.Box.CompletionIsOpenForTest;
                harness.Box.RaiseKeyForTest(Key.Escape);

                return new { wasOpen, isOpen = harness.Box.CompletionIsOpenForTest, text = harness.Box.Text };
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
                var harness = new Harness("id");
                harness.Arrange();

                harness.Box.TypeCharForTest("i");

                return new
                {
                    isOpen = harness.Box.CompletionIsOpenForTest,
                    count = harness.Box.CompletionCandidateCountForTest,
                };
            },
            CancellationToken.None);

        Assert.False(report.isOpen);
        Assert.Equal(0, report.count);
    }

    [Fact]
    public async Task EmptyResultFilterBox_DoesNotOpenCompletion()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var session = new ProbeSession();
                var document = new TableDocument(session, "public", "users", 500, null);
                try
                {
                    var window = new Window { Content = document };
                    window.Show();
                    window.Measure(new Size(1200, 800));
                    window.Arrange(new Rect(0, 0, 1200, 800));
                    Dispatcher.UIThread.RunJobs();

                    var filter = document.FilterBoxForTest;
                    filter.TypeCharForTest("x");

                    return new
                    {
                        isOpen = filter.CompletionIsOpenForTest,
                        count = filter.CompletionCandidateCountForTest,
                    };
                }
                finally
                {
                    session.DisposeAsync();
                }
            },
            CancellationToken.None);

        Assert.False(report.isOpen);
        Assert.Equal(0, report.count);
    }

    private sealed class Harness
    {
        public FilterCompletionBox Box { get; }

        public Harness(params string[] columns)
        {
            Box = new FilterCompletionBox("搜索当前结果");
            Box.CompletionSource = () =>
                columns.Length <= 1
                    ? Array.Empty<CompletionItem>()
                    : columns.Select(static name => new CompletionItem(name, "column")).ToArray();
        }

        public void Arrange()
        {
            EnsureTheme();
            var window = new Window { Content = Box };
            window.Show();
            window.Measure(new Size(320, 200));
            window.Arrange(new Rect(0, 0, 320, 200));
            Dispatcher.UIThread.RunJobs();
        }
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
