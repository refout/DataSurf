using System.Diagnostics;
using DataSurf.Abstractions;
using DataSurf.Core.Connections;

namespace DataSurf.Desktop.SelfChecks.Connections;

/// <summary>
/// DSRC-SEC 无人值守自检（门控 DS_UI_DSRCSEC=1）。
/// 覆盖：凭据不落 connections.json 明文、直连成功/错密码失败回显、连接超时 bounded 失败；
/// SSH 隧道与代理需要显式目标环境变量（DS_SSH_HOST / DS_PROXY_HOST），本地缺目标时如实记 0 并打印 SKIP 原因，
/// 真实隧道跑通证据走 CI 的 SshProbe 与本批报告，不在此伪造通过。
/// </summary>
internal static class DsrcSecSelfCheck
{
    private const string ProbeName = "dsrcsec-probe";
    private const string SecretMarker = "dsrcsec-secret-9f3c";

    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var checkedCount = 0;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        for (var wait = 0; wait < 60 && DataSurf.Desktop.App.Host is null; wait++)
        {
            await Task.Delay(200);
        }

        flags["cred"] = CheckCredentialSerialization();
        checkedCount++;

        var (sslOk, sslDetail) = await CheckDirectAndWrongPasswordAsync();
        flags["ssl"] = sslOk ? 1 : 0;
        checkedCount++;
        Console.WriteLine("DSRCSEC_SSL=" + sslDetail);

        var (timeoutOk, timeoutDetail) = await CheckConnectTimeoutAsync();
        flags["timeout"] = timeoutOk ? 1 : 0;
        checkedCount++;
        Console.WriteLine("DSRCSEC_TIMEOUT=" + timeoutDetail);

        var (sshOk, sshDetail) = await CheckSshTunnelAsync();
        flags["ssh"] = sshOk ? 1 : 0;
        checkedCount++;
        Console.WriteLine("DSRCSEC_SSH=" + sshDetail);

        var (proxyOk, proxyDetail) = await CheckProxyAsync();
        flags["proxy"] = proxyOk ? 1 : 0;
        checkedCount++;
        Console.WriteLine("DSRCSEC_PROXY=" + proxyDetail);

        Console.WriteLine(
            "DSRCSEC ssh=" + flags["ssh"]
            + " ssl=" + flags["ssl"]
            + " proxy=" + flags["proxy"]
            + " cred=" + flags["cred"]
            + " timeout=" + flags["timeout"]
            + " checked=" + checkedCount);

        ConnectionStore.Default.Remove(ProbeName);
    }

    private static int CheckCredentialSerialization()
    {
        try
        {
            var existing = ConnectionStore.Default.Find(ProbeName);
            ConnectionStore.Default.Save(
                new SavedConnection(
                    existing?.Id ?? string.Empty,
                    ProbeName,
                    "postgres",
                    "Host=127.0.0.1;Database=dsrcsec;Username=u;Password=" + SecretMarker),
                databasePassword: null);

            var connectionsText = File.ReadAllText(
                Path.Combine(ConnectionStore.DefaultDirectory(), "connections.json"));
            var credentialsPath = Path.Combine(ConnectionStore.DefaultDirectory(), "credentials.json");
            var credentialsExists = File.Exists(credentialsPath);

            var leaked = connectionsText.Contains(SecretMarker, StringComparison.Ordinal);
            Console.WriteLine("DSRCSEC_CRED file_leak=" + (leaked ? 1 : 0) + " credentials=" + (credentialsExists ? 1 : 0));
            return !leaked && credentialsExists ? 1 : 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("DSRCSEC_CRED=FAIL:" + ex.Message);
            return 0;
        }
    }

    private static async Task<(bool Ok, string Detail)> CheckDirectAndWrongPasswordAsync()
    {
        if (DataSurf.Desktop.App.Host is null)
        {
            return (false, "NO_HOST");
        }

        var connectionString = Environment.GetEnvironmentVariable("DS_CONN");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return (false, "SKIP:DS_CONN 未设置，直连成功/失败回显不在本地伪造");
        }

        var provider = Environment.GetEnvironmentVariable("DS_PROVIDER") ?? "postgres";
        var success = await TryOpenAsync(new ConnectionProfile(provider, "dsrcsec-ok", connectionString));
        if (!success.Ok)
        {
            return (false, "直连失败：" + success.Detail);
        }

        var (sanitized, _) = ConnectionSecretSplitter.Split(provider, connectionString);
        var wrong = ConnectionSecretSplitter.Merge(provider, sanitized, "definitely-wrong-password-0000");
        var failure = await TryOpenAsync(new ConnectionProfile(provider, "dsrcsec-bad", wrong));
        if (failure.Ok)
        {
            return (false, "错密码居然连上了");
        }

        var leaksPassword = failure.Detail.Contains("definitely-wrong-password-0000", StringComparison.Ordinal);
        Console.WriteLine("DSRCSEC_AUTH_FAIL=" + failure.Detail + " leak=" + (leaksPassword ? 1 : 0));
        return (!leaksPassword, "成功=" + success.Detail + " 失败=" + failure.Detail);
    }

    private static async Task<(bool Ok, string Detail)> CheckConnectTimeoutAsync()
    {
        if (DataSurf.Desktop.App.Host is null)
        {
            return (false, "NO_HOST");
        }

        var profile = new ConnectionProfile(
            "postgres",
            "dsrcsec-timeout",
            "Host=127.0.0.1;Port=1;Username=u;Password=y;Database=test",
            ConnectTimeoutSeconds: 2);

        var stopwatch = Stopwatch.StartNew();
        var result = await TryOpenAsync(profile);
        stopwatch.Stop();

        var classified = !result.Ok && result.Kind is ProviderErrorKind.Unreachable or ProviderErrorKind.Timeout or ProviderErrorKind.Cancelled;
        var bounded = stopwatch.Elapsed < TimeSpan.FromSeconds(15);
        Console.WriteLine("DSRCSEC_TIMEOUT elapsed=" + stopwatch.Elapsed.TotalSeconds.ToString("0.0") + "s kind=" + result.Kind);
        return (classified && bounded, result.Detail);
    }

    private static async Task<(bool Ok, string Detail)> CheckSshTunnelAsync()
    {
        if (DataSurf.Desktop.App.Host is null)
        {
            return (false, "NO_HOST");
        }

        var sshHost = Environment.GetEnvironmentVariable("DS_SSH_HOST");
        if (string.IsNullOrWhiteSpace(sshHost))
        {
            return (false, "SKIP:DS_SSH_HOST 未设置，跳过实时隧道；SSH 本机/CI 证据见 dsrc-sec-report.md");
        }

        var tunnel = new SshTunnelOptions(
            sshHost,
            int.Parse(Environment.GetEnvironmentVariable("DS_SSH_PORT") ?? "22"),
            Environment.GetEnvironmentVariable("DS_SSH_USER"),
            Password: Environment.GetEnvironmentVariable("DS_SSH_PWD") ?? Environment.GetEnvironmentVariable("DS_SSH_PASSWORD"));
        var profile = new ConnectionProfile(
            Environment.GetEnvironmentVariable("DS_PROVIDER") ?? "postgres",
            "dsrcsec-ssh",
            Environment.GetEnvironmentVariable("DS_CONN") ?? "Host=127.0.0.1;Database=test",
            Tunnel: tunnel);

        var result = await TryOpenAsync(profile);
        return (result.Ok, result.Detail);
    }

    private static async Task<(bool Ok, string Detail)> CheckProxyAsync()
    {
        if (DataSurf.Desktop.App.Host is null)
        {
            return (false, "NO_HOST");
        }

        var proxyHost = Environment.GetEnvironmentVariable("DS_PROXY_HOST");
        if (string.IsNullOrWhiteSpace(proxyHost))
        {
            return (false, "SKIP:DS_PROXY_HOST 未设置，跳过实时代理；代理回环桩证据见 dsrc-sec-report.md");
        }

        var kind = Environment.GetEnvironmentVariable("DS_PROXY_KIND") == "http"
            ? ProxyKind.HttpConnect
            : ProxyKind.Socks5;
        var proxy = new ProxyOptions(
            kind,
            proxyHost,
            int.Parse(Environment.GetEnvironmentVariable("DS_PROXY_PORT") ?? "1080"),
            Environment.GetEnvironmentVariable("DS_PROXY_USER"),
            Environment.GetEnvironmentVariable("DS_PROXY_PASSWORD"));
        var profile = new ConnectionProfile(
            Environment.GetEnvironmentVariable("DS_PROVIDER") ?? "postgres",
            "dsrcsec-proxy",
            Environment.GetEnvironmentVariable("DS_CONN") ?? "Host=127.0.0.1;Database=test",
            Proxy: proxy);

        var result = await TryOpenAsync(profile);
        return (result.Ok, result.Detail);
    }

    private static async Task<(bool Ok, ProviderErrorKind Kind, string Detail)> TryOpenAsync(ConnectionProfile profile)
    {
        try
        {
            await using var session = await DataSurf.Desktop.App.Host!.OpenAsync(profile, CancellationToken.None);
            await session.PingAsync(CancellationToken.None);
            return (true, ProviderErrorKind.Unknown, session.Descriptor.DisplayName);
        }
        catch (ProviderException ex)
        {
            return (false, ex.Kind, ex.GetType().Name + ":" + ex.Message);
        }
        catch (Exception ex)
        {
            return (false, ProviderErrorKind.Unknown, ex.GetType().Name + ":" + ex.Message);
        }
    }
}
