using Avalonia.Controls;

namespace DataSurf.Desktop.Grid.Actions;

internal sealed partial class GridChartWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static GridChartWindow ForTest(ResultGridView grid) => new GridChartWindow(grid);

    // 仅供测试/自检使用：产品代码不得调用。
    internal string SummaryForTest => _summary.Text ?? string.Empty;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int OrderForTest
    {
        get => _order.SelectedIndex;
        set => _order.SelectedIndex = value;
    }

}
