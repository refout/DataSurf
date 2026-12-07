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



    /// <summary>自检用：SSH 分组是否展开。</summary>
    internal bool SshFieldsVisible => _sshFields.IsVisible;

    /// <summary>自检用：TLS 分组是否展开。</summary>
    internal bool TlsFieldsVisible => _tlsFields.IsVisible;

    /// <summary>自检用：代理分组是否展开。</summary>
    internal bool ProxyFieldsVisible => _proxyFields.IsVisible;

}
