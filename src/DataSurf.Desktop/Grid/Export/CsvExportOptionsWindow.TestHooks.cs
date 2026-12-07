using Avalonia.Controls;

namespace DataSurf.Desktop.Grid.Export;

internal sealed partial class CsvExportOptionsWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static CsvExportOptionsWindow ForTest(CsvExportOptions current) => new(current);

    // 仅供测试/自检使用：产品代码不得调用。
    internal CsvExportOptions OptionsForTest => BuildOptions();

}
