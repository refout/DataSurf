using Avalonia.Controls;
using DataSurf.Core.Results.GridParity;

namespace DataSurf.Desktop.Grid.View;

/// <summary>
/// 列级高亮：选中列通过 <see cref="DataGridColumn.CellStyleClasses"/> 与表头 class 挂
/// <see cref="ColumnSelectionSpec.Class"/>，由网格样式按浅/深主题套半透明底色；
/// 列切换时旧列 class 一并移除，不残留。
/// </summary>
internal sealed partial class ResultGridView
{
    /// <summary>按当前选中列刷新各列单元格与表头的高亮 class。</summary>
    internal void ApplyColumnHighlight()
    {
        var selected = CurrentOutputColumn;

        foreach (var column in _grid.Columns)
        {
            var tag = column.Tag as int?;
            var active = tag == selected;
            SetClass(column.CellStyleClasses, ColumnSelectionSpec.Class, active);

            if (column.Header is Control header)
            {
                SetClass(header.Classes, ColumnSelectionSpec.Class, active);
            }
        }
    }

    private static void SetClass(Avalonia.Controls.Classes classes, string name, bool active)
    {
        if (active)
        {
            classes.Add(name);
        }
        else
        {
            classes.Remove(name);
        }
    }

    /// <summary>选中列单元格底色：主题色 40% 透明覆盖。</summary>
    private static Avalonia.Media.SolidColorBrush ColumnSelectedBrush()
    {
        var color = Avalonia.Media.Color.Parse(Palette.IsDark ? ColumnSelectionSpec.DarkFill : ColumnSelectionSpec.LightFill);
        return new Avalonia.Media.SolidColorBrush(color) { Opacity = ColumnSelectionSpec.Opacity };
    }

    /// <summary>选中列表头底色：同色加深（不透明度略高）。</summary>
    private static Avalonia.Media.SolidColorBrush ColumnSelectedHeaderBrush()
    {
        var color = Avalonia.Media.Color.Parse(Palette.IsDark ? ColumnSelectionSpec.DarkFill : ColumnSelectionSpec.LightFill);
        return new Avalonia.Media.SolidColorBrush(color) { Opacity = 0.55 };
    }
}
