using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Desktop.Connections.Dialog;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// SSH/SSL 分页无头回归：勾选启用态联动、SSH 关闭清空、SSL 模式兜底 VERIFY_CA、
/// 页内已证实控件的数量与顺序。取证口径见 docs/decompile/ssh-ssl.md。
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
                var configNoteDisabled = !dialog.SshConfigNoteForTest.IsEnabled;
                var configNoteText = dialog.SshConfigNoteForTest.Text;
                dialog.SshLocalPortForTest.Text = "2222";
                dialog.SshHostForTest.Text = "jump.example";
                dialog.SshPortForTest.Text = "22";
                dialog.SshUserForTest.Text = "root";
                dialog.SshPasswordForTest.Text = "pw";
                dialog.ProxyKindForTest.SelectedIndex = 1;
                dialog.ProxyHostForTest.Text = "proxy.local";
                dialog.ProxyPortForTest.Text = "8080";
                dialog.ProxyUserForTest.Text = "pu";
                dialog.ProxyPasswordForTest.Text = "pp";

                dialog.UseSshForTest.IsChecked = false;
                var disabledAfterUncheck = !dialog.SshPanelEnabledForTest;
                var portCleared = string.IsNullOrEmpty(dialog.SshLocalPortForTest.Text);
                var configNoteStillDisabled = !dialog.SshConfigNoteForTest.IsEnabled;
                var configNoteStillNonEmpty = !string.IsNullOrEmpty(dialog.SshConfigNoteForTest.Text);
                var tunnelCleared = string.IsNullOrEmpty(dialog.SshHostForTest.Text)
                    && string.IsNullOrEmpty(dialog.SshUserForTest.Text)
                    && string.IsNullOrEmpty(dialog.SshPasswordForTest.Text);
                var proxyCleared = dialog.ProxyKindForTest.SelectedIndex == 0
                    && string.IsNullOrEmpty(dialog.ProxyHostForTest.Text)
                    && string.IsNullOrEmpty(dialog.ProxyUserForTest.Text)
                    && string.IsNullOrEmpty(dialog.ProxyPasswordForTest.Text);

                return new
                {
                    enabledAfterCheck,
                    disabledAfterUncheck,
                    portCleared,
                    configNoteDisabled,
                    configNoteText,
                    configNoteStillDisabled,
                    configNoteStillNonEmpty,
                    tunnelCleared,
                    proxyCleared,
                };
            },
            CancellationToken.None);

        Assert.True(report.enabledAfterCheck);
        Assert.True(report.disabledAfterUncheck);
        Assert.True(report.portCleared);
        Assert.True(report.configNoteDisabled);
        Assert.False(string.IsNullOrEmpty(report.configNoteText));
        Assert.True(report.configNoteStillDisabled);
        Assert.True(report.configNoteStillNonEmpty);
        Assert.True(report.tunnelCleared);
        Assert.True(report.proxyCleared);
    }

    [Fact]
    public async Task ProxyType_DirectDisablesHostPortAuth_ProxyEnablesCredentials()
    {
        var session = HeadlessFixture.Session;
        var report = await session.Dispatch(
            () =>
            {
                var dialog = CreateDialog();
                dialog.Show();
                dialog.UseSshForTest.IsChecked = true;

                // 直连：主机/端口/认证类型禁用；凭据行随认证类型一并禁用。
                var directHostDisabled = !dialog.ProxyHostRowEnabledForTest;
                var directAuthDisabled = !dialog.ProxyAuthTypeForTest.IsEnabled;
                var directCredentialsDisabled = !dialog.ProxyCredentialsRowEnabledForTest;

                // 切到 HTTP：主机/端口/认证类型启用；认证默认无授权，凭据行仍禁用。
                dialog.ProxyKindForTest.SelectedIndex = 1;
                var httpHostEnabled = dialog.ProxyHostRowEnabledForTest;
                var httpAuthEnabled = dialog.ProxyAuthTypeForTest.IsEnabled;
                var httpCredentialsDisabled = !dialog.ProxyCredentialsRowEnabledForTest;

                // 认证切到用户名+密码：凭据行启用。
                dialog.ProxyAuthTypeForTest.SelectedIndex = 1;
                var httpCredentialsEnabled = dialog.ProxyCredentialsRowEnabledForTest;

                // 切回直连：主机/端口/凭据行再次禁用。
                dialog.ProxyKindForTest.SelectedIndex = 0;
                var backDirectHostDisabled = !dialog.ProxyHostRowEnabledForTest;
                var backDirectCredentialsDisabled = !dialog.ProxyCredentialsRowEnabledForTest;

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
                var dialog = CreateDialog();
                dialog.Show();
                dialog.UseSshForTest.IsChecked = true;
                dialog.ProxyKindForTest.SelectedIndex = 1;

                var noAuthDisabled = !dialog.ProxyCredentialsRowEnabledForTest;
                dialog.ProxyAuthTypeForTest.SelectedIndex = 1;
                var userPasswordEnabled = dialog.ProxyCredentialsRowEnabledForTest;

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
                dialog.SshHostForTest.Text = "jump.example";
                dialog.SshPortForTest.Text = "2222";
                dialog.SshUserForTest.Text = "root";
                dialog.SshAuthForTest.SelectedIndex = 0;
                dialog.SshPasswordForTest.Text = "jump-pw";

                dialog.ProxyKindForTest.SelectedIndex = 1;
                dialog.ProxyHostForTest.Text = "proxy.local";
                dialog.ProxyPortForTest.Text = "8080";
                dialog.ProxyAuthTypeForTest.SelectedIndex = 1;
                dialog.ProxyUserForTest.Text = "pu";
                dialog.ProxyPasswordForTest.Text = "pp";

                var profile = dialog.ProfileForTest();
                return new
                {
                    tunnel = profile?.Tunnel,
                    proxy = profile?.Proxy,
                };
            },
            CancellationToken.None);

        Assert.NotNull(report.tunnel);
        Assert.Equal("jump.example", report.tunnel!.Host);
        Assert.Equal(2222, report.tunnel.Port);
        Assert.Equal("root", report.tunnel.User);
        Assert.Equal("jump-pw", report.tunnel.Password);
        Assert.Null(report.tunnel.PrivateKeyPath);

        Assert.NotNull(report.proxy);
        Assert.Equal(ProxyKind.HttpConnect, report.proxy!.Kind);
        Assert.Equal("proxy.local", report.proxy.Host);
        Assert.Equal(8080, report.proxy.Port);
        Assert.Equal("pu", report.proxy.User);
        Assert.Equal("pp", report.proxy.Password);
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
                dialog.SshHostForTest.Text = "jump.example";
                dialog.SshUserForTest.Text = "root";
                dialog.SshAuthForTest.SelectedIndex = 1;
                dialog.SshKeyPathForTest.Text = "C:\\keys\\id_ed25519";
                dialog.SshPassphraseForTest.Text = "key-pass";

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
                var sshConfig = IndexOf(dialog.SshConfigNoteForTest);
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
        Assert.Equal(5, report.comboBoxes);
        Assert.Equal(16, report.textBoxes);
        Assert.Equal(6, report.buttons);
    }
}
