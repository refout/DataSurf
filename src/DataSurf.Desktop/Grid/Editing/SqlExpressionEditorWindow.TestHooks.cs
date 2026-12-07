using Avalonia.Controls;

namespace DataSurf.Desktop.Grid.Editing;

internal sealed partial class SqlExpressionEditorWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static SqlExpressionEditorWindow ForTest(string column) => new(column, null);

    // 仅供测试/自检使用：产品代码不得调用。
    internal string? PreviewForTest => _preview.Text;

}
