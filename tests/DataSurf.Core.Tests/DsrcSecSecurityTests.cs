using DataSurf.Abstractions;
using DataSurf.Core.Connections;
using DataSurf.Core.Tunneling;

namespace DataSurf.Core.Tests;

/// <summary>
/// DSRC-SEC 安全加固回归：凭据不进 connections.json 明文、密钥拆分覆盖三种关系库、
/// TLS 档位持久化往返、SSH 隧道在取消令牌上立即中断而不留悬挂连接。
/// </summary>
public sealed class DsrcSecSecurityTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "datasurf-dsrcsec-" + Guid.NewGuid().ToString("N")[..8]);

    [Theory]
    [InlineData("postgres", "Host=db.local;Port=5432;Username=u;Password=s3cret-pg;Database=app")]
    [InlineData("mysql", "Server=db.local;Port=3306;User ID=u;Password=s3cret-my;Database=app")]
    [InlineData("sqlserver", "Server=db.local;User ID=sa;Password=s3cret-sql;Database=app;Encrypt=Optional")]
    public void Splitter_RemovesInlinePassword_AndMergesBack(string provider, string connectionString)
    {
        var (sanitized, secret) = ConnectionSecretSplitter.Split(provider, connectionString);

        Assert.NotNull(secret);
        Assert.DoesNotContain("Password=", sanitized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(secret, sanitized, StringComparison.Ordinal);

        var merged = ConnectionSecretSplitter.Merge(provider, sanitized, secret);
        Assert.Contains("Password=", merged, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(secret!, merged, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("postgres", "Host=db.local;Username=u;Password=s3cret-pg;Database=app")]
    [InlineData("mysql", "Server=db.local;User ID=u;Password=s3cret-my;Database=app")]
    [InlineData("sqlserver", "Server=db.local;User ID=sa;Password=s3cret-sql;Database=app")]
    public void SavedConnection_PlaintextPassword_IsNotInConnectionsFile(string provider, string connectionString)
    {
        var (_, secret) = ConnectionSecretSplitter.Split(provider, connectionString);
        var store = new ConnectionStore(_directory, new FakeSecretStore());
        store.Save(new SavedConnection("c-" + provider, "安全库-" + provider, provider, connectionString));

        var connectionsText = File.ReadAllText(Path.Combine(_directory, "connections.json"));
        Assert.DoesNotContain("Password=", connectionsText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(secret!, connectionsText, StringComparison.Ordinal);

        var credentialsPath = Path.Combine(_directory, "credentials.json");
        Assert.True(File.Exists(credentialsPath));
        var credentialsText = File.ReadAllText(credentialsPath);
        Assert.Contains("\"scheme\"", credentialsText, StringComparison.Ordinal);
        Assert.Contains("\"blob\"", credentialsText, StringComparison.Ordinal);
        Assert.DoesNotContain(secret!, credentialsText, StringComparison.Ordinal);
    }

    [Fact]
    public void TlsMode_DisableAndVerifyCA_RoundTripThroughStore()
    {
        var store = new ConnectionStore(_directory);
        store.Save(new SavedConnection(
            "c-tls",
            "tls-roundtrip",
            "postgres",
            "Host=db.local;Database=app",
            Tls: new TlsOptions(TlsMode.VerifyCA)));
        store.Save(new SavedConnection(
            "c-tls-off",
            "tls-disable",
            "mysql",
            "Server=db.local;Database=app",
            Tls: new TlsOptions(TlsMode.Disable)));

        var byName = store.List().ToDictionary(entry => entry.Name, StringComparer.Ordinal);
        Assert.Equal(TlsMode.VerifyCA, byName["tls-roundtrip"].Tls!.Mode);
        Assert.Equal(TlsMode.Disable, byName["tls-disable"].Tls!.Mode);
    }

    [Fact]
    public void SshKeyAuth_KeyPathAndPassphrase_RoundTripThroughSecretStore()
    {
        var store = new ConnectionStore(_directory, new FakeSecretStore());
        var tunnel = new SshTunnelOptions(
            "bastion.local",
            22,
            "jump",
            PrivateKeyPath: "C:\\keys\\id_ed25519",
            PrivateKeyPassphrase: "key-passphrase-777");
        store.Save(new SavedConnection(
            "c-ssh-key",
            "ssh-key-roundtrip",
            "postgres",
            "Host=db.local;Database=app",
            Tunnel: tunnel));

        // 私钥路径可进 connections.json；口令属凭据，只进凭据库，明文不得落连接文件。
        var connectionsText = File.ReadAllText(Path.Combine(_directory, "connections.json"));
        Assert.Contains("id_ed25519", connectionsText, StringComparison.Ordinal);
        Assert.DoesNotContain("key-passphrase-777", connectionsText, StringComparison.Ordinal);

        var profile = store.ToProfile("ssh-key-roundtrip");
        Assert.NotNull(profile.Tunnel);
        Assert.Equal("bastion.local", profile.Tunnel!.Host);
        Assert.Equal("C:\\keys\\id_ed25519", profile.Tunnel.PrivateKeyPath);
        Assert.Equal("key-passphrase-777", profile.Tunnel.PrivateKeyPassphrase);
    }

    [Fact]
    public void TlsCertificateFiles_RoundTripThroughStore()
    {
        var store = new ConnectionStore(_directory);
        store.Save(new SavedConnection(
            "c-tls-cert",
            "tls-cert",
            "postgres",
            "Host=db.local;Database=app",
            Tls: new TlsOptions(
                TlsMode.VerifyFull,
                RootCertificate: "C:\\certs\\ca.pem",
                ClientCertificate: "C:\\certs\\client.crt",
                ClientKey: "C:\\certs\\client.key")));

        var stored = Assert.Single(store.List());
        Assert.NotNull(stored.Tls);
        Assert.Equal(TlsMode.VerifyFull, stored.Tls!.Mode);
        Assert.Equal("C:\\certs\\ca.pem", stored.Tls.RootCertificate);
        Assert.Equal("C:\\certs\\client.crt", stored.Tls.ClientCertificate);
        Assert.Equal("C:\\certs\\client.key", stored.Tls.ClientKey);

        var profile = store.ToProfile("tls-cert");
        Assert.Equal("C:\\certs\\ca.pem", profile.Tls!.RootCertificate);
        Assert.Equal("C:\\certs\\client.crt", profile.Tls.ClientCertificate);
        Assert.Equal("C:\\certs\\client.key", profile.Tls.ClientKey);
    }

    [Fact]
    public void TlsClientKeyPassphrase_StoredInSecretStore_TrustStoreRoundTrip_NotInConnectionsJson()
    {
        var store = new ConnectionStore(_directory, new FakeSecretStore());
        store.Save(new SavedConnection(
            "c-tls-pass",
            "tls-pass",
            "postgres",
            "Host=db.local;Database=app",
            Tls: new TlsOptions(
                TlsMode.VerifyFull,
                RootCertificate: "C:\\certs\\ca.pem",
                ClientCertificate: "C:\\certs\\client.crt",
                ClientKey: "C:\\certs\\client.key",
                TrustStore: "ide,system",
                ClientKeyPassphrase: "tls-pass-999")));

        // 证书路径与信任库组合可进 connections.json；客户端密钥口令属凭据，只进凭据库，明文不落连接文件。
        var connectionsText = File.ReadAllText(Path.Combine(_directory, "connections.json"));
        Assert.Contains("client.key", connectionsText, StringComparison.Ordinal);
        Assert.Contains("ide,system", connectionsText, StringComparison.Ordinal);
        Assert.DoesNotContain("tls-pass-999", connectionsText, StringComparison.Ordinal);

        var credentialsPath = Path.Combine(_directory, "credentials.json");
        Assert.True(File.Exists(credentialsPath));
        var credentialsText = File.ReadAllText(credentialsPath);
        Assert.DoesNotContain("tls-pass-999", credentialsText, StringComparison.Ordinal);
        Assert.Contains("tlsKeyPass", credentialsText, StringComparison.Ordinal);

        var stored = Assert.Single(store.List());
        Assert.True(stored.HasSecret);

        var profile = store.ToProfile("tls-pass");
        Assert.NotNull(profile.Tls);
        Assert.Equal("tls-pass-999", profile.Tls!.ClientKeyPassphrase);
        Assert.Equal("ide,system", profile.Tls.TrustStore);
    }

    [Fact]
    public void TlsKeyPassphrase_RemovedOnConnectionDelete()
    {
        var store = new ConnectionStore(_directory, new FakeSecretStore());
        store.Save(new SavedConnection(
            "c-tls-del",
            "tls-del",
            "mysql",
            "Server=db.local;Database=app",
            Tls: new TlsOptions(TlsMode.Require, ClientKey: "C:\\certs\\client.key", ClientKeyPassphrase: "tls-pass-42")));

        Assert.True(store.Remove("tls-del"));

        var credentialsText = File.ReadAllText(Path.Combine(_directory, "credentials.json"));
        Assert.DoesNotContain("c-tls-del:tlsKeyPass", credentialsText, StringComparison.Ordinal);
        Assert.DoesNotContain("tls-pass-42", credentialsText, StringComparison.Ordinal);
    }

    [Fact]
    public void SshKeyPass_RemovedOnConnectionDelete()
    {
        var store = new ConnectionStore(_directory, new FakeSecretStore());
        var tunnel = new SshTunnelOptions(
            "bastion.local",
            22,
            "jump",
            PrivateKeyPath: "C:\\keys\\id_ed25519",
            PrivateKeyPassphrase: "key-pass-delete");
        store.Save(new SavedConnection(
            "c-ssh-del",
            "ssh-del",
            "postgres",
            "Host=db.local;Database=app",
            Tunnel: tunnel));

        var credentialsPath = Path.Combine(_directory, "credentials.json");
        var before = File.ReadAllText(credentialsPath);
        Assert.Contains("c-ssh-del:sshKeyPass", before, StringComparison.Ordinal);

        Assert.True(store.Remove("ssh-del"));

        var after = File.ReadAllText(credentialsPath);
        Assert.DoesNotContain("c-ssh-del:sshKeyPass", after, StringComparison.Ordinal);
        Assert.DoesNotContain("key-pass-delete", after, StringComparison.Ordinal);
    }

    [Fact]
    public void SshKeyPass_MarksSavedAndListedHasSecret()
    {
        var store = new ConnectionStore(_directory, new FakeSecretStore());
        var tunnel = new SshTunnelOptions(
            "bastion.local",
            22,
            "jump",
            PrivateKeyPassphrase: "key-pass-only");
        var saved = store.Save(new SavedConnection(
            "c-ssh-secret",
            "ssh-secret",
            "postgres",
            "Host=db.local;Database=app",
            Tunnel: tunnel));

        // 仅持有私钥口令（无数据库/SSH/代理/TLS 口令）：保存返回值与列表重算都应标记持有凭据。
        Assert.True(saved.HasSecret);

        var listed = Assert.Single(store.List());
        Assert.True(listed.HasSecret);
    }

    [Fact]
    public async Task SshTunnel_AlreadyCancelledToken_ThrowsCancelled_DoesNotOpenSocket()
    {
        var options = new SshTunnelOptions("127.0.0.1", 22, "u", Password: "x");
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        var error = await Assert.ThrowsAsync<ProviderException>(() =>
            SshTunnel.OpenAsync(options, "127.0.0.1", 5432, new KnownHosts(Path.Combine(_directory, "hosts.json")), cancellationToken: cancelled.Token));

        Assert.Equal(ProviderErrorKind.Cancelled, error.Kind);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
