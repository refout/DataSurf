using Avalonia.Controls;

namespace DataSurf.Desktop.Grid.Export;

internal sealed partial class CsvImportOptionsWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static CsvImportOptionsWindow ForTest() => new(CsvImportOptions.Default);

    // 仅供测试/自检使用：产品代码不得调用。
    internal CsvImportOptions OptionsForTest => Build();

}
