using Avalonia;
using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Desktop.Connections.Dialog;
using DataSurf.Desktop.Connections.Dialog.SshConfig;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// SSH/SSL 分页无头回归：勾选启用态联动、SSH 关闭清空、配置条目往返、代理分组联动（编辑器对话框内）、
/// SSL 模式兜底 VERIFY_CA、页内已证实控件的数量与顺序。取证口径见 docs/decompile/ssh-ssl.md。
/// </summary>
public sealed class ConnectDialogSshSslHeadlessTests
{
    private static ConnectDialog CreateDialog()
    {
        var providers = new[]
        {
            new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata),
        };
        return new ConnectDialog(providers, "postgres");
    }

    private static IEnumerable<Control> WalkControls(Control root)
    {
        yield return root;
        var children = root switch
        {
            Panel panel => panel.Children.OfType<Control>(),
            ContentControl content => content.Content is Control c ? new[] { c } : Array.Empty<Control>(),
            Decorator decorator => decorator.Child is Control c ? new[] { c } : Array.Empty<Control>(),
            _ => Array.Empty<Control>(),
        };
        foreach (var child in children)
        {
            foreach (var descendant in WalkControls(child))
            {
                yield return descendant;
            }
        }
    }

    [Fact]
    public async Task SslPanel_FollowsUseSslCheck_EnabledAndCopyLinkVisible()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();

                var initiallyDisabled = !dialog.SslPanelEnabledForTest;
                var initiallyLinkHidden = !dialog.SslCopyFromForTest.IsVisible;

                dialog.UseSslForTest.IsChecked = true;
                var enabledAfterCheck = dialog.SslPanelEnabledForTest;
                var linkVisibleAfterCheck = dialog.SslCopyFromForTest.IsVisible;

                dialog.UseSslForTest.IsChecked = false;
                var disabledAfterUncheck = !dialog.SslPanelEnabledForTest;
                var linkHiddenAfterUncheck = !dialog.SslCopyFromForTest.IsVisible;

                return new
                {
                    initiallyDisabled,
                    initiallyLinkHidden,
                    enabledAfterCheck,
                    linkVisibleAfterCheck,
                    disabledAfterUncheck,
                    linkHiddenAfterUncheck,
                };
            },
            CancellationToken.None);

        Assert.True(report.initiallyDisabled);
        Assert.True(report.initiallyLinkHidden);
        Assert.True(report.enabledAfterCheck);
        Assert.True(report.linkVisibleAfterCheck);
        Assert.True(report.disabledAfterUncheck);
        Assert.True(report.linkHiddenAfterUncheck);
    }

    [Fact]
    public async Task SshSettings_EnableOnCheck_DisabledAndClearedOnUncheck()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();

                dialog.UseSshForTest.IsChecked = true;
                var enabledAfterCheck = dialog.SshPanelEnabledForTest;
                dialog.SshLocalPortForTest.Text = "2222";
                dialog.AddSshConfigForTest(new SshConfigEntry(
                    SshConfigEntry.NewId(), "jump.example", 22, "root", Password: "pw"));

                dialog.UseSshForTest.IsChecked = false;
                var disabledAfterUncheck = !dialog.SshPanelEnabledForTest;
                var portCleared = string.IsNullOrEmpty(dialog.SshLocalPortForTest.Text);
                var selectionCleared = dialog.SelectedSshConfigForTest is null;
                // 条目保留在内存，仅取消选中（对标 disableAndClear 的 select(null)）。
                var entryKept = dialog.SshConfigsForTest.Count == 1;

                return new
                {
                    enabledAfterCheck,
                    disabledAfterUncheck,
                    portCleared,
                    selectionCleared,
                    entryKept,
                };
            },
            CancellationToken.None);

        Assert.True(report.enabledAfterCheck);
        Assert.True(report.disabledAfterUncheck);
        Assert.True(report.portCleared);
        Assert.True(report.selectionCleared);
        Assert.True(report.entryKept);
    }

    [Fact]
    public async Task ProxyType_DirectDisablesHostPortAuth_ProxyEnablesCredentials()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = new SshConfigDialog(null);

                // 直连：主机/端口/认证类型禁用；凭据行随认证类型一并禁用。
                var directHostDisabled = !dialog.ProxyHostRowForTest.IsEnabled;
                var directAuthDisabled = !dialog.ProxyAuthTypeForTest.IsEnabled;
                var directCredentialsDisabled = !dialog.ProxyCredentialsRowForTest.IsEnabled;

                // 切到 HTTP：主机/端口/认证类型启用；认证默认无授权，凭据行仍禁用。
                dialog.ProxyKindForTest.SelectedIndex = 1;
                var httpHostEnabled = dialog.ProxyHostRowForTest.IsEnabled;
                var httpAuthEnabled = dialog.ProxyAuthTypeForTest.IsEnabled;
                var httpCredentialsDisabled = !dialog.ProxyCredentialsRowForTest.IsEnabled;

                // 认证切到用户名+密码：凭据行启用。
                dialog.ProxyAuthTypeForTest.SelectedIndex = 1;
                var httpCredentialsEnabled = dialog.ProxyCredentialsRowForTest.IsEnabled;

                // 切回直连：主机/端口/凭据行再次禁用。
                dialog.ProxyKindForTest.SelectedIndex = 0;
                var backDirectHostDisabled = !dialog.ProxyHostRowForTest.IsEnabled;
                var backDirectCredentialsDisabled = !dialog.ProxyCredentialsRowForTest.IsEnabled;

                return new
                {
                    directHostDisabled,
                    directAuthDisabled,
                    directCredentialsDisabled,
                    httpHostEnabled,
                    httpAuthEnabled,
                    httpCredentialsDisabled,
                    httpCredentialsEnabled,
                    backDirectHostDisabled,
                    backDirectCredentialsDisabled,
                };
            },
            CancellationToken.None);

        Assert.True(report.directHostDisabled);
        Assert.True(report.directAuthDisabled);
        Assert.True(report.directCredentialsDisabled);
        Assert.True(report.httpHostEnabled);
        Assert.True(report.httpAuthEnabled);
        Assert.True(report.httpCredentialsDisabled);
        Assert.True(report.httpCredentialsEnabled);
        Assert.True(report.backDirectHostDisabled);
        Assert.True(report.backDirectCredentialsDisabled);
    }

    [Fact]
    public async Task ProxyAuth_NoAuthorizationDisablesCredentials_UserPasswordEnables()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = new SshConfigDialog(null);
                dialog.ProxyKindForTest.SelectedIndex = 1;

                var noAuthDisabled = !dialog.ProxyCredentialsRowForTest.IsEnabled;
                dialog.ProxyAuthTypeForTest.SelectedIndex = 1;
                var userPasswordEnabled = dialog.ProxyCredentialsRowForTest.IsEnabled;

                return new { noAuthDisabled, userPasswordEnabled };
            },
            CancellationToken.None);

        Assert.True(report.noAuthDisabled);
        Assert.True(report.userPasswordEnabled);
    }

    [Fact]
    public async Task TunnelAndProxy_FilledValues_ReadBackIntoModel()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                dialog.PrefillProbeForTest("db.example", "5432", "db", "user", "password");

                dialog.UseSshForTest.IsChecked = true;
                var first = new SshConfigEntry(
                    SshConfigEntry.NewId(),
                    "jump.example",
                    2222,
                    "root",
                    Password: "jump-pw",
                    Proxy: new ProxyOptions(ProxyKind.HttpConnect, "proxy.local", 8080, "pu", "pp"));
                var second = new SshConfigEntry(
                    SshConfigEntry.NewId(),
                    "second.example",
                    22,
                    "ops",
                    Password: "second-pw");
                dialog.AddSshConfigForTest(first);
                dialog.AddSshConfigForTest(second);

                // 下拉切到第二份：选中条目必须驱动 profile 里的隧道参数（覆盖「选中→构建 profile」一跳）。
                dialog.SshConfigBoxForTest.SelectedItem = second;
                var selected = dialog.SelectedSshConfigForTest;
                var profile = dialog.ProfileForTest();
                return new
                {
                    secondId = second.Id,
                    selectedId = selected?.Id,
                    tunnel = profile?.Tunnel,
                    proxy = profile?.Proxy,
                };
            },
            CancellationToken.None);

        Assert.NotNull(report.tunnel);
        Assert.Equal("second.example", report.tunnel!.Host);
        Assert.Equal(22, report.tunnel.Port);
        Assert.Equal("ops", report.tunnel.User);
        Assert.Equal("second-pw", report.tunnel.Password);
        Assert.Null(report.tunnel.PrivateKeyPath);
        Assert.Equal(report.secondId, report.selectedId);

        Assert.Null(report.proxy);
    }

    [Fact]
    public async Task Tunnel_KeyAuthRoundtrip_PrivateKeyPathReadBack()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                dialog.PrefillProbeForTest("db.example", "5432", "db", "user", "password");

                dialog.UseSshForTest.IsChecked = true;
                dialog.AddSshConfigForTest(new SshConfigEntry(
                    SshConfigEntry.NewId(),
                    "jump.example",
                    22,
                    "root",
                    UseKeyAuth: true,
                    PrivateKeyPath: "C:\\keys\\id_ed25519",
                    PrivateKeyPassphrase: "key-pass"));

                var profile = dialog.ProfileForTest();
                return new { tunnel = profile?.Tunnel };
            },
            CancellationToken.None);

        Assert.NotNull(report.tunnel);
        Assert.Equal("C:\\keys\\id_ed25519", report.tunnel!.PrivateKeyPath);
        Assert.Equal("key-pass", report.tunnel.PrivateKeyPassphrase);
        Assert.Null(report.tunnel.Password);
    }

    [Fact]
    public async Task Prefilled_TunnelAndTls_RestoredIntoControls()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                var profile = new ConnectionProfile(
                    "postgres",
                    "回填",
                    "Host=db.example;Database=app",
                    Tunnel: new SshTunnelOptions(
                        "jump.example",
                        2222,
                        "root",
                        PrivateKeyPath: "C:\\keys\\id_ed25519",
                        PrivateKeyPassphrase: "key-pass"),
                    Tls: new TlsOptions(
                        TlsMode.Require,
                        RootCertificate: "C:\\certs\\ca.pem",
                        ClientCertificate: "C:\\certs\\client.crt",
                        ClientKey: "C:\\certs\\client.key"));
                dialog.PrefillProfileForTest(profile);

                var rebuilt = dialog.ProfileForTest();
                return new
                {
                    tunnel = rebuilt?.Tunnel,
                    tls = rebuilt?.Tls,
                    sshChecked = dialog.UseSshForTest.IsChecked == true,
                    sslChecked = dialog.UseSslForTest.IsChecked == true,
                };
            },
            CancellationToken.None);

        Assert.True(report.sshChecked);
        Assert.True(report.sslChecked);
        Assert.NotNull(report.tunnel);
        Assert.Equal("jump.example", report.tunnel!.Host);
        Assert.Equal(2222, report.tunnel.Port);
        Assert.Equal("root", report.tunnel.User);
        Assert.Equal("C:\\keys\\id_ed25519", report.tunnel.PrivateKeyPath);
        Assert.Equal("key-pass", report.tunnel.PrivateKeyPassphrase);
        Assert.NotNull(report.tls);
        Assert.Equal(TlsMode.Require, report.tls!.Mode);
        Assert.Equal("C:\\certs\\ca.pem", report.tls.RootCertificate);
        Assert.Equal("C:\\certs\\client.crt", report.tls.ClientCertificate);
        Assert.Equal("C:\\certs\\client.key", report.tls.ClientKey);
    }

    [Fact]
    public async Task SslMode_Unselected_FallsBackToVerifyCA()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                dialog.PrefillProbeForTest("host", "5432", "db", "user", "password");
                dialog.UseSslForTest.IsChecked = true;
                dialog.SslModeBoxForTest.SelectedIndex = -1;

                var profile = dialog.ProfileForTest();
                return new { Mode = profile?.Tls?.Mode };
            },
            CancellationToken.None);

        Assert.Equal(TlsMode.VerifyCA, report.Mode);
    }

    [Fact]
    public async Task SecurityPage_EvidencedControls_PresentInOrder()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                dialog.ShowPageForTest(2);

                var page = dialog.PageHostForTest(2);
                var controls = WalkControls(page).ToArray();

                int IndexOf(Control control) => Array.FindIndex(controls, item => ReferenceEquals(item, control));

                var useSsh = IndexOf(dialog.UseSshForTest);
                var sshConfig = IndexOf(dialog.SshConfigBoxForTest);
                var sshPort = IndexOf(dialog.SshLocalPortForTest);
                var useSsl = IndexOf(dialog.UseSslForTest);
                var sslCopy = IndexOf(dialog.SslCopyFromForTest);
                var caCert = IndexOf(dialog.CaCertFieldForTest);
                var ideStore = IndexOf(dialog.IdeStoreForTest);
                var javaStore = IndexOf(dialog.JavaStoreForTest);
                var systemStore = IndexOf(dialog.SystemStoreForTest);
                var clientCert = IndexOf(dialog.ClientCertFieldForTest);
                var clientKey = IndexOf(dialog.ClientKeyFieldForTest);
                var passphrase = IndexOf(dialog.PassphraseFieldForTest);
                var sslMode = IndexOf(dialog.SslModeBoxForTest);

                var checkBoxes = controls.OfType<CheckBox>().Count();
                var comboBoxes = controls.OfType<ComboBox>().Count();
                var textBoxes = controls.OfType<TextBox>().Count();
                var buttons = controls.OfType<Button>().Where(control => control is not CheckBox).Count();

                return new
                {
                    useSsh,
                    sshConfig,
                    sshPort,
                    useSsl,
                    sslCopy,
                    caCert,
                    ideStore,
                    javaStore,
                    systemStore,
                    clientCert,
                    clientKey,
                    passphrase,
                    sslMode,
                    checkBoxes,
                    comboBoxes,
                    textBoxes,
                    buttons,
                };
            },
            CancellationToken.None);

        Assert.True(report.useSsh >= 0);
        Assert.True(report.sshConfig >= 0);
        Assert.True(report.sshPort >= 0);
        Assert.True(report.useSsl >= 0);
        Assert.True(report.sslCopy >= 0);
        Assert.True(report.caCert >= 0);
        Assert.True(report.ideStore >= 0);
        Assert.True(report.javaStore >= 0);
        Assert.True(report.systemStore >= 0);
        Assert.True(report.clientCert >= 0);
        Assert.True(report.clientKey >= 0);
        Assert.True(report.passphrase >= 0);
        Assert.True(report.sslMode >= 0);

        // SSH 区在 SSL 区之前；SSL 面板内按证据行序：CA → 信任库 → 客户端证书 → 客户端密钥 → 密钥口令 → 模式。
        Assert.True(report.useSsh < report.useSsl);
        Assert.True(report.caCert < report.ideStore);
        Assert.True(report.ideStore < report.javaStore);
        Assert.True(report.javaStore < report.systemStore);
        Assert.True(report.systemStore < report.clientCert);
        Assert.True(report.clientCert < report.clientKey);
        Assert.True(report.clientKey < report.passphrase);
        Assert.True(report.passphrase < report.sslMode);

        Assert.Equal(5, report.checkBoxes);
        Assert.Equal(3, report.comboBoxes);
        Assert.Equal(5, report.textBoxes);
    }

    [Fact]
    public async Task SshConfigDialog_480x560_BothAuthVariantsFitWithoutClip()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                double Measure(bool keyAuth)
                {
                    var dialog = new SshConfigDialog(null);
                    dialog.Width = 480;
                    dialog.Height = 560;
                    if (keyAuth)
                    {
                        dialog.AuthForTest.SelectedIndex = 1;
                    }

                    dialog.Measure(new Size(480, 560));
                    dialog.Arrange(new Rect(0, 0, 480, 560));
                    var panel = (StackPanel)dialog.Content!;
                    return panel.Children[^1].Bounds.Bottom;
                }

                return new { passwordBottom = Measure(false), keyBottom = Measure(true) };
            },
            CancellationToken.None);

        Assert.True(report.passwordBottom < 520, $"password bottom={report.passwordBottom}");
        Assert.True(report.keyBottom < 520, $"key bottom={report.keyBottom}");
    }

    [Fact]
    public async Task TlsTrustStoreAndPassphrase_ReadBackIntoModel()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                dialog.PrefillProbeForTest("db.example", "5432", "db", "user", "password");

                dialog.UseSslForTest.IsChecked = true;
                dialog.IdeStoreForTest.IsChecked = true;
                dialog.SystemStoreForTest.IsChecked = true;
                dialog.ClientKeyFieldForTest.Text = "C:\\certs\\client.key";
                dialog.PassphraseFieldForTest.Text = "tls-pass-777";

                var profile = dialog.ProfileForTest();
                return new
                {
                    tls = profile?.Tls,
                    trustStore = dialog.TrustStoreForTest,
                };
            },
            CancellationToken.None);

        Assert.NotNull(report.tls);
        Assert.Equal("ide,system", report.trustStore);
        Assert.Equal("ide,system", report.tls!.TrustStore);
        Assert.Equal("C:\\certs\\client.key", report.tls.ClientKey);
        Assert.Equal("tls-pass-777", report.tls.ClientKeyPassphrase);
    }

    [Fact]
    public async Task Prefilled_TlsTrustStoreAndPassphrase_RestoredIntoControls()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                var profile = new ConnectionProfile(
                    "postgres",
                    "回填",
                    "Host=db.example;Database=app",
                    Tls: new TlsOptions(
                        TlsMode.VerifyFull,
                        ClientKey: "C:\\certs\\client.key",
                        TrustStore: "ide,system",
                        ClientKeyPassphrase: "tls-pass-777"));
                dialog.PrefillProfileForTest(profile);

                var rebuilt = dialog.ProfileForTest();
                return new
                {
                    ide = dialog.IdeStoreForTest.IsChecked == true,
                    java = dialog.JavaStoreForTest.IsChecked == true,
                    system = dialog.SystemStoreForTest.IsChecked == true,
                    passphrase = dialog.PassphraseFieldForTest.Text,
                    tls = rebuilt?.Tls,
                };
            },
            CancellationToken.None);

        Assert.True(report.ide);
        Assert.False(report.java);
        Assert.True(report.system);
        Assert.Equal("tls-pass-777", report.passphrase);
        Assert.NotNull(report.tls);
        Assert.Equal("ide,system", report.tls!.TrustStore);
        Assert.Equal("tls-pass-777", report.tls.ClientKeyPassphrase);
    }

    [Fact]
    public async Task SslPanel_DisabledForSqlite_EnabledForPostgres()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var providers = new[]
                {
                    new ProviderDescriptor("postgres", "PostgreSQL", Capabilities.Metadata),
                    new ProviderDescriptor("sqlite", "SQLite", Capabilities.Metadata),
                };
                var dialog = new ConnectDialog(providers, "postgres");
                dialog.Show();

                var postgresEnabled = dialog.UseSslEnabledForTest;
                dialog.SelectProviderForTest("sqlite");
                var sqliteEnabled = dialog.UseSslEnabledForTest;
                var sqliteChecked = dialog.UseSslForTest.IsChecked == true;
                var sqlitePanelDisabled = !dialog.SslPanelEnabledForTest;

                dialog.SelectProviderForTest("postgres");
                var postgresEnabledAfterSwitch = dialog.UseSslEnabledForTest;

                return new
                {
                    postgresEnabled,
                    sqliteEnabled,
                    sqliteChecked,
                    sqlitePanelDisabled,
                    postgresEnabledAfterSwitch,
                };
            },
            CancellationToken.None);

        Assert.True(report.postgresEnabled);
        Assert.False(report.sqliteEnabled);
        Assert.False(report.sqliteChecked);
        Assert.True(report.sqlitePanelDisabled);
        Assert.True(report.postgresEnabledAfterSwitch);
    }

    [Fact]
    public async Task Cancel_DiscardsUnappliedTlsEdits()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();

                var closed = false;
                dialog.Closed += (_, _) => closed = true;

                dialog.UseSslForTest.IsChecked = true;
                dialog.IdeStoreForTest.IsChecked = true;
                dialog.PassphraseFieldForTest.Text = "不该落盘";
                dialog.RequestCancelForTest();

                return new { Closed = closed, DraftTls = dialog.SelectedDraftForTest!.Profile.Tls };
            },
            CancellationToken.None);

        Assert.True(report.Closed);
        Assert.Null(report.DraftTls);
    }
}
