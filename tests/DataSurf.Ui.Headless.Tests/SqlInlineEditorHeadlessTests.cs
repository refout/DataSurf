using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Core.Results.GridParity;
using DataSurf.Desktop.Editors;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 内联编辑器无头实测：浮层打开时回车只补全、不触发 <see cref="SqlInlineEditor.Submitted"/>；
/// 浮层关闭后的回车才走原有提交逻辑；Alt+↓ 拉起筛选历史浮层。
/// </summary>
public sealed class SqlInlineEditorHeadlessTests
{
    [Fact]
    public async Task Enter_WithOpenCompletion_AcceptsWithoutSubmitting_ThenSecondEnterSubmits()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                if (Application.Current!.Styles.Count == 0)
                {
                    Application.Current.Styles.Add(new FluentTheme());
                }
                var window = new Window { Content = new SqlInlineEditor("WHERE") };
                window.Show();
                window.Measure(new Size(400, 200));
                window.Arrange(new Rect(0, 0, 400, 200));
                Dispatcher.UIThread.RunJobs();

                var editor = (SqlInlineEditor)window.Content!;
                editor.Assistant = new SqlInlineAssistant("users", () => new[] { "id", "name" });

                // Ctrl+Space 强制打开补全浮层。
                editor.RaiseKeyForTest(Key.Space, KeyModifiers.Control);
                var opened = editor.CompletionIsOpenForTest;

                var submitted = 0;
                editor.Submitted += (_, _) => submitted++;

                // 第一次回车：接受补全，不提交。
                editor.RaiseKeyForTest(Key.Return);
                var afterAcceptText = editor.Text;
                var submittedAfterAccept = submitted;

                // 第二次回车：浮层已关，走原有提交逻辑。
                editor.RaiseKeyForTest(Key.Return);
                var submittedAfterSecond = submitted;

                return new
                {
                    opened,
                    afterAcceptText,
                    submittedAfterAccept,
                    submittedAfterSecond,
                };
            },
            CancellationToken.None);

        Assert.True(report.opened);
        Assert.Equal("id", report.afterAcceptText);
        Assert.Equal(0, report.submittedAfterAccept);
        Assert.Equal(1, report.submittedAfterSecond);
    }

    [Fact]
    public async Task AltDownOpensFilterHistory_EntriesAreFullConditionStrings()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                if (Application.Current!.Styles.Count == 0)
                {
                    Application.Current.Styles.Add(new FluentTheme());
                }
                var window = new Window { Content = new SqlInlineEditor("WHERE") };
                window.Show();
                window.Measure(new Size(400, 200));
                window.Arrange(new Rect(0, 0, 400, 200));
                Dispatcher.UIThread.RunJobs();

                var editor = (SqlInlineEditor)window.Content!;
                editor.History = FilterHistoryStore.Where;
                editor.ClearHistoryForTest();

                editor.Text = "amount > 10";
                editor.RaiseKeyForTest(Key.Return);
                editor.Text = "user_name = 'alice'";
                editor.RaiseKeyForTest(Key.Return);

                var entries = editor.HistoryEntriesForTest.ToArray();

                editor.RaiseKeyForTest(Key.Down, KeyModifiers.Alt);
                var panel = editor.HistoryPanelForTest;
                var controls = Walk(panel!).ToArray();
                var buttons = controls.OfType<Button>().ToArray();
                var texts = buttons.Select(button => (button.Content as TextBlock)?.Text).ToArray();
                var icons = controls.OfType<Image>().Count();
                var checkBoxes = controls.OfType<CheckBox>().Count();

                return new
                {
                    entries,
                    isOpen = editor.HistoryIsOpenForTest,
                    buttonCount = buttons.Length,
                    texts,
                    icons,
                    checkBoxes,
                };
            },
            CancellationToken.None);

        Assert.Equal(new[] { "user_name = 'alice'", "amount > 10" }, report.entries);
        Assert.True(report.isOpen);
        // 条目数等于记录数；每条只暴露一个完整条件串文本，无图标、无勾选/删除控件。
        Assert.Equal(report.entries.Length, report.buttonCount);
        Assert.Equal(report.entries, report.texts);
        Assert.Equal(0, report.icons);
        Assert.Equal(0, report.checkBoxes);
    }

    [Fact]
    public async Task EmptyHistoryShowsNoDataText()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                if (Application.Current!.Styles.Count == 0)
                {
                    Application.Current.Styles.Add(new FluentTheme());
                }
                var window = new Window { Content = new SqlInlineEditor("WHERE") };
                window.Show();
                window.Measure(new Size(400, 200));
                window.Arrange(new Rect(0, 0, 400, 200));
                Dispatcher.UIThread.RunJobs();

                var editor = (SqlInlineEditor)window.Content!;
                editor.History = FilterHistoryStore.Where;
                editor.ClearHistoryForTest();

                editor.RaiseKeyForTest(Key.Down, KeyModifiers.Alt);
                var panel = editor.HistoryPanelForTest;
                var blocks = Walk(panel!).OfType<TextBlock>().ToArray();
                var buttons = Walk(panel!).OfType<Button>().ToArray();

                return new { emptyText = blocks.Single().Text, buttonCount = buttons.Length, isOpen = editor.HistoryIsOpenForTest };
            },
            CancellationToken.None);

        Assert.True(report.isOpen);
        Assert.Equal(0, report.buttonCount);
        Assert.Equal(DataSurf.Desktop.Localization.Ui.T("Grid Filter History Empty"), report.emptyText);
    }

    [Fact]
    public async Task SelectingEntryBackfillsTextWithoutSubmitting()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                if (Application.Current!.Styles.Count == 0)
                {
                    Application.Current.Styles.Add(new FluentTheme());
                }
                var window = new Window { Content = new SqlInlineEditor("WHERE") };
                window.Show();
                window.Measure(new Size(400, 200));
                window.Arrange(new Rect(0, 0, 400, 200));
                Dispatcher.UIThread.RunJobs();

                var editor = (SqlInlineEditor)window.Content!;
                editor.History = FilterHistoryStore.Where;
                editor.ClearHistoryForTest();
                editor.History!.Add("amount > 10", 10);

                var submitted = 0;
                editor.Submitted += (_, _) => submitted++;

                editor.RaiseKeyForTest(Key.Down, KeyModifiers.Alt);
                var panel = editor.HistoryPanelForTest;
                var button = Walk(panel!).OfType<Button>().Single();
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                return new
                {
                    text = editor.Text,
                    submitted,
                    isOpen = editor.HistoryIsOpenForTest,
                };
            },
            CancellationToken.None);

        Assert.Equal("amount > 10", report.text);
        Assert.Equal(0, report.submitted);
        Assert.False(report.isOpen);
    }

    [Fact]
    public async Task NoErrorSquiggleOrBadgeOverlayInTree()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                if (Application.Current!.Styles.Count == 0)
                {
                    Application.Current.Styles.Add(new FluentTheme());
                }

                var window = new Window { Content = new SqlInlineEditor("WHERE") };
                window.Show();
                window.Measure(new Size(400, 200));
                window.Arrange(new Rect(0, 0, 400, 200));
                Dispatcher.UIThread.RunJobs();

                var editor = (SqlInlineEditor)window.Content!;
                editor.Assistant = new SqlInlineAssistant("users", () => new[] { "id", "name" });
                editor.TypeCharForTest("el");

                var controls = Walk(window).ToArray();
                var errorBackgrounds = controls
                    .OfType<Border>()
                    .Any(border => border.Background is SolidColorBrush brush && brush.Color == Palette.Error.Color);
                var badgeTexts = controls.OfType<TextBlock>().Any(block => block.Text == "!");
                var squiggleControls = controls.Any(control => control.GetType().Name.Contains("Squiggle"));

                return new { errorBackgrounds, badgeTexts, squiggleControls };
            },
            CancellationToken.None);

        Assert.False(report.errorBackgrounds);
        Assert.False(report.badgeTexts);
        Assert.False(report.squiggleControls);
    }

    [Fact]
    public async Task TypedCharOpensCompletionWithNonEmptyCandidates()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                if (Application.Current!.Styles.Count == 0)
                {
                    Application.Current.Styles.Add(new FluentTheme());
                }

                var window = new Window { Content = new SqlInlineEditor("WHERE") };
                window.Show();
                window.Measure(new Size(400, 200));
                window.Arrange(new Rect(0, 0, 400, 200));
                Dispatcher.UIThread.RunJobs();

                var editor = (SqlInlineEditor)window.Content!;
                editor.Assistant = new SqlInlineAssistant("users", () => new[] { "id", "name" });
                editor.TypeCharForTest("i");

                return new
                {
                    isOpen = editor.CompletionIsOpenForTest,
                    candidateCount = editor.CompletionCandidateCountForTest,
                };
            },
            CancellationToken.None);

        Assert.True(report.isOpen);
        Assert.True(report.candidateCount > 0);
    }

    [Fact]
    public async Task EnterAcceptsSelectedCandidateIntoText()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                if (Application.Current!.Styles.Count == 0)
                {
                    Application.Current.Styles.Add(new FluentTheme());
                }

                var window = new Window { Content = new SqlInlineEditor("WHERE") };
                window.Show();
                window.Measure(new Size(400, 200));
                window.Arrange(new Rect(0, 0, 400, 200));
                Dispatcher.UIThread.RunJobs();

                var editor = (SqlInlineEditor)window.Content!;
                editor.Assistant = new SqlInlineAssistant("users", () => new[] { "id", "name" });
                editor.TypeCharForTest("i");
                var wasOpen = editor.CompletionIsOpenForTest;

                editor.RaiseKeyForTest(Key.Return);

                return new { wasOpen, text = editor.Text };
            },
            CancellationToken.None);

        Assert.True(report.wasOpen);
        Assert.False(string.IsNullOrEmpty(report.text));
    }

    private static IEnumerable<Control> Walk(Control root)
    {
        yield return root;
        var children = root switch
        {
            Panel panel => panel.Children.OfType<Control>(),
            Border border => border.Child is Control borderChild ? new[] { borderChild } : Array.Empty<Control>(),
            ContentControl contentControl => contentControl.Content is Control content ? new[] { content } : Array.Empty<Control>(),
            _ => Array.Empty<Control>(),
        };
        foreach (var child in children)
        {
            foreach (var descendant in Walk(child))
            {
                yield return descendant;
            }
        }
    }
}
