using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;

namespace DataSurf.Desktop.Editors;
/// <summary>书签边栏：在行号左边画一个圆点，空白行也能看见。</summary>
internal sealed class BookmarkMargin : AbstractMargin
{
    private const double DotRadius = 3.5;

    private readonly Func<IReadOnlyCollection<int>> _lines;

    public BookmarkMargin(Func<IReadOnlyCollection<int>> lines)
    {
        _lines = lines;
        Width = 14;
    }

    protected override Size MeasureOverride(Size availableSize) => new(14, 0);

    public override void Render(DrawingContext context)
    {
        var view = TextView;
        if (view is null || !view.VisualLinesValid || _lines().Count == 0)
        {
            return;
        }

        var marks = new HashSet<int>(_lines());
        foreach (var visualLine in view.VisualLines)
        {
            if (!marks.Contains(visualLine.FirstDocumentLine.LineNumber))
            {
                continue;
            }

            var top = visualLine.GetTextLineVisualYPosition(visualLine.TextLines[0], VisualYPosition.TextTop)
                      - view.VerticalOffset;
            var center = new Point(Width / 2, top + visualLine.Height / 2);
            context.DrawEllipse(Palette.Accent, null, center, DotRadius, DotRadius);
        }
    }
}
