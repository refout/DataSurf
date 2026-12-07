using Avalonia.Controls;

namespace DataSurf.Desktop.Schema.Windows;

internal sealed partial class SchemaPickerWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static SchemaPickerWindow ForTest(
        string connection,
        IReadOnlyList<string> all,
        IReadOnlyList<string> hidden) =>
        new(connection, all, hidden);

}
