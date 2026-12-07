using Avalonia.Controls;

namespace DataSurf.Desktop.Grid.Actions;

internal sealed partial class GridRecordWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static GridRecordWindow ForTest(ResultGridView grid) => new GridRecordWindow(grid);

}
