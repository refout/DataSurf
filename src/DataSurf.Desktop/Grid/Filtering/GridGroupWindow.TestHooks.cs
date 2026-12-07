using Avalonia.Controls;

namespace DataSurf.Desktop.Grid.Filtering;

internal sealed partial class GridGroupWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static GridGroupWindow ForTest(string column, IReadOnlyList<Group> groups) =>
        new(column, groups);

}
