using Avalonia.Controls;

namespace DataSurf.Desktop.Grid.Columns;

internal sealed partial class GridColumnsWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static GridColumnsWindow ForTest(ResultGridView grid) => new GridColumnsWindow(grid);

}
