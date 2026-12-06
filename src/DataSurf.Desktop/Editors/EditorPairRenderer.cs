using Avalonia;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Editors;

/// <summary>
/// 括号/引号配对高亮：光标落在某一半上时，配对项压一层底色；未闭合项用错误色标出。
/// 配对结论来自 <see cref="SqlPairMatcher"/>，本类只负责把偏移画到文本视图上。
/// </summary>
internal sealed class EditorPairRenderer : IBackgroundRenderer
{
    private readonly TextEditor _editor;
    private SqlPair? _pair;

    public EditorPairRenderer(TextEditor editor)
    {
        _editor = editor;
        editor.TextArea.TextView.BackgroundRenderers.Add(this);
    }

    public KnownLayer Layer => KnownLayer.Selection;

    /// <summary>按当前光标位置重算高亮；文本与光标由外壳侧传入。</summary>
    public void Refresh(string text, int caret)
    {
        _pair = SqlPairMatcher.At(text, caret);
        Redraw();
    }

    public void Clear()
    {
        _pair = null;
        Redraw();
    }

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (_pair is not { } pair || textView.Document is null)
        {
            return;
        }

        var brush = pair.Closed ? Palette.AccentSoft : Palette.Error;
        DrawSymbol(textView, drawingContext, pair.Open, SymbolLength(pair.Kind), brush);
        if (pair.Close >= 0)
        {
            DrawSymbol(textView, drawingContext, pair.Close, SymbolLength(pair.Kind), brush);
        }
    }

    private static void DrawSymbol(TextView textView, DrawingContext drawingContext, int offset, int length, IBrush brush)
    {
        if (offset < 0)
        {
            return;
        }

        var rects = BackgroundGeometryBuilder
            .GetRectsForSegment(textView, new PairSpan(offset, length))
            .ToList();
        foreach (var rect in rects)
        {
            drawingContext.DrawRectangle(brush, null, rect);
        }
    }

    private static int SymbolLength(SqlPairKind kind) => kind == SqlPairKind.DollarQuote ? 2 : 1;

    private void Redraw() => _editor.TextArea.TextView.InvalidateLayer(KnownLayer.Selection);

    /// <summary>只为实现 ISegment 的区间视图，交给 BackgroundGeometryBuilder 算可视矩形。</summary>
    private readonly struct PairSpan(int offset, int length) : ISegment
    {
        public int Offset { get; } = offset;

        public int Length { get; } = length;

        public int EndOffset => Offset + Length;
    }
}
