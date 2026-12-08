using Avalonia.Controls;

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

    /// <summary>自检/测试回读：按给定值构造一个文本列就地单元格编辑器，用于布局与文本层断言；产品代码不得调用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Control BuildTestTextEditorForTest(object? value, string? typeName)
    {
        var row = new DataRow(this, new[] { value }, 1, 1, typeName is null ? null : new[] { typeName });
        return BuildEditor(row, 0, DataKind.Text);
    }

}
