using Avalonia.Controls;

namespace DataSurf.Desktop.Grid.Actions;

internal sealed partial class GridExtractorWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal string SummaryForTest =>
        "EXTRACTOR row=" + (_index + 1) + "/" + _rows.Count
        + " cols=" + _columns.Length
        + " first=" + (_columns.Length > 0 ? _columns[0] : "-");

    // 仅供测试/自检使用：产品代码不得调用。
    internal static GridExtractorWindow ForTest(
        string title,
        string[] columns,
        IReadOnlyList<string[]> rows,
        int index = 0) =>
        new GridExtractorWindow(title, columns, rows, index);

}
