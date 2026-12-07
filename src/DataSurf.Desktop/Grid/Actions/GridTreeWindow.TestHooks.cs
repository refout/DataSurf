using Avalonia.Controls;

namespace DataSurf.Desktop.Grid.Actions;

internal sealed partial class GridTreeWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static GridTreeWindow ForTest(string column, IReadOnlyList<Node> nodes) =>
        new(column, nodes);

}
