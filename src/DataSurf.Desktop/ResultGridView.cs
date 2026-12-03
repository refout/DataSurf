using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using DataSurf.Abstractions;

namespace DataSurf.Desktop;

/// <summary>
/// 结果网格。自己画、自己滚，只画可见行：
/// 10 万行结果也只按视口算几十行，不建控件、不摆布局。
/// </summary>
internal sealed class ResultGridView : Control
{
    // 行高与表头取自 DataGrip 实测：结果行 24、表头 26，行号栏压到 44 宽
    private const double RowHeight = 24;
    private const double HeaderHeight = 26;
    private const double GutterWidth = 44;

    private static readonly Typeface Mono = new(FontFamily.Parse(Palette.MonoFont));
    private static readonly Typeface Ui = new(FontFamily.Default);
    private static readonly Typeface UiBold = new(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold);

    private QueryResult? _result;
    private double[] _widths = Array.Empty<double>();
    private double _offsetX;
    private double _offsetY;

    private static readonly IBrush StripeBrush = new SolidColorBrush(Color.Parse("#212327"));
    private static readonly IPen RowLinePen = new Pen(new SolidColorBrush(Color.Parse("#212327")), 1);

    public ResultGridView()
    {
        ClipToBounds = true;
    }

    public void SetResult(QueryResult? result)
    {
        _result = result;
        _offsetX = 0;
        _offsetY = 0;
        _widths = MeasureWidths(result);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var bounds = new Rect(Bounds.Size);
        context.FillRectangle(Palette.Background, bounds);

        if (_result is null)
        {
            DrawCentered(context, bounds, "执行后在此显示结果", Palette.Muted);
            return;
        }

        if (_result.Columns.Count == 0)
        {
            var text = _result.AffectedRows > 0
                ? "影响行数 " + _result.AffectedRows
                : _result.Message ?? "语句已执行";
            DrawCentered(context, bounds, text + " · " + _result.Elapsed.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture) + " ms", Palette.Muted);
            return;
        }

        context.FillRectangle(Palette.SurfaceAlt, new Rect(0, HeaderHeight, GutterWidth, Math.Max(0, bounds.Height - HeaderHeight)));

        DrawHeader(context, bounds);
        DrawRows(context, bounds);
        DrawEmptyState(context, bounds);
    }

    private void DrawHeader(DrawingContext context, Rect bounds)
    {
        var headerRect = new Rect(0, 0, bounds.Width, HeaderHeight);
        context.FillRectangle(Palette.SurfaceAlt, headerRect);
        context.DrawLine(new Pen(Palette.Border), new Point(0, HeaderHeight - 0.5), new Point(bounds.Width, HeaderHeight - 0.5));

        using (context.PushClip(new Rect(GutterWidth, 0, Math.Max(0, bounds.Width - GutterWidth), HeaderHeight)))
        {
            var x = GutterWidth - _offsetX;
            for (var i = 0; i < _result!.Columns.Count; i++)
            {
                var column = _result.Columns[i];
                var label = new FormattedText(column.Name, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, UiBold, 12, Palette.Muted);
                context.DrawText(label, new Point(x + 8, (HeaderHeight - label.Height) / 2));

                x += _widths[i];
                context.DrawLine(new Pen(Palette.Border), new Point(x - _offsetX - 0.5, 4), new Point(x - _offsetX - 0.5, HeaderHeight - 4));
            }
        }

        var index = new FormattedText("#", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Ui, 11, Palette.Faint);
        context.DrawText(index, new Point(12, (HeaderHeight - index.Height) / 2));
        context.DrawLine(new Pen(Palette.Border), new Point(GutterWidth - 0.5, 0), new Point(GutterWidth - 0.5, HeaderHeight));
    }

    private void DrawRows(DrawingContext context, Rect bounds)
    {
        var rows = _result!.Rows;
        var bodyTop = HeaderHeight;
        var bodyHeight = Math.Max(0, bounds.Height - HeaderHeight);
        var first = (int)Math.Floor(Math.Max(0, _offsetY) / RowHeight);
        var visible = (int)Math.Ceiling(bodyHeight / RowHeight) + 1;
        var last = Math.Min(rows.Count - 1, first + visible);

        using (context.PushClip(new Rect(0, bodyTop, bounds.Width, bodyHeight)))
        {
            var y = bodyTop + first * RowHeight - _offsetY;
            var tableWidth = Math.Min(bounds.Width, GutterWidth + _widths.Sum() - _offsetX);
            for (var row = first; row <= last; row++)
            {
                if (row % 2 == 1)
                {
                    context.FillRectangle(StripeBrush, new Rect(0, y, Math.Max(GutterWidth, tableWidth), RowHeight));
                }

                // DataGrip 的结果网格每行有一条极淡的分隔线，少了它整片数据会糊在一起
                context.DrawLine(RowLinePen, new Point(0, y + RowHeight - 0.5), new Point(Math.Max(GutterWidth, tableWidth), y + RowHeight - 0.5));

                var rowNumber = new FormattedText(
                    (row + 1).ToString(CultureInfo.InvariantCulture),
                    CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    Ui,
                    11,
                    Palette.Muted);
                context.DrawText(rowNumber, new Point(12, y + (RowHeight - rowNumber.Height) / 2));

                var values = rows[row];
                var x = GutterWidth - _offsetX;
                for (var i = 0; i < values.Length && i < _widths.Length; i++)
                {
                    using (context.PushClip(new Rect(Math.Max(GutterWidth, x), y, Math.Min(_widths[i], bounds.Width - Math.Max(GutterWidth, x)), RowHeight)))
                    {
                        var value = values[i];
                        var brush = value is null ? Palette.Muted : Palette.Code;
                        var text = new FormattedText(
                            Format(value),
                            CultureInfo.CurrentCulture,
                            FlowDirection.LeftToRight,
                            Mono,
                            12,
                            brush);
                        context.DrawText(text, new Point(x + 8, y + (RowHeight - text.Height) / 2));
                    }

                    x += _widths[i];
                }

                y += RowHeight;
            }
        }
    }

    private void DrawEmptyState(DrawingContext context, Rect bounds)
    {
        if (_result!.Rows.Count == 0)
        {
            DrawCentered(context, new Rect(0, HeaderHeight, bounds.Width, bounds.Height - HeaderHeight), "0 行", Palette.Muted);
        }

        if (_result.Truncated)
        {
            var hint = new FormattedText(
                "结果已截断，只显示前 " + _result.Rows.Count + " 行",
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                Ui,
                11,
                Palette.Muted);
            context.DrawText(hint, new Point(GutterWidth + 8, bounds.Height - hint.Height - 6));
        }
    }

    private static void DrawCentered(DrawingContext context, Rect area, string text, IBrush brush)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Ui, 12, brush);
        context.DrawText(
            formatted,
            new Point(area.X + (area.Width - formatted.Width) / 2, area.Y + (area.Height - formatted.Height) / 2));
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (_result is null)
        {
            return;
        }

        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            var totalWidth = _widths.Sum();
            var maxX = Math.Max(0, totalWidth - Math.Max(0, Bounds.Width - GutterWidth));
            _offsetX = Math.Clamp(_offsetX - e.Delta.Y * 80, 0, maxX);
        }
        else
        {
            var maxY = Math.Max(0, _result.Rows.Count * RowHeight - Math.Max(0, Bounds.Height - HeaderHeight));
            _offsetY = Math.Clamp(_offsetY - e.Delta.Y * RowHeight * 3, 0, maxY);
        }

        InvalidateVisual();
        e.Handled = true;
    }

    private static double[] MeasureWidths(QueryResult? result)
    {
        if (result is null || result.Columns.Count == 0)
        {
            return Array.Empty<double>();
        }

        var widths = new double[result.Columns.Count];
        for (var i = 0; i < widths.Length; i++)
        {
            var header = new FormattedText(
                result.Columns[i].Name,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                UiBold,
                12,
                Palette.Text);
            widths[i] = header.Width + 28;
        }

        var sample = Math.Min(result.Rows.Count, 80);
        for (var row = 0; row < sample; row++)
        {
            var values = result.Rows[row];
            for (var i = 0; i < values.Length && i < widths.Length; i++)
            {
                var width = Format(values[i]).Length * 7.4 + 24;
                if (width > widths[i])
                {
                    widths[i] = width;
                }
            }
        }

        for (var i = 0; i < widths.Length; i++)
        {
            widths[i] = Math.Clamp(widths[i], 90, 360);
        }

        return widths;
    }

    private static string Format(object? value) => value switch
    {
        null => "NULL",
        bool flag => flag ? "true" : "false",
        DateTime dateTime => dateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        DateTimeOffset offset => offset.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        byte[] bytes => "0x" + Convert.ToHexString(bytes, 0, Math.Min(bytes.Length, 8)) + (bytes.Length > 8 ? "…" : string.Empty),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };
}
