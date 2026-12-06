using DataSurf.Abstractions;
using DataSurf.Core.Tunneling;

namespace DataSurf.Core.Tests;

public sealed class TunnelTargetTests
{
    [Fact]
    public void PostgresTargetComesFromConnectionString()
    {
        var (host, port) = TunnelTarget.Resolve(
            "postgres",
            "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe;Timeout=15");

        Assert.Equal("10.0.0.10", host);
        Assert.Equal(54321, port);
    }

    [Fact]
    public void PostgresRewriteKeepsOtherParameters()
    {
        var rewritten = TunnelTarget.Rewrite(
            "postgres",
            "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe;Timeout=15",
            50000);

        Assert.Contains("Host=127.0.0.1", rewritten, StringComparison.Ordinal);
        Assert.Contains("Port=50000", rewritten, StringComparison.Ordinal);
        Assert.Contains("Database=datasurf_probe", rewritten, StringComparison.Ordinal);
        Assert.Contains("Password=88888888", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("10.0.0.10", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("54321", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void RedisHostPortAndOptionsAreRewritten()
    {
        var (host, port) = TunnelTarget.Resolve("redis", "10.0.0.10:63791,password=secret");
        Assert.Equal("10.0.0.10", host);
        Assert.Equal(63791, port);

        var rewritten = TunnelTarget.Rewrite("redis", "10.0.0.10:63791,password=secret", 50123);
        Assert.Equal("127.0.0.1:50123,password=secret", rewritten);
    }

    [Fact]
    public void RedisWithoutPortUsesDefault()
    {
        var (host, port) = TunnelTarget.Resolve("redis", "10.0.0.10");
        Assert.Equal("10.0.0.10", host);
        Assert.Equal(6379, port);
    }

    [Fact]
    public void SqliteRejectsTunnel()
    {
        var error = Assert.Throws<ProviderException>(() => TunnelTarget.Resolve("sqlite", "Data Source=app.db"));
        Assert.Contains("不需要", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MySqlTargetAndRewrite()
    {
        var (host, port) = TunnelTarget.Resolve("mysql", "Server=10.0.0.10;Port=33306;User ID=root;Database=app");
        Assert.Equal("10.0.0.10", host);
        Assert.Equal(33306, port);

        var rewritten = TunnelTarget.Rewrite("mysql", "Server=10.0.0.10;Port=33306;User ID=root;Database=app", 50124);
        Assert.Contains("Server=127.0.0.1", rewritten, StringComparison.Ordinal);
        Assert.Contains("Port=50124", rewritten, StringComparison.Ordinal);
        Assert.Contains("Database=app", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("10.0.0.10", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void SqlServerCommaPortTargetAndRewrite()
    {
        var (host, port) = TunnelTarget.Resolve("sqlserver", "Server=10.0.0.10,31433;User ID=sa;Database=app");
        Assert.Equal("10.0.0.10", host);
        Assert.Equal(31433, port);

        var rewritten = TunnelTarget.Rewrite("sqlserver", "Server=10.0.0.10,31433;User ID=sa;Database=app", 50125);
        Assert.Contains("Server=127.0.0.1,50125", rewritten, StringComparison.Ordinal);
        Assert.Contains("Database=app", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("10.0.0.10", rewritten, StringComparison.Ordinal);
    }
}

public sealed class KnownHostsTests
{
    [Fact]
    public void UnknownHostNeedsConfirmationThenSticks()
    {
        var path = Path.Combine(Path.GetTempPath(), "datasurf-knownhosts-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var store = new KnownHosts(path);
            Assert.Null(store.Get("10.0.0.10", 22));

            var rejected = Assert.Throws<ProviderException>(() => store.Verify("10.0.0.10", 22, "SHA256:aaa", acceptUnknown: false));
            Assert.Contains("SHA256:aaa", rejected.Message, StringComparison.Ordinal);

            store.Verify("10.0.0.10", 22, "SHA256:aaa", acceptUnknown: true);
            Assert.Equal("SHA256:aaa", new KnownHosts(path).Get("10.0.0.10", 22));

            store.Verify("10.0.0.10", 22, "SHA256:aaa", acceptUnknown: false);
            Assert.Throws<ProviderException>(() => store.Verify("10.0.0.10", 22, "SHA256:bbb", acceptUnknown: false));

            Assert.True(store.Forget("10.0.0.10", 22));
            Assert.Null(new KnownHosts(path).Get("10.0.0.10", 22));
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void FingerprintIsOpenSshStyle()
    {
        var fingerprint = SshTunnel.Fingerprint(new byte[] { 1, 2, 3, 4 });
        Assert.StartsWith("SHA256:", fingerprint, StringComparison.Ordinal);
        Assert.Equal(fingerprint, SshTunnel.Fingerprint(new byte[] { 1, 2, 3, 4 }));
    }
}
