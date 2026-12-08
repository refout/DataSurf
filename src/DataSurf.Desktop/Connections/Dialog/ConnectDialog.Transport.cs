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

    /// <summary>代理分组读取已并入配置条目；保留过渡说明：代理参数随 <see cref="SshConfigEntry.Proxy"/> 携带。</summary>

    private void PrefillTransport(ConnectionProfile profile)
    {
        if (profile.Tunnel is { } tunnel)
        {
            _useSsh.IsChecked = true;
            var entry = SshConfigEntry.FromProfile(profile);
            _sshConfigs.Add(entry);
            RefreshSshConfigBox(entry);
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
    }
}
