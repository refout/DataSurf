using Avalonia;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Rendering;

namespace DataSurf.Desktop.Editors.Gutter;

/// <summary>
/// 缩进参考线：AvaloniaEdit 12.0.0 未内置缩进参考线渲染（包内仅有缩进策略与缩进尺寸选项，
/// 没有 Guide 渲染成员），这里通过后台渲染器自绘。每条有缩进的可视行在其起始缩进列上画
/// 一条细竖线，颜色与线宽取 <see cref="Palette.IndentGuide"/>，不走控件裸色值。
/// </summary>
internal sealed class EditorIndentGuideRenderer : IBackgroundRenderer
{
    private readonly TextEditor _editor;

    public EditorIndentGuideRenderer(TextEditor editor)
    {
        _editor = editor;
        editor.TextArea.TextView.BackgroundRenderers.Add(this);
    }

    public KnownLayer Layer => KnownLayer.Background;

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (textView.Document is null || !textView.VisualLinesValid)
        {
            return;
        }

        var indentSize = Math.Max(1, textView.Options.IndentationSize);
        foreach (var visualLine in textView.VisualLines)
        {
            var line = visualLine.FirstDocumentLine;
            var text = textView.Document.GetText(line.Offset, line.Length);
            var leading = LeadingColumns(text, indentSize);
            if (leading <= 0)
            {
                continue;
            }

            var column = Math.Min(leading, visualLine.VisualLength);
            var rects = BackgroundGeometryBuilder.GetRectsFromVisualSegment(textView, visualLine, column, column);
            foreach (var rect in rects)
            {
                // 窄竖线按整数 DIP 对齐，宽 2px、高度取整补 1px，避免被分数坐标的抗锯齿压成近透明。
                var guideX = Math.Round(rect.Left, 0, MidpointRounding.AwayFromZero);
                var guideTop = Math.Round(rect.Top, 0, MidpointRounding.AwayFromZero);
                var guideHeight = Math.Ceiling(rect.Height) + 1;
                drawingContext.DrawRectangle(Palette.IndentGuide, null, new Rect(guideX, guideTop, 2, guideHeight));
            }
        }
    }

    private static int LeadingColumns(string text, int indentSize)
    {
        var columns = 0;
        foreach (var ch in text)
        {
            if (ch == ' ')
            {
                columns += 1;
            }
            else if (ch == '\t')
            {
                columns += indentSize;
            }
            else
            {
                break;
            }
        }

        return columns;
    }

    internal void Redraw() => _editor.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
}
