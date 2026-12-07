using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using AvaloniaEdit.CodeCompletion;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 托管在 headless 窗口中的 AvaloniaEdit 补全窗口实测：默认预选、接受插入、Esc 不改文本、
/// 过滤回第一项、按键路由层级。
/// </summary>
public sealed class CompletionWindowHeadlessTests
{
    private sealed class ProbeCompletionData : ICompletionData
    {
        public ProbeCompletionData(string text)
        {
            Text = text;
        }

        public IImage? Image => null;

        public string Text { get; }

        public object Content => Text;

        public object Description => string.Empty;

        public double Priority => 0;

        public void Complete(TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs)
        {
            textArea.Document.Replace(completionSegment, Text);
            textArea.Caret.Offset = completionSegment.Offset + Text.Length;
        }
    }

    private sealed record Host(Window Window, TextArea TextArea, CompletionWindow Completion);

    private static Host CreateHost()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
        var window = new Window
        {
            Styles =
            {
                new StyleInclude(new Uri("avares://AvaloniaEdit/"))
                {
                    Source = new Uri("avares://AvaloniaEdit/Themes/Fluent/AvaloniaEdit.xaml"),
                },
            },
        };
        var textArea = new TextArea { Document = new TextDocument("sel") };
        window.Content = textArea;
        window.Show();
        window.Measure(new Size(900, 600));
        window.Arrange(new Rect(0, 0, 900, 600));
        Dispatcher.UIThread.RunJobs();

        var completion = new CompletionWindow(textArea);
        completion.CompletionList.CompletionData.Add(new ProbeCompletionData("select"));
        completion.CompletionList.CompletionData.Add(new ProbeCompletionData("from"));
        completion.StartOffset = 0;
        completion.EndOffset = 3;
        completion.Show();
        Dispatcher.UIThread.RunJobs();
        return new Host(window, textArea, completion);
    }

    [Fact]
    public async Task Show_DoesNotPreselectFirstItem()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var host = CreateHost();
                return new
                {
                    Selected = host.Completion.CompletionList.SelectedItem?.Text ?? "<null>",
                    Index = host.Completion.CompletionList.ListBox.SelectedIndex,
                };
            },
            CancellationToken.None);

        Assert.Equal("<null>", report.Selected);
        Assert.Equal(-1, report.Index);
    }

    [Fact]
    public async Task ExplicitlySelectingFirstItem_SelectsIt()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var host = CreateHost();
                host.Completion.CompletionList.SelectedItem = host.Completion.CompletionList.CompletionData[0];
                return new
                {
                    Selected = host.Completion.CompletionList.SelectedItem?.Text,
                    Index = host.Completion.CompletionList.ListBox.SelectedIndex,
                };
            },
            CancellationToken.None);

        Assert.Equal("select", report.Selected);
        Assert.Equal(0, report.Index);
    }

    [Fact]
    public async Task Accept_ReplacesPrefix_ClosesWindow_CaretAfterWord()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var host = CreateHost();
                host.Completion.CompletionList.SelectedItem = host.Completion.CompletionList.CompletionData[0];
                host.Completion.CompletionList.RequestInsertion(EventArgs.Empty);
                Dispatcher.UIThread.RunJobs();
                return new
                {
                    host.TextArea.Document.Text,
                    Caret = host.TextArea.Caret.Offset,
                    IsOpen = host.Completion.IsOpen,
                };
            },
            CancellationToken.None);

        Assert.Equal("select", report.Text);
        Assert.Equal(6, report.Caret);
        Assert.False(report.IsOpen);
    }

    [Fact]
    public async Task Escape_ClosesWindowWithoutChangingTextOrCaret()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var host = CreateHost();
                var textBefore = host.TextArea.Document.Text;
                var caretBefore = host.TextArea.Caret.Offset;
                // 对应路由器 CloseOnly 分支：仅关浮层，不改文本、不动光标。
                host.Completion.Hide();
                return new
                {
                    textBefore,
                    caretBefore,
                    TextAfter = host.TextArea.Document.Text,
                    CaretAfter = host.TextArea.Caret.Offset,
                    IsOpen = host.Completion.IsOpen,
                };
            },
            CancellationToken.None);

        Assert.False(report.IsOpen);
        Assert.Equal(report.textBefore, report.TextAfter);
        Assert.Equal(report.caretBefore, report.CaretAfter);
    }

    [Fact]
    public async Task Filtering_ResetsSelectionToFirstItem()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var host = CreateHost();
                host.Completion.CompletionList.SelectItem("s");
                Dispatcher.UIThread.RunJobs();
                return new
                {
                    Index = host.Completion.CompletionList.ListBox.SelectedIndex,
                    Count = host.Completion.CompletionList.CompletionData.Count,
                };
            },
            CancellationToken.None);

        Assert.Equal(0, report.Index);
        Assert.Equal(2, report.Count);
    }

    [Fact]
    public async Task KeyRouting_WindowTunnelRunsBeforeTextAreaTunnel()
    {
        var session = HeadlessFixture.Session;
        var order = new List<string>();
        var report = await session.Dispatch(
            () =>
            {
                var host = CreateHost();
                host.Window.AddHandler(InputElement.KeyDownEvent, (_, _) => order.Add("window"), RoutingStrategies.Tunnel);
                host.TextArea.AddHandler(InputElement.KeyDownEvent, (_, _) => order.Add("textarea"), RoutingStrategies.Tunnel);
                host.TextArea.RaiseEvent(new KeyEventArgs
                {
                    RoutedEvent = InputElement.KeyDownEvent,
                    Key = Key.Enter,
                    Source = host.TextArea,
                });
                return order.ToArray();
            },
            CancellationToken.None);

        Assert.Equal(new[] { "window", "textarea" }, report);
    }
}

