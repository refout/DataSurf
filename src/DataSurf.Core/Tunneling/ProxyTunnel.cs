using System.Net;
using System.Net.Sockets;
using System.Text;
using DataSurf.Abstractions;

namespace DataSurf.Core.Tunneling;

/// <summary>
/// 一条经 SOCKS5 或 HTTP CONNECT 的本地端口转发。数据库只连回环端口，
/// provider 不感知代理；端口由系统分配，释放后立即停止监听。
/// </summary>
public sealed class ProxyTunnel : ILocalForward
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly Task _acceptLoop;
    private readonly ProxyOptions _options;
    private readonly string _targetHost;
    private readonly int _targetPort;
    private bool _disposed;

    private ProxyTunnel(ProxyOptions options, string targetHost, int targetPort, TcpListener listener)
    {
        _options = options;
        _targetHost = targetHost;
        _targetPort = targetPort;
        _listener = listener;
        LocalPort = ((IPEndPoint)listener.LocalEndpoint).Port;
        _acceptLoop = Task.Run(AcceptLoopAsync);
    }

    /// <summary>本机实际绑定的回环端口。</summary>
    public int LocalPort { get; }

    /// <summary>先经代理握手探活，再在回环端口起一条本地转发；握手失败按认证或不可达分类抛出。</summary>
    /// <param name="options">代理地址与认证材料。</param>
    /// <param name="targetHost">转发目标主机。</param>
    /// <param name="targetPort">转发目标端口。</param>
    /// <param name="timeout">探活等待上限；缺省取 15 秒。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>已启动的本地转发实例。</returns>
    /// <exception cref="ProviderException">代理不可达，或代理认证被拒绝。</exception>
    public static ProxyTunnel Open(
        ProxyOptions options,
        string targetHost,
        int targetPort,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        // 先用一次真实握手确认代理可达、认证通过，避免端口起来后才暴露问题
        using (var probe = Connect(options, targetHost, targetPort, timeout ?? TimeSpan.FromSeconds(15)))
        {
        }

        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return new ProxyTunnel(options, targetHost, targetPort, listener);
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cancellation.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_cancellation.Token);
            }
            catch (Exception) when (_cancellation.IsCancellationRequested)
            {
                return;
            }
            catch (SocketException)
            {
                continue;
            }

            _ = BridgeAsync(client);
        }
    }

    private async Task BridgeAsync(TcpClient client)
    {
        try
        {
            using (client)
            using (var upstream = Connect(_options, _targetHost, _targetPort, TimeSpan.FromSeconds(15)))
            {
                using var clientStream = client.GetStream();
                using var upstreamStream = upstream.GetStream();
                var forward = clientStream.CopyToAsync(upstreamStream);
                var backward = upstreamStream.CopyToAsync(clientStream);
                await Task.WhenAny(forward, backward);
            }
        }
        catch (Exception)
        {
            // 单条转发失败只影响这条连接，监听继续
        }
    }

    /// <summary>同步建立到代理的会话，握手失败按认证/不可达分开报。</summary>
    private static TcpClient Connect(ProxyOptions options, string targetHost, int targetPort, TimeSpan timeout)
    {
        var client = new TcpClient { ReceiveTimeout = (int)timeout.TotalMilliseconds };
        try
        {
            var connect = client.ConnectAsync(options.Host, options.Port);
            if (!connect.Wait(timeout))
            {
                throw new ProviderException(ProviderErrorKind.Unreachable, "代理不可达：" + options.Host + ":" + options.Port);
            }

            var stream = client.GetStream();
            if (options.Kind == ProxyKind.Socks5)
            {
                Socks5Handshake(stream, options, targetHost, targetPort);
            }
            else
            {
                HttpConnectHandshake(stream, options, targetHost, targetPort);
            }

            return client;
        }
        catch (ProviderException)
        {
            client.Dispose();
            throw;
        }
        catch (Exception ex) when (ex is SocketException or IOException or AggregateException)
        {
            client.Dispose();
            throw new ProviderException(
                ProviderErrorKind.Unreachable,
                "经代理连接失败：" + options.Host + ":" + options.Port + " → " + targetHost + ":" + targetPort + "，" + ex.Message,
                ex);
        }
    }

    private static void Socks5Handshake(Stream stream, ProxyOptions options, string host, int port)
    {
        var hasCredentials = options.User is { Length: > 0 };
        stream.Write(hasCredentials ? new byte[] { 5, 2, 0, 2 } : new byte[] { 5, 1, 0 });
        var reply = ReadExactly(stream, 2);
        if (reply[0] != 5)
        {
            throw new ProviderException(ProviderErrorKind.Unreachable, "代理不是 SOCKS5：版本 " + reply[0]);
        }

        if (reply[1] == 0xFF)
        {
            throw new ProviderException(ProviderErrorKind.Authentication, "SOCKS5 代理不接受现有认证方式");
        }

        if (reply[1] == 2)
        {
            var user = Encoding.UTF8.GetBytes(options.User ?? string.Empty);
            var password = Encoding.UTF8.GetBytes(options.Password ?? string.Empty);
            var auth = new List<byte> { 1, (byte)user.Length };
            auth.AddRange(user);
            auth.Add((byte)password.Length);
            auth.AddRange(password);
            stream.Write(auth.ToArray());
            var authReply = ReadExactly(stream, 2);
            if (authReply[1] != 0)
            {
                throw new ProviderException(ProviderErrorKind.Authentication, "SOCKS5 用户名或口令被拒绝");
            }
        }

        var request = new List<byte> { 5, 1, 0 };
        if (IPAddress.TryParse(host, out var address))
        {
            request.Add(address.AddressFamily == AddressFamily.InterNetworkV6 ? (byte)4 : (byte)1);
            request.AddRange(address.GetAddressBytes());
        }
        else
        {
            var name = Encoding.UTF8.GetBytes(host);
            request.Add(3);
            request.Add((byte)name.Length);
            request.AddRange(name);
        }

        request.Add((byte)(port >> 8));
        request.Add((byte)(port & 0xFF));
        stream.Write(request.ToArray());

        var header = ReadExactly(stream, 4);
        if (header[1] != 0)
        {
            var reason = header[1] switch
            {
                1 => "代理内部错误",
                2 => "规则不允许",
                3 => "网络不可达",
                4 => "主机不可达",
                5 => "目标拒绝连接",
                6 => "TTL 过期",
                7 => "不支持的命令",
                8 => "不支持的地址类型",
                _ => "错误码 " + header[1],
            };
            throw new ProviderException(ProviderErrorKind.Unreachable, "SOCKS5 代理拒绝转发：" + reason);
        }

        // 吃掉绑定地址，长度随地址类型变化
        switch (header[3])
        {
            case 1:
                ReadExactly(stream, 4 + 2);
                break;
            case 4:
                ReadExactly(stream, 16 + 2);
                break;
            case 3:
                var length = ReadExactly(stream, 1)[0];
                ReadExactly(stream, length + 2);
                break;
        }
    }

    private static void HttpConnectHandshake(Stream stream, ProxyOptions options, string host, int port)
    {
        var authority = host + ":" + port;
        var request = new StringBuilder()
            .Append("CONNECT ").Append(authority).Append(" HTTP/1.1\r\n")
            .Append("Host: ").Append(authority).Append("\r\n");
        if (options.User is { Length: > 0 })
        {
            var token = Convert.ToBase64String(Encoding.UTF8.GetBytes(options.User + ":" + (options.Password ?? string.Empty)));
            request.Append("Proxy-Authorization: Basic ").Append(token).Append("\r\n");
        }

        request.Append("\r\n");
        var bytes = Encoding.ASCII.GetBytes(request.ToString());
        stream.Write(bytes);

        var response = new StringBuilder();
        var buffer = new byte[1];
        while (!response.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
        {
            var read = stream.Read(buffer, 0, 1);
            if (read == 0)
            {
                throw new ProviderException(ProviderErrorKind.Unreachable, "HTTP 代理提前关闭连接");
            }

            response.Append((char)buffer[0]);
            if (response.Length > 8192)
            {
                throw new ProviderException(ProviderErrorKind.Unreachable, "HTTP 代理响应过长");
            }
        }

        var statusLine = response.ToString().Split("\r\n")[0];
        var parts = statusLine.Split(' ');
        var status = parts.Length > 1 && int.TryParse(parts[1], out var code) ? code : 0;
        if (status == 407)
        {
            throw new ProviderException(ProviderErrorKind.Authentication, "HTTP 代理要求认证，用户名或口令被拒绝");
        }

        if (status != 200)
        {
            throw new ProviderException(ProviderErrorKind.Unreachable, "HTTP 代理拒绝 CONNECT：" + statusLine.Trim());
        }
    }

    private static byte[] ReadExactly(Stream stream, int count)
    {
        var buffer = new byte[count];
        var offset = 0;
        while (offset < count)
        {
            var read = stream.Read(buffer, offset, count - offset);
            if (read == 0)
            {
                throw new ProviderException(ProviderErrorKind.Unreachable, "代理握手期间连接被关闭");
            }

            offset += read;
        }

        return buffer;
    }

    /// <summary>停止本地监听并回收在途转发连接，重复调用无副作用。</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cancellation.Cancel();
        _listener.Stop();
        try
        {
            _acceptLoop.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
            // 停止时的异常不影响回收
        }
    }
}

