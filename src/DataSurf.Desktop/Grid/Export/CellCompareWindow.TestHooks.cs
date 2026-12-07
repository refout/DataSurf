using Avalonia.Controls;

namespace DataSurf.Desktop.Grid.Export;

internal sealed partial class CellCompareWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static CellCompareWindow ForTest(string column, string left, string right) =>
        new CellCompareWindow(column, left, right);

    // 仅供测试/自检使用：产品代码不得调用。
    internal string SummaryForTest => _summary.Text ?? string.Empty;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetTextForTest(string left, string right)
    {
        _left.Text = left;
        _right.Text = right;
        Compare();
    }

}
