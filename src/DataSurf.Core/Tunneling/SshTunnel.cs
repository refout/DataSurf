using System.Security.Cryptography;
using DataSurf.Abstractions;
using Renci.SshNet;

namespace DataSurf.Core.Tunneling;

/// <summary>
/// 一条本地端口转发。生命周期由本对象持有：引用释放即停止转发并确认端口不再监听。
/// 不启用库的自动重连——断线后是否重连是会话层的决定。
/// </summary>
public sealed class SshTunnel : ILocalForward
{
    private readonly SshClient _client;
    private readonly ForwardedPortLocal _port;
    private bool _disposed;

    private SshTunnel(SshClient client, ForwardedPortLocal port)
    {
        _client = client;
        _port = port;
        LocalPort = (int)port.BoundPort;
    }

    /// <summary>本机实际绑定的端口，由系统分配后读回，交给连接串改写使用。</summary>
    public int LocalPort { get; }

    public static SshTunnel Open(
        SshTunnelOptions options,
        string targetHost,
        int targetPort,
        KnownHosts knownHosts,
        TimeSpan? timeout = null)
    {
        var authentication = BuildAuthentication(options);
        var connectionInfo = new ConnectionInfo(
            options.Host,
            options.Port,
            options.User ?? Environment.UserName,
            authentication)
        {
            Timeout = timeout ?? TimeSpan.FromSeconds(15),
        };

        var client = new SshClient(connectionInfo);
        client.HostKeyReceived += (_, e) =>
        {
            var fingerprint = Fingerprint(e.HostKey);
            try
            {
                knownHosts.Verify(options.Host, options.Port, fingerprint, options.AcceptUnknownHostKey);
                if (options.ExpectedFingerprint is { Length: > 0 } expected
                    && !string.Equals(expected, fingerprint, StringComparison.OrdinalIgnoreCase))
                {
                    e.CanTrust = false;
                    return;
                }

                e.CanTrust = true;
            }
            catch (ProviderException)
            {
                e.CanTrust = false;
            }
        };

        try
        {
            client.Connect();
            var port = new ForwardedPortLocal("127.0.0.1", 0u, targetHost, (uint)targetPort);
            client.AddForwardedPort(port);
            port.Start();
            return new SshTunnel(client, port);
        }
        catch (ProviderException)
        {
            client.Dispose();
            throw;
        }
        catch (Renci.SshNet.Common.SshAuthenticationException ex)
        {
            client.Dispose();
            throw new ProviderException(
                ProviderErrorKind.Authentication,
                "SSH 认证失败：" + options.Host + ":" + options.Port + "，" + ex.Message,
                ex);
        }
        catch (System.Net.Sockets.SocketException ex)
        {
            client.Dispose();
            throw new ProviderException(
                ProviderErrorKind.Unreachable,
                "跳板机不可达：" + options.Host + ":" + options.Port + "，" + ex.Message,
                ex);
        }
        catch (Exception ex)
        {
            client.Dispose();
            throw new ProviderException(
                ProviderErrorKind.Unreachable,
                "SSH 隧道未建立：" + options.Host + ":" + options.Port + " → " + targetHost + ":" + targetPort + "，" + ex.Message,
                ex);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            if (_port.IsStarted)
            {
                _port.Stop();
            }
        }
        catch
        {
            // 停止阶段的异常不影响客户端回收
        }

        _client.Disconnect();
        _client.Dispose();
    }

    /// <summary>SHA256 指纹，形式与 OpenSSH 的 SHA256: 一致。</summary>
    public static string Fingerprint(byte[] hostKey)
    {
        var hash = SHA256.HashData(hostKey);
        return "SHA256:" + Convert.ToBase64String(hash).TrimEnd('=');
    }

    private static AuthenticationMethod[] BuildAuthentication(SshTunnelOptions options)
    {
        if (options.PrivateKeyPath is { Length: > 0 } keyPath)
        {
            if (!File.Exists(keyPath))
            {
                throw new ProviderException(ProviderErrorKind.Authentication, "私钥文件不存在：" + keyPath);
            }

            if (keyPath.EndsWith(".ppk", StringComparison.OrdinalIgnoreCase))
            {
                throw new ProviderException(
                    ProviderErrorKind.Authentication,
                    "不支持 PuTTY 私钥，请用 ssh-keygen -p -m PEM 或 ssh-keygen -o 转成 OpenSSH 格式");
            }

            var key = options.PrivateKeyPassphrase is { Length: > 0 } passphrase
                ? new PrivateKeyFile(keyPath, passphrase)
                : new PrivateKeyFile(keyPath);
            return new AuthenticationMethod[] { new PrivateKeyAuthenticationMethod(options.User ?? Environment.UserName, key) };
        }

        if (options.Password is { Length: > 0 } password)
        {
            return new AuthenticationMethod[] { new PasswordAuthenticationMethod(options.User ?? Environment.UserName, password) };
        }

        throw new ProviderException(ProviderErrorKind.Authentication, "SSH 隧道缺少认证方式：需要口令或私钥");
    }
}

