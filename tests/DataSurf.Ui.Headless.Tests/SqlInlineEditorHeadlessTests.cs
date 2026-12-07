using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Desktop.Editors;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 内联编辑器无头实测：浮层打开时回车只补全、不触发 <see cref="SqlInlineEditor.Submitted"/>；
/// 浮层关闭后的回车才走原有提交逻辑。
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
}

