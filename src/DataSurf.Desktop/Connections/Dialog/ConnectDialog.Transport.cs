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

        var trustStore = BuildTrustStore();
        var passphrase = Blank(_clientKeyPassphrase.Text) ? null : _clientKeyPassphrase.Text!.Trim();
        return new TlsOptions(
            mode,
            Blank(_caCertField.Text) ? null : _caCertField.Text!.Trim(),
            Blank(_clientCertField.Text) ? null : _clientCertField.Text!.Trim(),
            Blank(_clientKeyField.Text) ? null : _clientKeyField.Text!.Trim(),
            TrustStore: trustStore,
            ClientKeyPassphrase: passphrase);
    }

    /// <summary>信任库勾选组合编码为逗号分隔键串（ide/java/system）；全不选时返回 null。</summary>
    private string? BuildTrustStore()
    {
        var parts = new List<string>();
        if (_ideStoreBox.IsChecked == true)
        {
            parts.Add("ide");
        }

        if (_javaStoreBox.IsChecked == true)
        {
            parts.Add("java");
        }

        if (_systemStoreBox.IsChecked == true)
        {
            parts.Add("system");
        }

        return parts.Count == 0 ? null : string.Join(',', parts);
    }

    /// <summary>把信任库逗号串回填到三勾；无法识别的键忽略。</summary>
    private void FillTrustStore(string? trustStore)
    {
        var parts = (trustStore ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => part.ToLowerInvariant())
            .ToHashSet(StringComparer.Ordinal);
        _ideStoreBox.IsChecked = parts.Contains("ide");
        _javaStoreBox.IsChecked = parts.Contains("java");
        _systemStoreBox.IsChecked = parts.Contains("system");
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
            FillTrustStore(tls.TrustStore);
            _clientKeyPassphrase.Text = tls.ClientKeyPassphrase ?? string.Empty;
        }
    }
}
