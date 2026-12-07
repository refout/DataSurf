using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaGrid = Avalonia.Controls.Grid;
using DataSurf.Abstractions;
using DataSurf.Core.Results.GridParity;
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

    /// <summary>按字符数折算列宽：7.8px/字符 + 92px 余量，落到给定上下限之间。</summary>
    private static double EstimateColumnWidth(int chars, double min, double max) =>
        Math.Clamp(chars * 7.8 + 92, min, max);

    /// <summary>
    /// 列头：名称点一下回库排序（Shift 追加多列），右侧漏斗打开本页取值筛选，
    /// 筛选生效时名称后面挂上本页命中数。整块头部都是本地行为，不额外发查询。
    /// </summary>
    private Control BuildHeader(int index, string name, string typeName)
    {
        var order = SortOrderFor(name);
        var typeGlyph = new TextBlock
        {
            Text = TypeGlyph(typeName),
            FontSize = 9,
            Foreground = Palette.Faint,
            Width = 12,
            Margin = new Thickness(0, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center,
        };
        ToolTip.SetTip(typeGlyph, typeName);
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

        // 排序热区：28×28 透明点击区；箭头与序号画在列名右侧的指示槽里，避免图标被拉伸。
        var sortButton = new Button
        {
            Classes = { "icon" },
            Width = 28,
            Height = 28,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Content = new Border { Width = 10, Height = 10 },
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        ToolTip.SetTip(sortButton, Ui.T("Grid Header Gesture Tooltip"));
        sortButton.PointerPressed += (_, e) =>
        {
            HandleHeaderGesture(index, false, e.KeyModifiers.HasFlag(KeyModifiers.Alt),
                e.KeyModifiers.HasFlag(KeyModifiers.Shift), e.KeyModifiers.HasFlag(KeyModifiers.Control));
            e.Handled = true;
        };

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
            if (e.KeyModifiers.HasFlag(KeyModifiers.Alt))
            {
                AppendOrder(index, descending: true, SortTriggerKind.Explicit);
            }
        };

        var header = new DockPanel
        {
            LastChildFill = true,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        DockPanel.SetDock(filter, Dock.Right);
        header.Children.Add(filter);
        DockPanel.SetDock(sortButton, Dock.Right);
        header.Children.Add(sortButton);
        header.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 0,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { typeGlyph, label, SortIndicatorSlot(order), hit },
        });
        return header;
    }

    /// <summary>列名右侧的排序指示槽：未排序留空位保持对齐；多列时与右侧按钮上的指示一致。</summary>
    private static Control SortIndicatorSlot((bool Descending, int Priority)? order) =>
        order is null
            ? new Border { Width = 14, Margin = new Thickness(4, 0, 0, 0) }
            : SortIndicator(order.Value.Descending, order.Value.Priority);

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

    /// <summary>
    /// 排序指示：升序画向上实心三角，降序画向下实心三角；多列排序时箭头左侧挂优先级序号。
    /// 未排序由调用方给空位，这里不画任何箭头。
    /// </summary>
    private static Control SortIndicator(bool descending, int priority)
    {
        var arrow = new Avalonia.Controls.Shapes.Path
        {
            Data = descending
                ? Geometry.Parse("M0,2 L5,8 L10,2 Z")
                : Geometry.Parse("M0,8 L5,2 L10,8 Z"),
            Fill = Palette.Accent,
            Width = 10,
            Height = 8,
            Stretch = Stretch.Fill,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        if (priority > 1)
        {
            panel.Children.Add(new TextBlock
            {
                Text = priority.ToString(CultureInfo.InvariantCulture),
                FontSize = 9,
                Foreground = Palette.Accent,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        panel.Children.Add(arrow);
        return panel;
    }

    private static Control BuildCell(DataRow row, int index, bool numeric)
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
        }

        cell.PropertyChanged += Sync;
        text.DetachedFromVisualTree += (_, _) => cell.PropertyChanged -= Sync;

        return new AvaloniaGrid { Children = { text, marker } };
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

    private static string Format(object? value) => value switch
    {
        null => "NULL",
        bool flag => flag ? "true" : "false",
        DateTime dateTime => dateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        DateTimeOffset offset => (DisplayTimeZone is null ? offset : TimeZoneInfo.ConvertTime(offset, DisplayTimeZone))
            .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        byte[] bytes => "0x" + System.Convert.ToHexString(bytes, 0, Math.Min(bytes.Length, 8)) + (bytes.Length > 8 ? "…" : string.Empty),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };
}
