using Avalonia.Controls;

namespace DataSurf.Desktop.Grid.Actions;

internal sealed partial class GridTransposeWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static GridTransposeWindow ForTest(ResultGridView grid) => new GridTransposeWindow(grid);

    // 仅供测试/自检使用：产品代码不得调用。
    internal string TextForTest => _text;

}
