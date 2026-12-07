using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Grid.Editing;

internal sealed partial class InsertRowWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static Window ForTest(string schema, string table, IReadOnlyList<ColumnInfo> columns) =>
        new InsertRowWindow(schema, table, columns);

}
