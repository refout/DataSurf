using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Schema.Editor.Table;

internal sealed partial class TableDocument
{
    /// <summary>
    /// 表数据页工具条的第四批动作入口：导出 INSERT、加列、导入 CSV、列选项。
    /// 菜单项只触发网格上的同一组事件，外壳处理器与控制台结果网格共用一套，不复制第二套实现。
    /// </summary>
    private Control BuildGrid4Button()
    {
        var flyout = new MenuFlyout();

        var columnOptions = new MenuItem { Header = "列选项…" };
        columnOptions.Click += (_, _) => _grid.RequestColumnOptions();
        var importCsv = new MenuItem { Header = "导入 CSV…" };
        importCsv.Click += (_, _) => _grid.RequestImportCsv();
        var addColumn = new MenuItem { Header = "加列…" };
        addColumn.Click += (_, _) => _grid.RequestAddColumn();
        var dump = new MenuItem { Header = "导出 INSERT…" };
        dump.Click += (_, _) => _grid.RequestDump();

        flyout.Items.Add(columnOptions);
        flyout.Items.Add(importCsv);
        flyout.Items.Add(addColumn);
        flyout.Items.Add(dump);

        var button = new Button
        {
            Content = "网格",
            FontSize = 12,
            Padding = new Thickness(6, 2, 6, 2),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            Flyout = flyout,
        };
        ToolTip.SetTip(button, "网格动作：列选项、导入 CSV、加列、导出 INSERT");
        return button;
    }
}
