using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaGrid = Avalonia.Controls.Grid;
using DataSurf.Abstractions;
using DataSurf.Core.Settings;
using DataSurf.Core.Values;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    /// <summary>列类型的小标记，按 DataGrip 的读法用最少的字符区分数值/文本/时间/布尔/JSON。</summary>
    private static string TypeGlyph(string typeName)
    {
        var type = typeName.ToLowerInvariant();
        if (type.Contains("bool", StringComparison.Ordinal))
        {
            return "◑";
        }

        if (type.Contains("date", StringComparison.Ordinal) || type.Contains("time", StringComparison.Ordinal))
        {
            return "◷";
        }

        if (type.Contains("json", StringComparison.Ordinal))
        {
            return "{}";
        }

        if (type.Contains("int", StringComparison.Ordinal) || type.Contains("numeric", StringComparison.Ordinal)
            || type.Contains("decimal", StringComparison.Ordinal) || type.Contains("real", StringComparison.Ordinal)
            || type.Contains("double", StringComparison.Ordinal) || type.Contains("serial", StringComparison.Ordinal))
        {
            return "#";
        }

        if (type.Contains("bytea", StringComparison.Ordinal) || type.Contains("blob", StringComparison.Ordinal))
        {
            return "▣";
        }

        return "A";
    }

    /// <summary>列宽按表头和本页内容估一个稳定的像素值，别让 DataGrid 的 Auto 把表头图标挤在左边。</summary>
    private static double MeasureColumnWidth(QueryResult result, int index, string name)
    {
        var widest = name.Length;
        foreach (var row in result.Rows)
        {
            var text = row[index]?.ToString();
            if (text is { Length: > 0 } && text.Length > widest)
            {
                widest = Math.Min(text.Length, 48);
            }
        }

        return EstimateColumnWidth(widest, 110, 360);
    }

    /// <summary>类型字形字号基数（DIP）。</summary>
    internal const double BaseTypeGlyphFontSize = 9;

    /// <summary>类型字形字号 = 基数 × 缩放系数。</summary>
    internal static double TypeGlyphFontSize => UiScale.Apply(BaseTypeGlyphFontSize, ZoomPercent);

    /// <summary>按字符数折算列宽：7.8px/字符 + 92px 余量，落到给定上下限之间，再乘缩放系数。</summary>
    private static double EstimateColumnWidth(int chars, double min, double max) =>
        UiScale.Apply(Math.Clamp(chars * 7.8 + 92, min, max), ZoomPercent);

    /// <summary>
    /// 列头：名称点一下回库排序（Shift 追加多列），右侧漏斗打开本页取值筛选，
    /// 筛选生效时名称后面挂上本页命中数。整块头部都是本地行为，不额外发查询。
    /// </summary>
    private Control BuildHeader(int index, string name, string typeName)
    {
        var order = SortOrderFor(name);
        var typeGlyph = new TextBlock
        {
            Tag = "type-glyph",
            Text = TypeGlyph(typeName),
            FontSize = TypeGlyphFontSize,
            Foreground = Palette.Faint,
            Width = 12,
            Margin = new Thickness(0, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center,
        };
        ToolTip.SetTip(typeGlyph, typeName);
        _headerGlyphs.Add(typeGlyph);
        var label = new TextBlock
        {
            Text = name + MarkerSuffix(index),
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var encoding = _markers.GetEncoding(index);
        if (encoding.Length > 0)
        {
            ToolTip.SetTip(label, name + " · " + encoding);
        }
        var hit = new TextBlock
        {
            FontSize = 10,
            Foreground = Palette.Faint,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 0, 0),
        };

        // DataGrip 的表头漏斗是常驻的，不是点开列名后才出现的排序箭头。
        var filter = new Button
        {
            Classes = { "icon" },
            Width = 28,
            Height = 28,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Content = FunnelGlyph(Palette.Text),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        ToolTip.SetTip(filter, Ui.T("Grid Filter Column Tooltip"));

        var flyout = new Flyout
        {
            Placement = PlacementMode.BottomEdgeAlignedLeft,
        };
        flyout.Opening += (_, _) => flyout.Content = BuildValueFilterPanel(index, name, flyout);
        filter.Flyout = flyout;
        _headerFilters.Add(filter);

        // 排序热区就在列名右侧的指示槽上（见 SortIndicatorSlot），列名本身只负责选列。

        void RefreshHit()
        {
            var active = _filtersEnabled && HasValueFilter(index);
            hit.Text = active ? ColumnHitCount(index).ToString(CultureInfo.InvariantCulture) : string.Empty;
            filter.Content = active ? FunnelGlyph(Palette.Accent, true) : FunnelGlyph(Palette.Text);
        }

        RefreshHit();
        _filterHooks.Add(RefreshHit);

        label.PointerPressed += (_, e) =>
        {
            HandleHeaderGesture(index, false, e.KeyModifiers.HasFlag(KeyModifiers.Alt),
                e.KeyModifiers.HasFlag(KeyModifiers.Shift), e.KeyModifiers.HasFlag(KeyModifiers.Control));
            e.Handled = true;
        };
        label.DoubleTapped += (_, e) =>
        {
            // 双击与两次单击在 Core 手势判定里区分：Alt+双击追加降序，判定口径与单击入口一致。
            HandleHeaderGesture(index, true, e.KeyModifiers.HasFlag(KeyModifiers.Alt),
                e.KeyModifiers.HasFlag(KeyModifiers.Shift), e.KeyModifiers.HasFlag(KeyModifiers.Control));
            e.Handled = true;
        };

        var header = new DockPanel
        {
            LastChildFill = true,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        DockPanel.SetDock(filter, Dock.Right);
        header.Children.Add(filter);
        header.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 0,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { typeGlyph, label, SortIndicatorSlot(order, index), hit },
        });

        // 列名与图标之外的表头空白也归到选列，避免点空处毫无反应。
        header.PointerPressed += (_, e) =>
        {
            HandleHeaderGesture(index, false, e.KeyModifiers.HasFlag(KeyModifiers.Alt),
                e.KeyModifiers.HasFlag(KeyModifiers.Shift), e.KeyModifiers.HasFlag(KeyModifiers.Control));
            e.Handled = true;
        };
        return header;
    }

    /// <summary>
    /// 列名右侧的排序指示槽：未排序时画 DataGrip 那种上下双箭头占位；排序后画方向箭头，
    /// 仅多键排序时在箭头右侧挂级别号（单键只画箭头，口径见 <see cref="SortOrderList.LevelNumber"/>）。
    /// 槽本身就是排序热区——裸点按不叠加排序，Alt+点叠加。
    /// </summary>
    private Control SortIndicatorSlot((bool Descending, int? Level)? order, int index)
    {
        var slot = new Button
        {
            Classes = { "icon" },
            Width = 18,
            Height = 20,
            Padding = new Thickness(0),
            Margin = new Thickness(4, 0, 0, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Content = order is null ? SortMarkerIdle() : SortIndicator(order.Value.Descending, order.Value.Level),
        };
        ToolTip.SetTip(slot, Ui.T("Grid Header Gesture Tooltip"));
        slot.PointerPressed += (_, e) =>
        {
            SortFromIndicator(index, e.KeyModifiers.HasFlag(KeyModifiers.Alt));
            e.Handled = true;
        };
        _headerSortSlots.Add(slot);
        return slot;
    }

    /// <summary>未排序态的排序标记：上下两个小实心三角，低对比，和 DataGrip 的初始标记同形。</summary>
    private static Control SortMarkerIdle() => new Avalonia.Controls.Shapes.Path
    {
        Tag = "sort-idle",
        Data = Geometry.Parse("M0,4 L4,1 L8,4 Z M0,8 L4,11 L8,8 Z"),
        Fill = Palette.Faint,
        Width = 8,
        Height = 12,
        Stretch = Stretch.Fill,
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Center,
    };

    /// <summary>DataGrip 表头那种小漏斗；启用筛选时填色，未启用只描边。</summary>
    private static Control FunnelGlyph(IBrush brush, bool filled = false) => new Avalonia.Controls.Shapes.Path
    {
        Data = Geometry.Parse("M1.5,2.5 L14.5,2.5 L9.4,8.6 L9.4,13.4 L6.6,11.9 L6.6,8.6 Z"),
        Stroke = brush,
        StrokeThickness = 1.1,
        Fill = filled ? brush : null,
        Stretch = Stretch.Uniform,
        Width = 16,
        Height = 16,
    };

    /// <summary>排序箭头与级别号字号基数（DIP）。</summary>
    internal const double BaseSortMarkerFontSize = 9;

    /// <summary>排序指示槽箭头与级别号共用的字形字号（DIP），随缩放系数重算；级别号跟随箭头刻度，不单独放大。</summary>
    internal static double SortMarkerFontSize => UiScale.Apply(BaseSortMarkerFontSize, ZoomPercent);

    /// <summary>
    /// 排序指示：升序画向上实心三角，降序画向下实心三角。级别号仅在多键排序时挂在箭头右侧：
    /// 单键排序（<paramref name="level"/> 为 null）只返回箭头，不画数字；多键按 ORDER BY 位置标 1、2……
    /// 实拍依据：capture-20261208.md §1，单键裁图 sort-single-key.png，双键裁图 sort-two-keys-levels.png。
    /// </summary>
    /// <param name="descending">是否降序。</param>
    /// <param name="level">级别号；null 表示单键排序，不画级别号。</param>
    private static Control SortIndicator(bool descending, int? level)
    {
        var arrow = new Avalonia.Controls.Shapes.Path
        {
            Tag = "sort-arrow",
            Data = descending
                ? Geometry.Parse("M0,2 L5,8 L10,2 Z")
                : Geometry.Parse("M0,8 L5,2 L10,8 Z"),
            Fill = Palette.Accent,
            Width = 10,
            Height = 8,
            Stretch = Stretch.Fill,
            VerticalAlignment = VerticalAlignment.Center,
        };

        if (level is null)
        {
            return arrow;
        }

        // 级别号与箭头共用同一字形刻度，紧贴箭头右侧排列。
        // TODO(sortlevel): 箭头与数字的精确间距、数字字号相对箭头的像素级匹配，待拿到干净的 100% 缩放实拍裁图后逐像素复核；
        // 依据：capture-report-20261208.md §6 记录 150%/200% 缩放对照与级别号字号尚未取证，当前沿用仓库既有刻度，不另编像素值。
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                arrow,
                new TextBlock
                {
                    Text = level.Value.ToString(CultureInfo.InvariantCulture),
                    FontSize = SortMarkerFontSize,
                    Foreground = Palette.Accent,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            },
        };
        return panel;
    }

    private static Control BuildCell(DataRow row, int index, bool numeric, bool isBool)
    {
        var cell = row.Cells[index];
        // 数据用等宽字体是取数工具的排版约定，不算控件参数；字号、内边距吃库的默认值
        var text = new TextBlock
        {
            FontFamily = MonoFamily,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = numeric ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Text = cell.Text,
            Foreground = cell.Brush,
        };

        // 文本模式下 true 前画一个白点，和 false 区分；false 与 NULL 不画。
        // TODO(d24): 白点直径与距文字间距待 DataGrip 实拍量值回填；当前按字号等比占位，
        // 只保证位于文字左侧、垂直居中、深浅主题下可辨。
        var dot = new Ellipse
        {
            Fill = Palette.TextStrong,
            VerticalAlignment = VerticalAlignment.Center,
            Width = CellFontSize * 0.5,
            Height = CellFontSize * 0.5,
            Margin = new Thickness(0, 0, 4, 0),
            IsVisible = false,
        };

        // 未提交的单元格左上角一小块绿色角标，和 DataGrip 的未提交标记一致
        var marker = new Border
        {
            Width = 5,
            Height = 2,
            Background = EditBrush,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            IsVisible = cell.Edited,
        };

        // 模板内直接订阅单元格状态，避免反射 Binding 在 NativeAOT 下失效
        void Sync(object? sender, PropertyChangedEventArgs args)
        {
            text.Text = cell.Text;
            text.Foreground = cell.Brush;
            marker.IsVisible = cell.Edited;
            dot.IsVisible = isBool
                && BooleanInputRules.StateOf(row.Current(index)) == BooleanCycleState.True;
        }

        Sync(null, new PropertyChangedEventArgs(string.Empty));
        cell.PropertyChanged += Sync;
        text.DetachedFromVisualTree += (_, _) => cell.PropertyChanged -= Sync;

        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { dot, text },
        };
        return new AvaloniaGrid { Children = { content, marker } };
    }

    /// <summary>按列类型给的编辑器：布尔给三态下拉，日期给日历，其余仍是可直接键入的文本框。</summary>
    private Control BuildEditor(DataRow row, int index, DataKind kind) => new CellValueEditor(this, row, index, kind);

    /// <summary>取这一列第一个非空值，用来判断文本能不能解析。</summary>
    private object? SampleValue(int index)
    {
        var result = _result;
        if (result is null)
        {
            return null;
        }

        foreach (var row in result.Rows)
        {
            if (index < row.Length && row[index] is { } value and not DBNull)
            {
                return value;
            }
        }

        return null;
    }

    /// <summary>列类型决定编辑器与解析口径，优先看 provider 给的类型名。</summary>
    private static DataKind KindOf(QueryResult result, int index)
    {
        var type = result.Columns[index].TypeName;
        if (type.Contains("bool", StringComparison.OrdinalIgnoreCase))
        {
            return DataKind.Bool;
        }

        if (type.Contains("timestamp", StringComparison.OrdinalIgnoreCase)
            || type.Contains("date", StringComparison.OrdinalIgnoreCase)
            || type.Contains("time", StringComparison.OrdinalIgnoreCase))
        {
            return DataKind.Temporal;
        }

        if (type.Contains("int", StringComparison.OrdinalIgnoreCase)
            || type.Contains("numeric", StringComparison.OrdinalIgnoreCase)
            || type.Contains("decimal", StringComparison.OrdinalIgnoreCase)
            || type.Contains("double", StringComparison.OrdinalIgnoreCase)
            || type.Contains("real", StringComparison.OrdinalIgnoreCase)
            || type.Contains("serial", StringComparison.OrdinalIgnoreCase)
            || type.Contains("money", StringComparison.OrdinalIgnoreCase))
        {
            return DataKind.Numeric;
        }

        return IsNumericColumn(result, index) ? DataKind.Numeric : DataKind.Text;
    }

    private static bool IsNumericColumn(QueryResult result, int index)
    {
        var sample = Math.Min(result.Rows.Count, 20);
        var seen = 0;
        for (var row = 0; row < sample; row++)
        {
            var values = result.Rows[row];
            if (index >= values.Length)
            {
                continue;
            }

            var value = values[index];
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

    // 六类格式映射：DateTime→DateTimeFormat；DateTimeOffset→DateTimeWithZoneFormat；DateOnly→DateFormat；TimeOnly→TimeFormat。
    // timetz 一类带偏移的纯时间按列类型名投影成 TimeWithOffset 走 TimeWithZoneFormat；
    // 单独偏移标识走 TimeZoneFormat。带偏移的值按原始偏移展示，显示时区设置不二次换算，也不改写底层值。
    private static string Format(object? value) => Format(value, null);

    private static string Format(object? value, string? typeName)
    {
        // 判定只看列类型名，不在值上猜：Npgsql 把 timetz 投影成日期落在 BCL 纪元的 DateTimeOffset，
        // 这里只取时间部分与原始偏移，日期伪分量不进展示承载值。
        if (value is DateTimeOffset offset && ValueRules.Classify(typeName) == ValueShape.TimeWithZone)
        {
            value = TimeWithOffset.FromDateTimeOffset(offset);
        }

        return value switch
        {
            null => "NULL",
            bool flag => flag ? "true" : "false",
            DateTime dateTime => TemporalDisplay.Format(dateTime, TemporalFormats),
            DateTimeOffset raw => TemporalDisplay.Format(raw, TemporalFormats),
            DateOnly date => TemporalDisplay.Format(date, TemporalFormats),
            TimeOnly time => TemporalDisplay.Format(time, TemporalFormats),
            TimeWithOffset withOffset => TemporalDisplay.Format(withOffset, TemporalFormats),
            ZoneOffset zone => TemporalDisplay.Format(zone, TemporalFormats),
            byte[] bytes => "0x" + System.Convert.ToHexString(bytes, 0, Math.Min(bytes.Length, 8)) + (bytes.Length > 8 ? "…" : string.Empty),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty
        };
    }

    /// <summary>自检 / 测试回读单元格格式化出口；不绕过任何格式回退口径。</summary>
    internal static string DebugFormatValue(object? value) => Format(value);

    /// <summary>自检 / 测试回读出口；可按列类型名识别 timetz 一类带偏移的纯时间列。</summary>
    /// <param name="value">单元格原始值。</param>
    /// <param name="typeName">列类型名，取自 <see cref="ColumnInfo.TypeName"/>；为空时按 CLR 类型路由。</param>
    /// <returns>展示文本。</returns>
    internal static string DebugFormatValue(object? value, string? typeName) => Format(value, typeName);
}
