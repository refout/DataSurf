using Avalonia;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;
using DataSurf.Core.Tunneling;

namespace DataSurf.Desktop.SelfChecks.Connections;

/// <summary>
/// SSH 跳板机真连截图自检（门控 DS_UI_SSH_E2E=1）。经环境变量给定的跳板机建立本地转发，
/// 连上探针 PostgreSQL 并打开 <see cref="ProbeTable"/>，最后把主窗渲成 1440×900 PNG。
/// 跳板机口令只从环境变量读取，仓库内不出现；主机指纹走既有 <see cref="KnownHosts"/> 校验，
/// 不关闭校验、不自动信任未知主机。
/// </summary>
internal static class SshE2eSelfCheck
{
    /// <summary>跳板机 ed25519 公钥的 SHA256 指纹；指纹不是凭据，允许随代码入库。</summary>
    private const string ExpectedJumpHostFingerprint = "SHA256:6ef+MQcdEMDesUPl0EaiEssgJUYQR8pCSmXdD8Vq1RY";

    private const string ProbeSchema = "public";

    private const string ProbeTable = "demo_customer";

    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var host = Environment.GetEnvironmentVariable("DS_SSH_HOST");
        var user = Environment.GetEnvironmentVariable("DS_SSH_USER");
        var password = Environment.GetEnvironmentVariable("DS_SSH_PWD")
            ?? Environment.GetEnvironmentVariable("DS_SSH_PASSWORD");
        var target = Environment.GetEnvironmentVariable("DS_SSH_TARGET");
        var connectionString = Environment.GetEnvironmentVariable("DS_SSH_DB")
            ?? Environment.GetEnvironmentVariable("DS_CONN")
            ?? string.Empty;

        if (string.IsNullOrWhiteSpace(host)
            || string.IsNullOrWhiteSpace(user)
            || string.IsNullOrWhiteSpace(password)
            || string.IsNullOrWhiteSpace(target)
            || string.IsNullOrWhiteSpace(connectionString))
        {
            Console.WriteLine("SSH-E2E probe=SKIP:DS_SSH_HOST/USER/PWD/TARGET/DS_SSH_DB 未设置");
            return;
        }

        var port = int.TryParse(Environment.GetEnvironmentVariable("DS_SSH_PORT"), out var sshPort) && sshPort > 0
            ? sshPort
            : 22;

        // 经既有读写 API 预置指纹：既不关闭主机校验，也不置 acceptUnknown 自动信任。
        KnownHosts.Default.Remember(host!, port, ExpectedJumpHostFingerprint);

        // 走新配置实体链路：配置条目填跳板机参数，再映射成隧道参数挂到 profile。
        var entry = new SshConfigEntry(
            SshConfigEntry.NewId(),
            host!,
            port,
            user,
            Password: password);
        var profile = new ConnectionProfile("postgres", "ssh-e2e", connectionString, Tunnel: entry.ToTunnel());

        await window.DebugConnectProfileForTestAsync(profile);

        for (var wait = 0; wait < 60 && window.UiMemorySession is null; wait++)
        {
            await Task.Delay(200);
        }

        if (window.UiMemorySession is null)
        {
            Console.WriteLine("SSH-E2E connect=FAIL session null");
            return;
        }

        var document = await window.UiMemoryOpenTableAsync(ProbeSchema, ProbeTable);
        if (document is null)
        {
            Console.WriteLine("SSH-E2E open=FAIL table document null");
            return;
        }

        ResultGridView? grid = null;
        for (var wait = 0; wait < 50; wait++)
        {
            grid = window.UiMemoryCurrentGrid;
            if (grid is { TotalRowCount: > 0 })
            {
                break;
            }

            await Task.Delay(100);
        }

        var rows = grid?.TotalRowCount ?? 0;
        Console.WriteLine("SSH-E2E connect=OK table=" + ProbeTable + " rows=" + rows);

        var shot = Environment.GetEnvironmentVariable("DS_UI_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        await Task.Delay(400);
        using var bitmap = new RenderTargetBitmap(new PixelSize(1440, 900), new Vector(96, 96));
        bitmap.Render(window);
        bitmap.Save(shot, PngBitmapEncoderOptions.Default);
        Console.WriteLine("SHOT=" + shot + " 1440x900 ssh-e2e");
    }
}
