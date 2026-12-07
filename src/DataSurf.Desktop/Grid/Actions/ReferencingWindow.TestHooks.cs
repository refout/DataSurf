using Avalonia.Controls;

namespace DataSurf.Desktop.Grid.Actions;

internal sealed partial class ReferencingWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static ReferencingWindow ForTest(IReadOnlyList<Option> options) => new(options);

}
