using System.Net;
using System.Net.Sockets;
using System.Text;
using DataSurf.Abstractions;
using DataSurf.Core.Tunneling;

namespace DataSurf.Core.Tests;

/// <summary>
/// 代理字段在回环网络上真正生效：起一个最小 SOCKS5 桩代理与回显目标，
/// 经 ProxyTunnel 转发后必须能把数据送到目标并收到回显；不接外部代理。
/// </summary>
public sealed class ProxyTunnelLoopbackTests
{
    [Fact]
    public async Task Socks5_ForwardsToTarget_OverLocalStubProxy()
    {
        using var echo = StartEchoTarget(out var echoPort);
        using var proxy = StartSocks5Stub(echo, out var proxyPort);

        var options = new ProxyOptions(ProxyKind.Socks5, "127.0.0.1", proxyPort);
        using var tunnel = ProxyTunnel.Open(options, "127.0.0.1", echoPort, TimeSpan.FromSeconds(5));

        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, tunnel.LocalPort);
        var stream = client.GetStream();
        stream.WriteTimeout = 5000;
        stream.ReadTimeout = 5000;

        var payload = Encoding.UTF8.GetBytes("dsrcsec-ping");
        await stream.WriteAsync(payload, CancellationToken.None);

        var buffer = new byte[payload.Length];
        var read = 0;
        while (read < buffer.Length)
        {
            read += await stream.ReadAsync(buffer.AsMemory(read), CancellationToken.None);
        }

        Assert.Equal("dsrcsec-ping", Encoding.UTF8.GetString(buffer));
    }

    private static TcpListener StartEchoTarget(out int port)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        port = ((IPEndPoint)listener.LocalEndpoint).Port;
        _ = AcceptEchoAsync(listener);
        return listener;
    }

    private static async Task AcceptEchoAsync(TcpListener listener)
    {
        try
        {
            while (listener.Server.IsBound)
            {
                var client = await listener.AcceptTcpClientAsync();
                _ = EchoAsync(client);
            }
        }
        catch (SocketException)
        {
            // 监听关闭时退出
        }
    }

    private static async Task EchoAsync(TcpClient client)
    {
        using (client)
        using (var stream = client.GetStream())
        {
            var buffer = new byte[1024];
            int read;
            while ((read = await stream.ReadAsync(buffer, CancellationToken.None)) > 0)
            {
                await stream.WriteAsync(buffer.AsMemory(0, read), CancellationToken.None);
            }
        }
    }

    private static TcpListener StartSocks5Stub(TcpListener target, out int port)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        port = ((IPEndPoint)listener.LocalEndpoint).Port;
        _ = AcceptProxyAsync(listener, target);
        return listener;
    }

    private static async Task AcceptProxyAsync(TcpListener proxy, TcpListener target)
    {
        try
        {
            while (proxy.Server.IsBound)
            {
                var client = await proxy.AcceptTcpClientAsync();
                _ = HandleProxyAsync(client, target);
            }
        }
        catch (SocketException)
        {
        }
    }

    private static async Task HandleProxyAsync(TcpClient client, TcpListener target)
    {
        using (client)
        using (var stream = client.GetStream())
        {
            stream.ReadTimeout = 5000;
            stream.WriteTimeout = 5000;

            var greeting = new byte[3];
            await ReadExactAsync(stream, greeting);
            await stream.WriteAsync(new byte[] { 5, 0 }, CancellationToken.None);

            var header = new byte[4];
            await ReadExactAsync(stream, header);
            switch (header[3])
            {
                case 1:
                    var ipv4 = new byte[4];
                    await ReadExactAsync(stream, ipv4);
                    break;
                case 3:
                    var length = new byte[1];
                    await ReadExactAsync(stream, length);
                    var name = new byte[length[0]];
                    await ReadExactAsync(stream, name);
                    break;
            }

            var portBytes = new byte[2];
            await ReadExactAsync(stream, portBytes);

            using var upstream = new TcpClient();
            await upstream.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)target.LocalEndpoint).Port);
            var reply = new byte[] { 5, 0, 0, 1, 0, 0, 0, 0, 0, 0 };
            await stream.WriteAsync(reply, CancellationToken.None);

            var forward = stream.CopyToAsync(upstream.GetStream());
            var backward = upstream.GetStream().CopyToAsync(stream);
            await Task.WhenAny(forward, backward);
        }
    }

    private static async Task ReadExactAsync(Stream stream, byte[] buffer)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset), CancellationToken.None);
            if (read == 0)
            {
                throw new IOException("代理桩连接提前关闭");
            }

            offset += read;
        }
    }
}
