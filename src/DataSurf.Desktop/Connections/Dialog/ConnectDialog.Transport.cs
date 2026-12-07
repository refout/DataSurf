using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Connections.Dialog;
/// <summary>
/// 传输层配置：SSH 跳板机、TLS 证书与代理的读取及回填。
/// </summary>
internal sealed partial class ConnectDialog : Window
{

    /// <summary>代理只保留类型、地址与账号，口令走凭据库。</summary>
    private ProxyOptions? ReadProxy()
    {
        if (_useProxy.IsChecked != true)
        {
            return null;
        }

        if (Blank(_proxyHost.Text))
        {
            return null;
        }

        return new ProxyOptions(
            _proxyKind.SelectedIndex == 1 ? ProxyKind.HttpConnect : ProxyKind.Socks5,
            _proxyHost.Text!.Trim(),
            ParsePort(_proxyPort.Text, _proxyKind.SelectedIndex == 1 ? 8080 : 1080),
            Blank(_proxyUser.Text) ? null : _proxyUser.Text!.Trim(),
            Blank(_proxyPassword.Text) ? null : _proxyPassword.Text);
    }

    private TlsOptions? ReadTls()
    {
        if (_useTls.IsChecked != true)
        {
            return null;
        }

        return new TlsOptions(
            _tlsMode.SelectedIndex switch
            {
                0 => TlsMode.Prefer,
                1 => TlsMode.Require,
                _ => TlsMode.VerifyFull,
            },
            Blank(_rootCert.Text) ? null : _rootCert.Text!.Trim(),
            Blank(_clientCert.Text) ? null : _clientCert.Text!.Trim(),
            Blank(_clientKey.Text) ? null : _clientKey.Text!.Trim(),
            Blank(_trustStore.Text) ? null : _trustStore.Text!.Trim());
    }

    private void UpdateSshAuth()
    {
        var keyAuth = _sshAuth.SelectedIndex == 1;
        _sshPasswordRow.IsVisible = !keyAuth;
        _sshKeyRow.IsVisible = keyAuth;
    }

    private void PrefillTransport(ConnectionProfile profile)
    {
        if (profile.Tunnel is { } tunnel)
        {
            _useTunnel.IsChecked = true;
            _sshHost.Text = tunnel.Host;
            _sshPort.Text = tunnel.Port.ToString();
            _sshUser.Text = tunnel.User ?? string.Empty;
            var keyAuth = !string.IsNullOrWhiteSpace(tunnel.PrivateKeyPath);
            _sshAuth.SelectedIndex = keyAuth ? 1 : 0;
            _sshPassword.Text = tunnel.Password ?? string.Empty;
            _sshKeyPath.Text = tunnel.PrivateKeyPath ?? string.Empty;
            _sshPassphrase.Text = tunnel.PrivateKeyPassphrase ?? string.Empty;
            _sshMfa.IsChecked = tunnel.OneTimeCode is { Length: > 0 };
            _sshOtp.Text = tunnel.OneTimeCode ?? string.Empty;
        }

        if (profile.Tls is { } tls)
        {
            _useTls.IsChecked = true;
            _tlsMode.SelectedIndex = tls.Mode switch
            {
                TlsMode.Prefer => 0,
                TlsMode.Require => 1,
                _ => 2,
            };
            _rootCert.Text = tls.RootCertificate ?? string.Empty;
            _clientCert.Text = tls.ClientCertificate ?? string.Empty;
            _clientKey.Text = tls.ClientKey ?? string.Empty;
            _trustStore.Text = tls.TrustStore ?? string.Empty;
        }

        if (profile.Proxy is { Kind: not ProxyKind.None } proxy)
        {
            _useProxy.IsChecked = true;
            _proxyKind.SelectedIndex = proxy.Kind == ProxyKind.Socks5 ? 0 : 1;
            _proxyHost.Text = proxy.Host;
            _proxyPort.Text = proxy.Port.ToString();
            _proxyUser.Text = proxy.User ?? string.Empty;
            _proxyPassword.Text = proxy.Password ?? string.Empty;
        }
    }
}
