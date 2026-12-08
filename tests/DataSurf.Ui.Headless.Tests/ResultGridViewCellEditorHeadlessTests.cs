using Avalonia;
using Avalonia.Controls;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Desktop.Grid.View;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 就地单元格编辑器无头回归：候选（NULL / 空串）与编辑框同一行、横向并排且互不重叠；
/// 编辑文字层只有一个 TextBox；编辑器不靠整体透明度遮重影。
/// </summary>
public sealed class ResultGridViewCellEditorHeadlessTests
{
    private static ResultGridView HostEditor(Window window, out Control editor)
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }

        var grid = new ResultGridView();
        editor = grid.BuildTestTextEditorForTest(null, "text");
        window.Content = editor;
        window.Show();
        window.Measure(new Size(260, 28));
        window.Arrange(new Rect(0, 0, 260, 28));
        Dispatcher.UIThread.RunJobs();
        return grid;
    }

    private static Rect Relative(Visual visual, Visual relative)
    {
        var top = visual.TranslatePoint(new Point(0, 0), relative) ?? default;
        return new Rect(top, visual.Bounds.Size);
    }

    [Fact]
    public async Task EditorCandidatesSitAsideBoxWithoutOverlap()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var window = new Window();
                _ = HostEditor(window, out var editor);

                var boxes = editor.GetVisualDescendants().OfType<TextBox>().ToList();
                var buttons = editor.GetVisualDescendants().OfType<Button>().ToList();
                var box = boxes.Single();

                var boxRect = Relative(box, editor);
                var buttonRects = buttons.Select(b => Relative(b, editor)).ToList();

                // 候选与编辑框矩形互不相交；两个候选之间也不相交。
                var boxHitsButton = buttonRects.Any(rect => rect.Intersects(boxRect));
                var buttonsOverlap = buttonRects.Count > 1 && buttonRects[0].Intersects(buttonRects[1]);

                // 候选横向并排：左钮在右钮之前，且落在同一水平带内。
                var ordered = buttonRects[0].X <= buttonRects[1].X;
                var sameRow = Math.Abs(buttonRects[0].Center.Y - buttonRects[1].Center.Y) <= 2.0;

                return new
                {
                    BoxCount = boxes.Count,
                    ButtonCount = buttons.Count,
                    Contents = buttons.Select(static b => b.Content?.ToString()).ToArray(),
                    BoxHitsButton = boxHitsButton,
                    ButtonsOverlap = buttonsOverlap,
                    Ordered = ordered,
                    SameRow = sameRow,
                    editor.Opacity,
                };
            },
            CancellationToken.None);

        Assert.Equal(1, report.BoxCount);
        Assert.Equal(2, report.ButtonCount);
        Assert.Contains("NULL", report.Contents);
        Assert.Contains(DataSurf.Desktop.Localization.Ui.T("Grid Empty String Button"), report.Contents);
        Assert.False(report.BoxHitsButton);
        Assert.False(report.ButtonsOverlap);
        Assert.True(report.Ordered);
        Assert.True(report.SameRow);
        Assert.Equal(1.0, report.Opacity);
    }
}
