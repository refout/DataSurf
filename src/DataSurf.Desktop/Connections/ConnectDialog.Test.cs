using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Connections;
/// <summary>
/// 自检/调试钩子与结果提示：供无人值守自检切页、选库、展开传输组，以及失败信息回显。
/// </summary>
internal sealed partial class ConnectDialog : Window
{

    internal void SelectTabForDebug(int index) => _nav.SelectedIndex = index;

    internal void SelectDatabaseForDebug(string database) => _databaseChoice!.SelectedItem = database;

    private ConnectionProfile? Fail(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
        return null;
    }

    /// <summary>自检用：切到指定分类页。</summary>
    internal void ShowPageForTest(int index) => _nav.SelectedIndex = Math.Clamp(index, 0, _pages.Length - 1);

    /// <summary>自检用：切到隧道与 TLS 页。</summary>
    internal void ExpandTransport() => _nav.SelectedIndex = 2;

    /// <summary>自检用：把三组开关都打开，检查字段排版。</summary>
    internal void EnableTransportGroups()
    {
        _nav.SelectedIndex = 2;
        _useTunnel.IsChecked = true;
        _useTls.IsChecked = true;
        _useProxy.IsChecked = true;
    }
}
