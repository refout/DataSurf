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
