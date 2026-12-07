using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Windows;

internal sealed partial class CatalogWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static CatalogWindow ForTest(IDbSession session, Action<string> insert) =>
        new CatalogWindow(session, insert);

    // 仅供测试/自检使用：产品代码不得调用。
    internal string SummaryForTest => _status.Text ?? string.Empty;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int ShownForTest => _shown.Count;

}
