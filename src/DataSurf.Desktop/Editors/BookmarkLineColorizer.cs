using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;

namespace DataSurf.Desktop.Editors;
/// <summary>书签行的底色。和语法着色分开，主题切换只改这里的刷子。</summary>
internal sealed class BookmarkLineColorizer : DocumentColorizingTransformer
{
    private static readonly IBrush Mark = new SolidColorBrush(Color.FromArgb(96, 53, 116, 240));

    private HashSet<int> _lines = new();

    /// <summary>替换当前标书签的行号集合。</summary>
    /// <param name="lines">书签所在行号。</param>
    public void SetLines(IEnumerable<int> lines)
    {
        _lines = new HashSet<int>(lines);
    }

    protected override void ColorizeLine(DocumentLine line)
    {
        if (_lines.Contains(line.LineNumber))
        {
            ChangeLinePart(line.Offset, line.EndOffset, element =>
                element.TextRunProperties.SetBackgroundBrush(Mark));
        }
    }
}
