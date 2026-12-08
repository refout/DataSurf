using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>
/// 传输层配置读取与回填。本页只覆盖 SSL/TLS 部分（取证 docs/decompile/ssh-ssl.md §2、§4）；
/// SSH 隧道配置编辑器与代理分组在本批反编译范围内未取证，延后到对应扩展层落地。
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

    private void PrefillTransport(ConnectionProfile profile)
    {
        if (profile.Tls is not { } tls)
        {
            return;
        }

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
}
