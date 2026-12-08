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
                dialog.SshLocalPortForTest.Text = "2222";
                dialog.SshConfigBoxForTest.SelectedIndex = -1;

                dialog.UseSshForTest.IsChecked = false;
                var disabledAfterUncheck = !dialog.SshPanelEnabledForTest;
                var portCleared = string.IsNullOrEmpty(dialog.SshLocalPortForTest.Text);
                var configCleared = dialog.SshConfigBoxForTest.SelectedIndex == -1;

                return new
                {
                    enabledAfterCheck,
                    disabledAfterUncheck,
                    portCleared,
                    configCleared,
                };
            },
            CancellationToken.None);

        Assert.True(report.enabledAfterCheck);
        Assert.True(report.disabledAfterUncheck);
        Assert.True(report.portCleared);
        Assert.True(report.configCleared);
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
        Assert.Equal(5, report.buttons);
    }
}
