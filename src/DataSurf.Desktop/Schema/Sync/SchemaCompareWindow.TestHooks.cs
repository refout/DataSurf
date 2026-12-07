using Avalonia.Controls;

namespace DataSurf.Desktop.Schema.Sync;

internal sealed partial class SchemaCompareWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal string SummaryForTest => _summary.Text ?? string.Empty;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int DifferenceCountForTest => _list.ItemsSource is string[] rows ? rows.Length : 0;

    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task CompareForTestAsync(int left, int right)
    {
        _left.SelectedIndex = left;
        _right.SelectedIndex = right;
        await CompareAsync();
    }

}
