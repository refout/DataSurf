using Avalonia.Controls;

namespace DataSurf.Desktop.Grid.Actions;

internal sealed partial class GridDumpDialog : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static GridDumpDialog ForTest(IReadOnlyList<string> statements) => new("probe", statements);

    // 仅供测试/自检使用：产品代码不得调用。
    internal string? BodyForTest => _body.Text;

}
