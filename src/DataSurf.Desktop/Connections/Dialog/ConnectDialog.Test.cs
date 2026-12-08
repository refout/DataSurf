using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Connections.Dialog;
/// <summary>
/// 自检/调试钩子与结果提示：供无人值守自检切页、选库、展开传输组，以及失败信息回显。
/// </summary>
internal sealed partial class ConnectDialog : Window
{

    internal void SelectTabForDebug(int index) => _nav.Select(index);

    private ConnectionProfile? Fail(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
        return null;
    }


    /// <summary>自检用：切到隧道与 TLS 页。</summary>
    internal void ExpandTransport() => _nav.Select(2);

    /// <summary>自检用：把 SSH/SSL 开关都打开，检查字段排版。</summary>
    internal void EnableTransportGroups()
    {
        _nav.Select(2);
        _useSsh.IsChecked = true;
        _useSsl.IsChecked = true;
    }










    /// <summary>自检用：Options 启动脚本输入框。</summary>
    internal TextBox StartupScriptField => _startupScript;

    /// <summary>自检用：Options 内省范围下拉。</summary>
    internal ComboBox IntrospectionField => _introspection;

    /// <summary>自检用：Options 空闲断开下拉。</summary>
    internal ComboBox IdleDisconnectField => _idleDisconnect;

    /// <summary>自检用：SQLite 数据库文件输入框。</summary>
    internal TextBox FileField => _file;

    /// <summary>自检用：SSH 勾选框。</summary>
    internal CheckBox UseSshForTest => _useSsh;

    /// <summary>自检用：SSL 勾选框。</summary>
    internal CheckBox UseSslForTest => _useSsl;

    /// <summary>自检用：SSH 配置选择器过渡态备注框。</summary>
    internal TextBox SshConfigNoteForTest => _sshConfigNote;

    /// <summary>自检用：SSH 本地端口框。</summary>
    internal TextBox SshLocalPortForTest => _sshLocalPort;

    /// <summary>自检用：跳板机主机框。</summary>
    internal TextBox SshHostForTest => _sshHost;

    /// <summary>自检用：跳板机端口框。</summary>
    internal TextBox SshPortForTest => _sshPort;

    /// <summary>自检用：跳板机用户框。</summary>
    internal TextBox SshUserForTest => _sshUser;

    /// <summary>自检用：SSH 认证方式下拉。</summary>
    internal ComboBox SshAuthForTest => _sshAuth;

    /// <summary>自检用：跳板机口令框。</summary>
    internal TextBox SshPasswordForTest => _sshPassword;

    /// <summary>自检用：私钥文件框。</summary>
    internal TextBox SshKeyPathForTest => _sshKeyPath;

    /// <summary>自检用：私钥口令框。</summary>
    internal TextBox SshPassphraseForTest => _sshPassphrase;

    /// <summary>自检用：代理类型下拉。</summary>
    internal ComboBox ProxyKindForTest => _proxyKind;

    /// <summary>自检用：代理主机框。</summary>
    internal TextBox ProxyHostForTest => _proxyHost;

    /// <summary>自检用：代理端口框。</summary>
    internal TextBox ProxyPortForTest => _proxyPort;

    /// <summary>自检用：代理认证类型下拉。</summary>
    internal ComboBox ProxyAuthTypeForTest => _proxyAuthType;

    /// <summary>自检用：代理用户名框。</summary>
    internal TextBox ProxyUserForTest => _proxyUser;

    /// <summary>自检用：代理口令框。</summary>
    internal TextBox ProxyPasswordForTest => _proxyPassword;

    /// <summary>自检用：代理主机/端口行是否可用。</summary>
    internal bool ProxyHostRowEnabledForTest => _proxyHostRow.IsEnabled;

    /// <summary>自检用：代理用户名/密码行是否可用。</summary>
    internal bool ProxyCredentialsRowEnabledForTest => _proxyCredentialsRow.IsEnabled;

    /// <summary>自检用：SSL 从其他数据源复制链接。</summary>
    internal Button SslCopyFromForTest => _sslCopyFromLink;

    /// <summary>自检用：SSL 模式下拉。</summary>
    internal ComboBox SslModeBoxForTest => _sslModeBox;

    /// <summary>自检用：CA 证书文件框。</summary>
    internal TextBox CaCertFieldForTest => _caCertField;

    /// <summary>自检用：IDE 信任库勾选。</summary>
    internal CheckBox IdeStoreForTest => _ideStoreBox;

    /// <summary>自检用：Java 信任库勾选。</summary>
    internal CheckBox JavaStoreForTest => _javaStoreBox;

    /// <summary>自检用：System 信任库勾选。</summary>
    internal CheckBox SystemStoreForTest => _systemStoreBox;

    /// <summary>自检用：客户端证书文件框。</summary>
    internal TextBox ClientCertFieldForTest => _clientCertField;

    /// <summary>自检用：客户端密钥文件框。</summary>
    internal TextBox ClientKeyFieldForTest => _clientKeyField;

    /// <summary>自检用：客户端密钥口令框。</summary>
    internal TextBox PassphraseFieldForTest => _clientKeyPassphrase;

    /// <summary>自检用：SSH 设置面板是否可用。</summary>
    internal bool SshPanelEnabledForTest => _sshSettingsPanel.IsEnabled;

    /// <summary>自检用：SSL 面板是否可用。</summary>
    internal bool SslPanelEnabledForTest => _sslPanel.IsEnabled;

}
