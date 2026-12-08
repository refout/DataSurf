using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using DataSurf.Core.Results.GridParity;
using DataSurf.Core.Values;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    /// <summary>按列记录的显示类型覆盖；未覆盖走 <see cref="ColumnDisplayType.Auto"/>。</summary>
    private readonly Dictionary<int, ColumnDisplayType> _displayTypeOverrides = new();

    /// <summary>取某列当前生效的显示类型；未覆盖返回 <see cref="ColumnDisplayType.Auto"/>。</summary>
    public ColumnDisplayType DisplayTypeAt(int index) =>
        _displayTypeOverrides.TryGetValue(index, out var type) ? type : ColumnDisplayType.Auto;

    /// <summary>写入某列显示类型覆盖；<see cref="ColumnDisplayType.Auto"/> 清除覆盖并重渲染整表。</summary>
    public void SetColumnDisplayType(int index, ColumnDisplayType type)
    {
        if (index < 0 || index >= ColumnCount)
        {
            return;
        }

        if (type == ColumnDisplayType.Auto)
        {
            _displayTypeOverrides.Remove(index);
        }
        else
        {
            _displayTypeOverrides[index] = type;
        }

        RebuildRows();
        FilterChanged?.Invoke();
    }

    /// <summary>按列形状解析适用的显示类型清单；供列头子菜单逐项出项。</summary>
    internal IReadOnlyList<ColumnDisplayType> ApplicableDisplayTypes(int index)
    {
        var shape = index >= 0 && _result is not null
            ? ValueRules.Classify(_result.Columns[index].TypeName)
            : ValueShape.Unknown;
        return DisplayTypeCatalog.Applicable(shape);
    }

    /// <summary>测试回读：按列覆盖后的单元格渲染文本；不绕过既有格式回退口径。</summary>
    internal string RenderedTextAt(int row, int column)
    {
        if (row < 0 || row >= _rows.Count || column < 0 || column >= ColumnCount)
        {
            return string.Empty;
        }

        var dataRow = _rows[row];
        return RenderText(dataRow, column);
    }

    /// <summary>按列覆盖格式渲染一行单元格文本。</summary>
    private string RenderText(DataRow row, int column) =>
        Format(row.Current(column), row.TypeNameAt(column), DisplayTypeAt(column));

    /// <summary>自检/测试回读：把「更改显示类型」子菜单按真实目录渲染成可截图的面板。</summary>
    internal Control DebugDisplayTypeMenu(int index)
    {
        var shape = index >= 0 && _result is not null
            ? ValueRules.Classify(_result.Columns[index].TypeName)
            : ValueShape.Unknown;
        var effective = DisplayTypeAt(index) == ColumnDisplayType.Auto
            ? DisplayTypeCatalog.DefaultFor(shape)
            : DisplayTypeAt(index);

        var rows = new StackPanel { Spacing = 2 };
        foreach (var type in ApplicableDisplayTypes(index))
        {
            var active = type == effective;
            var row = new DockPanel { Height = 28 };
            var check = new TextBlock
            {
                Width = 22,
                Text = active ? "✓" : string.Empty,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var label = new TextBlock
            {
                Text = Ui.T(DisplayTypeCatalog.HeaderKey(type)),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
            };
            DockPanel.SetDock(check, Dock.Left);
            row.Children.Add(check);
            row.Children.Add(label);
            rows.Children.Add(row);
        }

        return new Border
        {
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10),
            Child = rows,
        };
    }
}
