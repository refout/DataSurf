using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Tunneling;
using DataSurf.Providers.MySql;
using DataSurf.Providers.Postgres;
using DataSurf.Providers.Sqlite;
using DataSurf.Providers.SqlServer;

namespace DsrcSecProbe;

/// <summary>
/// DSRC-SEC 本机证据探针：按环境变量组装 SSH 隧道 / 代理 / TLS 选项，走真实 SessionHost 链路
/// 打开会话、ping 并执行 select 1。成功打印 PASS，失败打印 FAIL + 异常类型与原文，退出码区分。
/// </summary>
internal static class Program
{
    private static async Task Main()
    {
        var provider = Env("DS_PROVIDER", "postgres")!;
        var connectionString = Env("DS_CONN") ?? throw new InvalidOperationException("DS_CONN 未设置");

        var profile = new ConnectionProfile(
            provider,
            "dsrcsec-probe",
            connectionString,
            Tunnel: BuildTunnel(),
            Proxy: BuildProxy(),
            Tls: BuildTls(),
            ConnectTimeoutSeconds: 10);

        var factories = new IProviderFactory[]
        {
            new PostgresProviderFactory(),
            new MySqlProviderFactory(),
            new SqlServerProviderFactory(),
            new SqliteProviderFactory(),
        };

        var knownHosts = new KnownHosts(Path.Combine(Path.GetTempPath(), "dsrcsec-known-hosts.json"));
        await using var host = new SessionHost(factories, knownHosts);

        try
        {
            await using var session = await host.OpenAsync(profile, CancellationToken.None);
            await session.PingAsync(CancellationToken.None);

            var pipeline = new ExecutionPipeline();
            var outcome = await pipeline.RunAsync(session, "select 1 as one", CancellationToken.None);
            var value = outcome.Result.Rows.Count > 0 ? outcome.Result.Rows[0][0] : null;

            Console.WriteLine("PASS provider=" + session.Descriptor.Id + " value=" + value);
            Environment.Exit(0);
        }
        catch (Exception ex)
        {
            Console.WriteLine("FAIL " + ex.GetType().Name + ": " + ex.Message);
            Environment.Exit(1);
        }
    }

    private static SshTunnelOptions? BuildTunnel()
    {
        var host = Env("SSH_HOST");
        if (string.IsNullOrWhiteSpace(host))
        {
            return null;
        }

        return new SshTunnelOptions(
            host,
            int.Parse(Env("SSH_PORT", "22")!),
            Env("SSH_USER"),
            Password: Env("SSH_PASSWORD"),
            PrivateKeyPath: Env("SSH_KEY_PATH"),
            PrivateKeyPassphrase: Env("SSH_KEY_PASSPHRASE"),
            AcceptUnknownHostKey: Env("SSH_ACCEPT_UNKNOWN", "1") == "1");
    }

    private static ProxyOptions? BuildProxy()
    {
        var host = Env("PROXY_HOST");
        if (string.IsNullOrWhiteSpace(host))
        {
            return null;
        }

        var kind = Env("PROXY_KIND", "socks5") == "http" ? ProxyKind.HttpConnect : ProxyKind.Socks5;
        return new ProxyOptions(
            kind,
            host,
            int.Parse(Env("PROXY_PORT", "1080")!),
            Env("PROXY_USER"),
            Env("PROXY_PASSWORD"));
    }

    private static TlsOptions? BuildTls()
    {
        var modeText = Env("TLS_MODE");
        if (string.IsNullOrWhiteSpace(modeText))
        {
            return null;
        }

        var mode = modeText switch
        {
            "disable" => TlsMode.Disable,
            "require" => TlsMode.Require,
            "verify-ca" => TlsMode.VerifyCA,
            "verify-full" => TlsMode.VerifyFull,
            _ => TlsMode.Prefer,
        };

        return new TlsOptions(mode, RootCertificate: Env("TLS_ROOT_CERT"));
    }

    private static string? Env(string name, string? fallback = null) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : fallback;
}
