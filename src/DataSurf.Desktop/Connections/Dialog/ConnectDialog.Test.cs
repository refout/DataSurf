using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Connections.Dialog;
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

    /// <summary>自检用：分页数量。</summary>
    internal int PageCountForTest => _pages.Length;

    /// <summary>自检用：取指定分页宿主。</summary>
    internal ScrollViewer PageHostForTest(int index) => _pages[Math.Clamp(index, 0, _pages.Length - 1)];

    /// <summary>自检用：General 底部驱动只读行文案。</summary>
    internal string? DriverRowTextForTest => _driverRow.Text;

    /// <summary>自检用：按当前草稿构造连接配置（不校验落盘）。</summary>
    internal ConnectionProfile? ProfileForTest() => BuildProfile();

    /// <summary>自检用：Advanced 属性表当前键值。</summary>
    internal IReadOnlyDictionary<string, string> PropertiesForTest() => ReadProperties();

    /// <summary>自检用：往属性表加一行。</summary>
    internal void AddPropertyRowForTest(string key, string value) => AddPropertyRow(key, value);

    /// <summary>自检用：Options 启动脚本输入框。</summary>
    internal TextBox StartupScriptField => _startupScript;

    /// <summary>自检用：Options 内省范围下拉。</summary>
    internal ComboBox IntrospectionField => _introspection;

    /// <summary>自检用：Options 空闲断开下拉。</summary>
    internal ComboBox IdleDisconnectField => _idleDisconnect;

    /// <summary>自检用：SSH/SSL 信任库输入框。</summary>
    internal TextBox TrustStoreField => _trustStore;

    /// <summary>自检用：SQLite 数据库文件输入框。</summary>
    internal TextBox FileField => _file;

    /// <summary>自检用：读取 VM options 文本。</summary>
    internal string? VmOptionsForTest => _vmOptions.Text;

    /// <summary>自检用：按 id 选 provider。</summary>
    internal void SelectProviderForTest(string providerId)
    {
        for (var i = 0; i < _providers.Count; i++)
        {
            if (_providers[i].Id.Equals(providerId, StringComparison.OrdinalIgnoreCase))
            {
                _providerBox.SelectedIndex = i;
                return;
            }
        }
    }

    /// <summary>自检用：SSH 分组是否展开。</summary>
    internal bool SshFieldsVisible => _sshFields.IsVisible;

    /// <summary>自检用：TLS 分组是否展开。</summary>
    internal bool TlsFieldsVisible => _tlsFields.IsVisible;

    /// <summary>自检用：代理分组是否展开。</summary>
    internal bool ProxyFieldsVisible => _proxyFields.IsVisible;

    /// <summary>自检用：收起 SSH/TLS/代理分组，避免测试连接被隧道校验拦截。</summary>
    internal void CollapseTransportForTest()
    {
        _useTunnel.IsChecked = false;
        _useTls.IsChecked = false;
        _useProxy.IsChecked = false;
    }
}
