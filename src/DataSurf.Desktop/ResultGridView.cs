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
    private const double RowHeight = Tokens.GridRow;
    private const double HeaderHeight = Tokens.GridHeader;
    private const double GutterWidth = Tokens.GridGutter;

    private static readonly Typeface Mono = new(FontFamily.Parse(Palette.MonoFont));
    private static readonly Typeface Ui = new(FontFamily.Default);
    private static readonly Typeface UiBold = new(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold);

    private QueryResult? _result;
    private double[] _widths = Array.Empty<double>();
    private double _offsetX;
    private double _offsetY;

    // 显示用副本：排序只重排这一份，原始 QueryResult 不动，导出与重放不受影响
    private List<object?[]> _view = new();
    private int _sortColumn = -1;
    private bool _sortAscending = true;
    private int _dragColumn = -1;
    private double _dragOriginX;
    private double _dragOriginWidth;

    private static readonly IBrush StripeBrush = new SolidColorBrush(Color.Parse("#202225"));
    private static readonly IPen RowLinePen = new Pen(new SolidColorBrush(Color.Parse("#24262A")), 1);
    private static readonly IPen HeaderColumnPen = new Pen(new SolidColorBrush(Color.Parse("#33363B")), 1);

    public ResultGridView()
    {
        ClipToBounds = true;
    }

    /// <summary>当前结果。导出与列宽测量都读这份原始数据，不受排序影响。</summary>
    public QueryResult? Result => _result;

    public void SetResult(QueryResult? result)
    {
        _result = result;
        _offsetX = 0;
        _offsetY = 0;
        _sortColumn = -1;
        _sortAscending = true;
        _widths = MeasureWidths(result);
        _view = result is null ? new List<object?[]>() : result.Rows.Select(static row => row).ToList();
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

    /// <summary>数字列右对齐：DataGrip 就是这样，右对齐之后数值大小一眼可比。</summary>
    private bool IsNumericColumn(int index)
    {
        var sample = Math.Min(_view.Count, 20);
        var seen = 0;
        for (var row = 0; row < sample; row++)
        {
            if (index >= _view[row].Length)
            {
                continue;
            }

            var value = _view[row][index];
            if (value is null or DBNull)
            {
                continue;
            }

            seen++;
            if (value is not (sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal))
            {
                return false;
            }
        }

        return seen > 0;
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
                var sorted = _sortColumn == i;
                var label = new FormattedText(column.Name, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, UiBold, 12, sorted ? Palette.TextStrong : Palette.Muted);
                var numeric = IsNumericColumn(i);
                var labelX = numeric ? x + _widths[i] - 10 - label.Width : x + 10;
                context.DrawText(label, new Point(labelX, (HeaderHeight - label.Height) / 2));

                if (sorted)
                {
                    var arrow = new FormattedText(_sortAscending ? "↑" : "↓", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Ui, 11, Palette.Accent);
                    context.DrawText(arrow, new Point(labelX + label.Width + 2, (HeaderHeight - arrow.Height) / 2));
                }

                x += _widths[i];
                context.DrawLine(HeaderColumnPen, new Point(x - _offsetX - 0.5, 5), new Point(x - _offsetX - 0.5, HeaderHeight - 5));
            }
        }

        var index = new FormattedText("#", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Ui, 11, Palette.RowNumber);
        context.DrawText(index, new Point(12, (HeaderHeight - index.Height) / 2));
        context.DrawLine(HeaderColumnPen, new Point(GutterWidth - 0.5, 0), new Point(GutterWidth - 0.5, HeaderHeight));
    }

    private void DrawRows(DrawingContext context, Rect bounds)
    {
        var rows = _view;
        var bodyTop = HeaderHeight;
        var bodyHeight = Math.Max(0, bounds.Height - HeaderHeight);
        var first = (int)Math.Floor(Math.Max(0, _offsetY) / RowHeight);
        var visible = (int)Math.Ceiling(bodyHeight / RowHeight) + 1;
        var last = Math.Min(rows.Count - 1, first + visible);

        using (context.PushClip(new Rect(0, bodyTop, bounds.Width, bodyHeight)))
        {
            var y = bodyTop + first * RowHeight - _offsetY;
            for (var row = first; row <= last; row++)
            {
                // 条纹铺满整个视口宽度，DataGrip 也是这样；只铺到列宽会在右侧留一道断口
                if (row % 2 == 1)
                {
                    context.FillRectangle(StripeBrush, new Rect(0, y, bounds.Width, RowHeight));
                }

                // 每行一条极淡的分隔线，少了它整片数据会糊在一起
                context.DrawLine(RowLinePen, new Point(0, y + RowHeight - 0.5), new Point(bounds.Width, y + RowHeight - 0.5));

                var rowNumber = new FormattedText(
                    (row + 1).ToString(CultureInfo.InvariantCulture),
                    CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    Ui,
                    11,
                    Palette.RowNumber);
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
                        context.DrawText(text, new Point(x + 10, y + (RowHeight - text.Height) / 2));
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

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_result is null || _result.Columns.Count == 0)
        {
            return;
        }

        var point = e.GetPosition(this);
        if (point.Y > HeaderHeight)
        {
            return;
        }

        // 列头右边缘 5 像素内是拖拽把手，其余位置点一下排序
        var column = ColumnAt(point.X, out var onEdge);
        if (column < 0)
        {
            return;
        }

        if (onEdge)
        {
            _dragColumn = column;
            _dragOriginX = point.X;
            _dragOriginWidth = _widths[column];
            e.Pointer.Capture(this);
        }
        else
        {
            ToggleSort(column);
        }

        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_result is null || _result.Columns.Count == 0)
        {
            return;
        }

        var point = e.GetPosition(this);
        if (_dragColumn >= 0)
        {
            var width = Math.Clamp(_dragOriginWidth + (point.X - _dragOriginX), 48, 600);
            _widths[_dragColumn] = width;
            InvalidateVisual();
            return;
        }

        var onEdge = point.Y <= HeaderHeight && ColumnAt(point.X, out var edge) >= 0 && edge;
        Cursor = point.Y <= HeaderHeight
            ? new Cursor(onEdge ? StandardCursorType.SizeWestEast : StandardCursorType.Hand)
            : Cursor.Default;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_dragColumn >= 0)
        {
            _dragColumn = -1;
            e.Pointer.Capture(null);
            InvalidateVisual();
        }
    }

    /// <summary>列头命中：x 落在第几列，以及是否贴着这一列的右边缘。</summary>
    private int ColumnAt(double x, out bool onEdge)
    {
        onEdge = false;
        if (x < GutterWidth)
        {
            return -1;
        }

        var left = GutterWidth - _offsetX;
        for (var i = 0; i < _widths.Length; i++)
        {
            var right = left + _widths[i];
            if (x >= right - 5 && x <= right + 1)
            {
                onEdge = true;
                return i;
            }

            if (x >= left && x < right)
            {
                return i;
            }

            left = right;
        }

        return -1;
    }

    private void ToggleSort(int column)
    {
        if (_sortColumn == column)
        {
            _sortAscending = !_sortAscending;
        }
        else
        {
            _sortColumn = column;
            _sortAscending = true;
        }

        var ascending = _sortAscending;
        var comparer = Comparer<object?>.Create((a, b) =>
        {
            // 空值不参与方向翻转，永远沉底
            if (a is null || b is null)
            {
                return a is null ? (b is null ? 0 : 1) : -1;
            }

            var result = RowComparer.Instance.Compare(a, b);
            return ascending ? result : -result;
        });

        _view = _view.OrderBy(row => column < row.Length ? row[column] : null, comparer).ToList();
        _offsetY = 0;
        InvalidateVisual();
    }

    /// <summary>能比大小的按大小，其余按显示文本比。</summary>
    private sealed class RowComparer : IComparer<object?>
    {
        public static readonly RowComparer Instance = new();

        public int Compare(object? x, object? y)
        {
            if (ReferenceEquals(x, y))
            {
                return 0;
            }

            if (x is null || y is null)
            {
                return x is null ? (y is null ? 0 : 1) : -1;
            }

            if (x is IComparable comparable && x.GetType() == y.GetType())
            {
                return comparable.CompareTo(y);
            }

            return string.CompareOrdinal(Format(x), Format(y));
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {        base.OnPointerWheelChanged(e);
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
            widths[i] = header.Width + 20;
        }

        var sample = Math.Min(result.Rows.Count, 80);
        for (var row = 0; row < sample; row++)
        {
            var values = result.Rows[row];
            for (var i = 0; i < values.Length && i < widths.Length; i++)
            {
                var width = Format(values[i]).Length * 7.4 + 20;
                if (width > widths[i])
                {
                    widths[i] = width;
                }
            }
        }

        for (var i = 0; i < widths.Length; i++)
        {
            widths[i] = Math.Clamp(widths[i], 56, 320);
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
