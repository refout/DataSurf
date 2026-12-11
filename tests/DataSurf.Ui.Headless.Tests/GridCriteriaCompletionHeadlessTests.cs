using Avalonia;
using Avalonia.Input;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Desktop.Grid.Filtering;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 结果集列头「编辑条件」对话框值框补全无头实测：候选只来自当前结果集列名与已键入前缀；
/// 回车接受候选并写回，Esc 关闭且不改已输入文本；0 列或单列时不出浮层。
/// </summary>
public sealed class GridCriteriaCompletionHeadlessTests
{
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

    private static GridCriteriaDialog Arrange(IReadOnlyList<string> columns)
    {
        EnsureTheme();
        var dialog = new GridCriteriaDialog("name", string.Empty, columns);
        dialog.Show();
        dialog.Measure(new Size(420, 220));
        dialog.Arrange(new Rect(0, 0, 420, 220));
        Dispatcher.UIThread.RunJobs();
        return dialog;
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }
}
