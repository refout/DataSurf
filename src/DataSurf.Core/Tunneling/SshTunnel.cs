using System.Security.Cryptography;
using DataSurf.Abstractions;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace DataSurf.Core.Tunneling;

/// <summary>
/// 一条本地端口转发。生命周期由本对象持有：引用释放即停止转发并确认端口不再监听。
/// 不启用库的自动重连——断线后是否重连是会话层的决定。
/// </summary>
public sealed class SshTunnel : ILocalForward
{
    /// <summary>未显式传入超时时的连接等待上限 15 秒，与连接设置的默认连接超时一致。</summary>
    private static readonly TimeSpan DefaultConnectTimeout = TimeSpan.FromSeconds(15);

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

    /// <summary>建立 SSH 隧道并启动本地转发端口；连接等待受超时与取消令牌双重约束。</summary>
    /// <param name="options">跳板机地址、账号与认证材料。</param>
    /// <param name="targetHost">转发目标主机。</param>
    /// <param name="targetPort">转发目标端口。</param>
    /// <param name="knownHosts">主机指纹校验依据。</param>
    /// <param name="timeout">连接等待上限；缺省取 <see cref="DefaultConnectTimeout"/>。</param>
    /// <param name="cancellationToken">取消令牌，取消与超时分别归类为 <see cref="ProviderErrorKind.Cancelled"/> 与 <see cref="ProviderErrorKind.Timeout"/>。</param>
    /// <returns>已启动的 SSH 隧道实例。</returns>
    /// <exception cref="ProviderException">认证失败、主机指纹不符、跳板机不可达、连接超时或被取消。</exception>
    public static async Task<SshTunnel> OpenAsync(
        SshTunnelOptions options,
        string targetHost,
        int targetPort,
        KnownHosts knownHosts,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var connectTimeout = timeout ?? DefaultConnectTimeout;
        var authentication = BuildAuthentication(options);
        var connectionInfo = new ConnectionInfo(
            options.Host,
            options.Port,
            options.User ?? Environment.UserName,
            authentication)
        {
            Timeout = connectTimeout,
        };

        var client = new SshClient(connectionInfo);
        ProviderException? hostKeyError = null;
        client.HostKeyReceived += (_, e) =>
        {
            var fingerprint = Fingerprint(e.HostKey);
            try
            {
                knownHosts.Verify(options.Host, options.Port, fingerprint, options.AcceptUnknownHostKey);
                if (options.ExpectedFingerprint is { Length: > 0 } expected
                    && !string.Equals(expected, fingerprint, StringComparison.OrdinalIgnoreCase))
                {
                    hostKeyError = new ProviderException(
                        ProviderErrorKind.Authentication,
                        "主机指纹与期望不符，连接已拒绝：" + options.Host + ":" + options.Port + " 期望 " + expected + "，本次 " + fingerprint);
                    e.CanTrust = false;
                    return;
                }

                e.CanTrust = true;
            }
            catch (ProviderException ex)
            {
                // SSH.NET 会把拒绝原因吞成 Host key could not be verified，这里留一份原文给上层
                hostKeyError = ex;
                e.CanTrust = false;
            }
        };

        try
        {
            var connectTask = Task.Run(() => client.Connect(), cancellationToken);
            // WaitAsync 超时抛 TimeoutException，令牌取消抛 OperationCanceledException，两类不在此合并
            await connectTask.WaitAsync(connectTimeout, cancellationToken);
            var port = new ForwardedPortLocal("127.0.0.1", 0u, targetHost, (uint)targetPort);
            client.AddForwardedPort(port);
            port.Start();
            return new SshTunnel(client, port);
        }
        catch (OperationCanceledException)
        {
            client.Dispose();
            throw new ProviderException(ProviderErrorKind.Cancelled, "SSH 隧道建立已取消");
        }
        catch (TimeoutException ex)
        {
            client.Dispose();
            throw new ProviderException(
                ProviderErrorKind.Timeout,
                "SSH 隧道连接超时（" + connectTimeout.TotalSeconds + " 秒）：" + options.Host + ":" + options.Port,
                ex);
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
            if (hostKeyError is not null)
            {
                throw new ProviderException(hostKeyError.Kind, hostKeyError.Message, ex);
            }

            throw new ProviderException(
                ProviderErrorKind.Unreachable,
                "SSH 隧道未建立：" + options.Host + ":" + options.Port + " → " + targetHost + ":" + targetPort + "，" + ex.Message,
                ex);
        }
    }

    /// <summary>停止本地转发端口并断开 SSH 连接，重复调用无副作用。</summary>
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
    /// <param name="hostKey">主机公钥原始字节。</param>
    /// <returns>SHA256 指纹字符串，以 SHA256: 开头。</returns>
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

        var password = options.Password;
        if (password is { Length: > 0 } || options.OneTimeCode is { Length: > 0 })
        {
            var user = options.User ?? Environment.UserName;
            var methods = new List<AuthenticationMethod>();
            if (password is { Length: > 0 })
            {
                methods.Add(new PasswordAuthenticationMethod(user, password));
            }

            var interactive = new KeyboardInteractiveAuthenticationMethod(user);
            interactive.AuthenticationPrompt += (_, args) => AnswerPrompts(args, options);
            methods.Add(interactive);
            return methods.ToArray();
        }

        throw new ProviderException(ProviderErrorKind.Authentication, "SSH 隧道缺少认证方式：需要口令、私钥或多因素验证码");
    }

    /// <summary>按问题类型作答：口令、动态码各归各的，剩下交给上层输入的答案。</summary>
    private static void AnswerPrompts(AuthenticationPromptEventArgs args, SshTunnelOptions options)
    {
        foreach (var prompt in args.Prompts)
        {
            var text = prompt.Request.Trim();
            if (text.Contains("password", StringComparison.OrdinalIgnoreCase)
                || text.Contains("口令", StringComparison.Ordinal)
                || text.Contains("密码", StringComparison.Ordinal))
            {
                prompt.Response = options.Password ?? string.Empty;
                continue;
            }

            if (text.Contains("code", StringComparison.OrdinalIgnoreCase)
                || text.Contains("otp", StringComparison.OrdinalIgnoreCase)
                || text.Contains("verification", StringComparison.OrdinalIgnoreCase)
                || text.Contains("验证", StringComparison.Ordinal))
            {
                prompt.Response = options.OneTimeCode
                    ?? options.Prompt?.Invoke(text, false)
                    ?? string.Empty;
                continue;
            }

            prompt.Response = options.Prompt?.Invoke(text, prompt.IsEchoed) ?? string.Empty;
        }
    }
}

