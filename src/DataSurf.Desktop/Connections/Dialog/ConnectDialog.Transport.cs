using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>
/// 传输层配置读取与回填：SSH 隧道、SSL/TLS、代理分组。
/// 取证口径见 docs/decompile/ssh-ssl.md §2、§4 与 docs/decompile/copy-and-icons.md §3。
/// </summary>
internal sealed partial class ConnectDialog : Window
{
    private TlsOptions? ReadTls()
    {
        if (_useSsl.IsChecked != true)
        {
            return null;
        }

        // §4（DataSourceSshSslPanel.java:357）：未选模式时回退 SslMode.VERIFY_CA。
        var mode = _sslModeBox.SelectedIndex switch
        {
            0 => TlsMode.Require,
            2 => TlsMode.VerifyFull,
            _ => TlsMode.VerifyCA,
        };

        return new TlsOptions(
            mode,
            Blank(_caCertField.Text) ? null : _caCertField.Text!.Trim(),
            Blank(_clientCertField.Text) ? null : _clientCertField.Text!.Trim(),
            Blank(_clientKeyField.Text) ? null : _clientKeyField.Text!.Trim(),
            TrustStore: null);
    }

    /// <summary>代理分组读取；类型为直连（NO_PROXY）时不挂代理。</summary>
    private ProxyOptions? ReadProxy()
    {
        if (_proxyKind.SelectedIndex == 0)
        {
            return null;
        }

        var kind = _proxyKind.SelectedIndex == 2 ? ProxyKind.Socks5 : ProxyKind.HttpConnect;
        var authUser = _proxyAuthType.SelectedIndex == 1 && !Blank(_proxyUser.Text) ? _proxyUser.Text!.Trim() : null;
        var authPassword = authUser is not null && !Blank(_proxyPassword.Text) ? _proxyPassword.Text : null;
        return new ProxyOptions(
            kind,
            Blank(_proxyHost.Text) ? string.Empty : _proxyHost.Text!.Trim(),
            ParsePort(_proxyPort.Text, 1080),
            authUser,
            authPassword);
    }

    private void PrefillTransport(ConnectionProfile profile)
    {
        if (profile.Tunnel is { } tunnel)
        {
            _useSsh.IsChecked = true;
            _sshHost.Text = tunnel.Host;
            _sshPort.Text = tunnel.Port.ToString();
            _sshUser.Text = tunnel.User ?? string.Empty;
            var keyAuth = !string.IsNullOrWhiteSpace(tunnel.PrivateKeyPath);
            _sshAuth.SelectedIndex = keyAuth ? 1 : 0;
            _sshPassword.Text = tunnel.Password ?? string.Empty;
            _sshKeyPath.Text = tunnel.PrivateKeyPath ?? string.Empty;
            _sshPassphrase.Text = tunnel.PrivateKeyPassphrase ?? string.Empty;
            UpdateSshAuth();
        }

        if (profile.Tls is { } tls)
        {
            _useSsl.IsChecked = true;
            _sslModeBox.SelectedIndex = tls.Mode switch
            {
                TlsMode.Require => 0,
                TlsMode.VerifyFull => 2,
                _ => 1,
            };
            _caCertField.Text = tls.RootCertificate ?? string.Empty;
            _clientCertField.Text = tls.ClientCertificate ?? string.Empty;
            _clientKeyField.Text = tls.ClientKey ?? string.Empty;
        }

        if (profile.Proxy is { } proxy)
        {
            _proxyKind.SelectedIndex = proxy.Kind switch
            {
                ProxyKind.Socks5 => 2,
                ProxyKind.None => 0,
                _ => 1,
            };
            _proxyHost.Text = proxy.Host;
            _proxyPort.Text = proxy.Port.ToString();
            _proxyUser.Text = proxy.User ?? string.Empty;
            _proxyPassword.Text = proxy.Password ?? string.Empty;
            _proxyAuthType.SelectedIndex = string.IsNullOrWhiteSpace(proxy.User) ? 0 : 1;
            UpdateProxyPanel();
        }
    }
}
