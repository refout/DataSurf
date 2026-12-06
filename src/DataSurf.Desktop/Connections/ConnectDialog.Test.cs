using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Connections;
/// <summary>
/// 自检/调试钩子与结果提示：供无人值守自检切页、选库、展开传输组，以及失败信息回显。
/// </summary>
internal sealed partial class ConnectDialog : Window
{

    internal void SelectTabForDebug(int index) => _nav.Select(index);

    internal void SelectDatabaseForDebug(string database) => _databaseChoice!.SelectedItem = database;

    private ConnectionProfile? Fail(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
        return null;
    }

    /// <summary>自检用：切到指定分类页。</summary>
    internal void ShowPageForTest(int index) => _nav.Select(Math.Clamp(index, 0, _pages.Length - 1));

    /// <summary>自检用：切到隧道与 TLS 页。</summary>
    internal void ExpandTransport() => _nav.Select(2);

    /// <summary>自检用：把三组开关都打开，检查字段排版。</summary>
    internal void EnableTransportGroups()
    {
        _nav.Select(2);
        _useTunnel.IsChecked = true;
        _useTls.IsChecked = true;
        _useProxy.IsChecked = true;
    }

    /// <summary>自检用：跑一次测试连接，回传结果供日志断言，并把结果刷到结果区。</summary>
    internal async Task<TestConnectionResult> RunTestConnectionForTestAsync()
    {
        var result = await TestConnectionAsync();
        RenderTestResult(result);
        return result;
    }

    /// <summary>自检用：把探针连接信息填进服务器组字段。</summary>
    internal void PrefillProbeForTest(string host, string port, string database, string user, string password)
    {
        _host.Text = host;
        _port.Text = port;
        _database.Text = database;
        _user.Text = user;
        _password.Text = password;
    }

    /// <summary>自检用：给探针草稿一个不与本机已保存连接重名的名字。</summary>
    internal void RenameForTest(string name) => _name.Text = name;
}
