using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Shell.Documents;

internal sealed partial class SessionsWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static SessionsWindow ForTest(IDbSession session, string connectionName) =>
        new(session, connectionName);

    // 仅供测试/自检使用：产品代码不得调用。
    internal string SummaryForTest => _summary.Text ?? string.Empty;

}
