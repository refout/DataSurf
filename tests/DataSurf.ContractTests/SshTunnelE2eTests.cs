using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using DataSurf.Abstractions;
using DataSurf.Core.Tunneling;
using DataSurf.Providers.Postgres;

namespace DataSurf.ContractTests;

/// <summary>
/// SSH 跳板机真连集成验证。跳板机账号口令与探针库连接串只从环境变量读取，仓库内不出现任何口令；
/// 主机指纹走既有 <see cref="KnownHosts"/> 校验链路，不关闭校验，也不自动信任未知主机。
/// 环境变量缺失时用例直接返回，与 DS_PG_PROBE、DS_MYSQL_CONN 的既有门控惯例一致，CI 不依赖网络。
/// </summary>
public sealed class SshTunnelE2eTests
{
    /// <summary>跳板机 ed25519 公钥的 SHA256 指纹；指纹不是凭据，允许随测试入库。</summary>
    private const string ExpectedJumpHostFingerprint = "SHA256:6ef+MQcdEMDesUPl0EaiEssgJUYQR8pCSmXdD8Vq1RY";

    /// <summary>探针库中用于行数核对的表名。</summary>
    private const string ProbeTableName = "demo_customer";

    private static string? SshHost => Environment.GetEnvironmentVariable("DS_SSH_HOST");

    private static string? SshUser => Environment.GetEnvironmentVariable("DS_SSH_USER");

    private static string? SshPassword =>
        Environment.GetEnvironmentVariable("DS_SSH_PWD")
        ?? Environment.GetEnvironmentVariable("DS_SSH_PASSWORD");

    private static string? SshTarget => Environment.GetEnvironmentVariable("DS_SSH_TARGET");

    private static int SshPort =>
        int.TryParse(Environment.GetEnvironmentVariable("DS_SSH_PORT"), out var port) && port > 0
            ? port
            : 22;

    private static string? ProbeConnectionString => Environment.GetEnvironmentVariable("DS_CONN");

    private static bool TunnelProbeEnabled =>
        !string.IsNullOrWhiteSpace(SshHost)
        && !string.IsNullOrWhiteSpace(SshUser)
        && !string.IsNullOrWhiteSpace(SshPassword)
        && !string.IsNullOrWhiteSpace(SshTarget);

    /// <summary>
    /// 门控真连：经跳板机本地转发连上探针 PostgreSQL，select 1、读到 <see cref="ProbeTableName"/>
    /// 行数；隧道释放后本地转发端口不再可连。缺 SSH 环境变量时直接跳过。
    /// </summary>
    [Fact]
    public async Task RealJumpHost_ForwardConnectsProbe_AndLocalPortClosesAfterDispose()
    {
        if (!TunnelProbeEnabled)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(ProbeConnectionString))
        {
            return;
        }

        var target = ParseTarget(SshTarget!);
        var knownHosts = NewKnownHostsStore();
        // 经既有读写 API 预置指纹：既不关闭主机校验，也不置 acceptUnknown 自动信任。
        knownHosts.Remember(SshHost!, SshPort, ExpectedJumpHostFingerprint);

        // 走新配置实体链路：先在配置条目里填跳板机参数（等价「SSH 配置」对话框产出的实体），
        // 再由条目映射成隧道参数连库；下拉选中一跳由无头测试覆盖（见 ConnectDialogSshSslHeadlessTests）。
        var entry = new SshConfigEntry(
            SshConfigEntry.NewId(),
            SshHost!,
            SshPort,
            SshUser,
            Password: SshPassword);
        var options = entry.ToTunnel(AcceptUnknownHostKey: false);

        var sw = Stopwatch.StartNew();
        using var tunnel = await SshTunnel.OpenAsync(
            options,
            target.Host,
            target.Port,
            knownHosts,
            TimeSpan.FromSeconds(15),
            CancellationToken.None);

        var factory = new PostgresProviderFactory();
        var profile = new ConnectionProfile(
            "postgres",
            "ssh-tunnel-e2e",
            TunnelTarget.Rewrite("postgres", ProbeConnectionString!, tunnel.LocalPort));
        await using var session = await factory.OpenAsync(profile, CancellationToken.None);
        await session.PingAsync(CancellationToken.None);

        var probeOne = await session.ExecuteAsync("select 1", CancellationToken.None);
        Assert.Single(probeOne.Rows);
        Assert.Equal(1, Convert.ToInt32(probeOne.Rows[0][0]));

        var countResult = await session.ExecuteAsync(
            $"select count(*) from {ProbeTableName}",
            CancellationToken.None);
        Assert.Single(countResult.Rows);
        var rowCount = Convert.ToInt32(countResult.Rows[0][0]);
        Assert.Equal(24, rowCount);
        sw.Stop();
        Console.WriteLine(
            $"SSH tunnel e2e: jump={SshHost}:{SshPort} target={target.Host}:{target.Port} "
            + $"table={ProbeTableName} rows={rowCount} elapsed={sw.ElapsedMilliseconds}ms localPort={tunnel.LocalPort}");

        await session.DisposeAsync();
        tunnel.Dispose();

        // 隧道关闭后，本地转发端口应已释放，回环连接必须失败。
        using var probe = new TcpClient();
        await Assert.ThrowsAnyAsync<SocketException>(() =>
            probe.ConnectAsync(IPAddress.Loopback, tunnel.LocalPort));
    }

    /// <summary>
    /// 门控真连：本地预置的指纹与跳板机实际指纹不符时，连接必须在主机密钥校验阶段明确失败，
    /// 不能静默降级或自动信任。缺 SSH 环境变量时直接跳过。
    /// </summary>
    [Fact]
    public async Task RealJumpHost_WrongSeededFingerprint_IsRejectedWithHostKeyError()
    {
        if (!TunnelProbeEnabled)
        {
            return;
        }

        var target = ParseTarget(SshTarget!);
        var knownHosts = NewKnownHostsStore();
        knownHosts.Remember(SshHost!, SshPort, "SHA256:0000000000000000000000000000000000000000000000000000000000000000");

        var entry = new SshConfigEntry(
            SshConfigEntry.NewId(),
            SshHost!,
            SshPort,
            SshUser,
            Password: SshPassword);
        var options = entry.ToTunnel(AcceptUnknownHostKey: false);

        var error = await Assert.ThrowsAsync<ProviderException>(() =>
            SshTunnel.OpenAsync(
                options,
                target.Host,
                target.Port,
                knownHosts,
                TimeSpan.FromSeconds(15),
                CancellationToken.None));

        Assert.Equal(ProviderErrorKind.Authentication, error.Kind);
        Assert.Contains("指纹", error.Message, StringComparison.Ordinal);
    }

    /// <summary>不连网络：记录指纹与本次提供指纹不符时，校验层必须抛出含双方指纹的明确错误。</summary>
    [Fact]
    public void StoredFingerprintMismatch_ThrowsClearHostKeyError()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            "datasurf-knownhosts-unit-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var store = new KnownHosts(path);
            store.Remember("10.0.0.22", 22, "SHA256:known-record");

            var error = Assert.Throws<ProviderException>(() =>
                store.Verify("10.0.0.22", 22, "SHA256:presented-other", acceptUnknown: false));

            Assert.Equal(ProviderErrorKind.Authentication, error.Kind);
            Assert.Contains("SHA256:known-record", error.Message, StringComparison.Ordinal);
            Assert.Contains("SHA256:presented-other", error.Message, StringComparison.Ordinal);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static (string Host, int Port) ParseTarget(string target)
    {
        var colon = target.LastIndexOf(':');
        if (colon < 0
            || !int.TryParse(target[(colon + 1)..], out var port)
            || port <= 0)
        {
            throw new ProviderException(
                ProviderErrorKind.Unknown,
                "DS_SSH_TARGET 必须形如 host:port：" + target);
        }

        return (target[..colon].Trim(), port);
    }

    private static KnownHosts NewKnownHostsStore()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            "datasurf-knownhosts-e2e-" + Guid.NewGuid().ToString("N") + ".json");
        return new KnownHosts(path);
    }
}
