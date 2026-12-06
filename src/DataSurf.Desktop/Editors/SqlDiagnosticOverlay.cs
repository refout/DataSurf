using System.Globalization;
using Avalonia;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Editors;
/// <summary>
/// 诊断标记：有问题的地方在字下面压一条红色波浪线，鼠标停上去就在该位置下方展开说明。
/// 提示跟着出错位置走，不把消息塞进底部状态栏——状态栏只留一个计数。
/// </summary>
internal sealed class SqlDiagnosticOverlay : IBackgroundRenderer
{
    private static readonly Typeface TipTypeface = new(Palette.MonoFont);

    private readonly TextEditor _editor;
    private IReadOnlyList<SqlDiagnostic> _diagnostics = Array.Empty<SqlDiagnostic>();
    private int? _tipStart;
    private Rect _tipBox;

    public SqlDiagnosticOverlay(TextEditor editor)
    {
        _editor = editor;
        var textView = editor.TextArea.TextView;
        textView.BackgroundRenderers.Add(this);
        textView.PointerMoved += OnPointerMoved;
        textView.PointerExited += (_, _) => HideTip();
    }

    public KnownLayer Layer => KnownLayer.Selection;

    /// <summary>替换当前诊断集合并按起始位置保留仍在的提示，随后重画。</summary>
    /// <param name="diagnostics">最新的诊断列表。</param>
    public void SetDiagnostics(IReadOnlyList<SqlDiagnostic> diagnostics)
    {
        _diagnostics = diagnostics;
        // 诊断是新实例，按起始位置认“还是不是原来那条”，否则每次重算都会把提示关掉
        if (_tipStart is { } start && diagnostics.All(diagnostic => diagnostic.Start != start))
        {
            _tipStart = null;
        }

        Redraw();
    }

    /// <summary>当前诊断快照；问题项切换器按这份真实诊断列表遍历。</summary>
    public IReadOnlyList<SqlDiagnostic> CurrentDiagnostics => _diagnostics;

    /// <summary>给自检用：直接把第一条诊断的说明画出来，用来截图核对内容。</summary>
    public void ShowFirst()
    {
        if (_diagnostics.Count == 0)
        {
            return;
        }

        _tipStart = _diagnostics[0].Start;
        Redraw();
    }

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (_diagnostics.Count == 0 || textView.Document is null)
        {
            return;
        }

        var errorPen = new Pen(Palette.Error, 1.2);
        var warningPen = new Pen(Palette.Muted, 1, new DashStyle(new double[] { 2, 2 }, 0));
        Rect? tipAnchor = null;
        foreach (var diagnostic in _diagnostics)
        {
            var length = Math.Max(diagnostic.Length, 1);
            var end = Math.Min(diagnostic.Start + length, textView.Document.TextLength);
            if (diagnostic.Start >= end)
            {
                continue;
            }

            var rects = BackgroundGeometryBuilder
                .GetRectsForSegment(textView, new Span(diagnostic.Start, end - diagnostic.Start))
                .ToList();
            // 错误画锯齿、警告画虚线，扫一眼就能分清“写错了”和“可能要改”
            var warning = diagnostic.Severity == SqlDiagnosticSeverity.Warning;
            foreach (var rect in rects)
            {
                drawingContext.DrawGeometry(null, warning ? warningPen : errorPen, warning ? Underline(rect) : Squiggle(rect));
            }

            if (_tipStart == diagnostic.Start && rects.Count > 0)
            {
                tipAnchor = rects[0];
            }
        }

        if (tipAnchor is { } anchor)
        {
            DrawTip(textView, drawingContext, anchor);
        }
    }

    private void DrawTip(TextView textView, DrawingContext drawingContext, Rect anchor)
    {
        var target = _diagnostics.FirstOrDefault(diagnostic => diagnostic.Start == _tipStart);
        if (target is null)
        {
            return;
        }

        var formatted = new FormattedText(
            target.Message,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            TipTypeface,
            11.5,
            Palette.Text);

        // 第二行只写能做的操作，用户不用去翻文档
        var hint = new FormattedText(
            target.Suggestion is null ? "Ctrl+Alt+H 忽略此条" : "Alt+Enter 应用建议 · Ctrl+Alt+H 忽略此条",
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            TipTypeface,
            10.5,
            Palette.Faint);

        var width = Math.Min(Math.Max(formatted.Width, hint.Width) + 16, Math.Max(180, textView.Bounds.Width - 24));
        var height = formatted.Height + hint.Height + 12;
        var left = Math.Clamp(anchor.Left, 6, Math.Max(6, textView.Bounds.Width - width - 6));
        var top = anchor.Bottom + 3;
        if (top + height > textView.Bounds.Height - 6)
        {
            // 贴近底部时翻到行上方，避免被裁掉
            top = Math.Max(4, anchor.Top - height - 3);
        }

        var box = new Rect(left, top, width, height);
        _tipBox = box;
        drawingContext.DrawRectangle(
            Palette.Surface,
            new Pen(target.Severity == SqlDiagnosticSeverity.Warning ? Palette.Muted : Palette.Error, 1),
            new RoundedRect(box, 4));
        using (drawingContext.PushClip(box.Deflate(new Thickness(6, 4))))
        {
            drawingContext.DrawText(formatted, new Point(box.Left + 8, box.Top + 4));
            drawingContext.DrawText(hint, new Point(box.Left + 8, box.Top + 5 + formatted.Height));
        }
    }

    /// <summary>直虚线：警告用，只标“这里可能有问题”，不喊错。</summary>
    private static StreamGeometry Underline(Rect rect)
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        var y = rect.Bottom - 1;
        context.BeginFigure(new Point(rect.Left, y), isFilled: false);
        context.LineTo(new Point(rect.Right, y));
        context.EndFigure(isClosed: false);
        return geometry;
    }

    /// <summary>取某个偏移处的诊断，供 Alt+Enter 就地修正。</summary>
    public SqlDiagnostic? At(int offset) =>
        _diagnostics.FirstOrDefault(diagnostic => offset >= diagnostic.Start
                                                  && offset <= diagnostic.Start + Math.Max(diagnostic.Length, 1));

    /// <summary>清空标记：结构没就绪时不能留着上一轮的红线。</summary>
    public void Clear() => SetDiagnostics(Array.Empty<SqlDiagnostic>());

    /// <summary>锯齿线：沿着行的下沿每 2px 折一次，DataGrip 那种观感。</summary>
    private static StreamGeometry Squiggle(Rect rect)
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        var y = rect.Bottom - 1.5;
        context.BeginFigure(new Point(rect.Left, y), isFilled: false);
        var up = true;
        for (var x = rect.Left; x < rect.Right; x += 2)
        {
            context.LineTo(new Point(Math.Min(x + 2, rect.Right), up ? y - 2.2 : y));
            up = !up;
        }

        context.EndFigure(isClosed: false);
        return geometry;
    }

    private void OnPointerMoved(object? sender, Avalonia.Input.PointerEventArgs e)
    {
        if (_diagnostics.Count == 0 || _editor.Document is null)
        {
            HideTip();
            return;
        }

        var textView = _editor.TextArea.TextView;
        var point = e.GetPosition(textView);
        // 指针移到提示框上时保持不动，否则会因为在框内找不到诊断来回闪
        if (_tipStart is not null && _tipBox.Contains(point))
        {
            return;
        }

        var position = textView.GetPosition(point);
        if (position is null)
        {
            HideTip();
            return;
        }

        var offset = _editor.Document.GetOffset(position.Value.Location);
        foreach (var diagnostic in _diagnostics)
        {
            var end = diagnostic.Start + Math.Max(diagnostic.Length, 1);
            if (offset < diagnostic.Start || offset > end)
            {
                continue;
            }

            if (_tipStart == diagnostic.Start)
            {
                return;
            }

            _tipStart = diagnostic.Start;
            Redraw();
            return;
        }

        HideTip();
    }

    private void HideTip()
    {
        if (_tipStart is null)
        {
            return;
        }

        _tipStart = null;
        Redraw();
    }

    private void Redraw() => _editor.TextArea.TextView.InvalidateLayer(KnownLayer.Selection);

    /// <summary>只为实现 ISegment 的区间视图，交给 BackgroundGeometryBuilder 算可视矩形。</summary>
    private readonly struct Span(int offset, int length) : ISegment
    {
        public int Offset { get; } = offset;

        public int Length { get; } = length;

        public int EndOffset => Offset + Length;
    }
}
