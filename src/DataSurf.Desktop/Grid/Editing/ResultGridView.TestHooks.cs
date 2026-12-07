namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal GridGroupWindow.Group[] GroupSummaryForTest()
    {
        if (_result is null || _result.Columns.Count == 0)
        {
            return Array.Empty<GridGroupWindow.Group>();
        }

        return _rows
            .GroupBy(row => Format(row.Current(0)), StringComparer.Ordinal)
            .Select(pair => new GridGroupWindow.Group(pair.Key, pair.Count()))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Value, StringComparer.Ordinal)
            .ToArray();
    }

}
