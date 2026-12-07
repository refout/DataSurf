using DataSurf.Abstractions;
using DataSurf.Core.Tunneling;

namespace DataSurf.Core;

/// <summary>
/// 会话宿主：唯一持有连接的地方。界面与智能体都只拿会话引用，不自己建连接。
/// </summary>
public sealed class SessionHost : IAsyncDisposable
{
    private readonly Dictionary<string, IProviderFactory> _factories;
    private readonly List<IDbSession> _sessions = new();
    private readonly KnownHosts _knownHosts;

    public SessionHost(IEnumerable<IProviderFactory> factories, KnownHosts? knownHosts = null)
    {
        _knownHosts = knownHosts ?? KnownHosts.Default;
        _factories = new Dictionary<string, IProviderFactory>(StringComparer.OrdinalIgnoreCase);
        foreach (var factory in factories)
        {
            _factories[factory.Descriptor.Id] = factory;
        }
    }

    public IReadOnlyList<ProviderDescriptor> Providers =>
        _factories.Values.Select(static factory => factory.Descriptor).ToArray();

    public async Task<IDbSession> OpenAsync(ConnectionProfile profile, CancellationToken cancellationToken)
    {
        if (!_factories.TryGetValue(profile.ProviderId, out var factory))
        {
            throw new ProviderException(
                ProviderErrorKind.Unknown,
                "未注册的 provider：" + profile.ProviderId + "；已注册：" + string.Join(", ", _factories.Keys));
        }

        if (profile.Tunnel is not { } tunnelOptions)
        {
            if (profile.Proxy is not { } proxyOptions || proxyOptions.Kind == ProxyKind.None)
            {
                var direct = await factory.OpenAsync(profile, cancellationToken);
                _sessions.Add(direct);
                return direct;
            }

            // 代理链路同样只改回环端口，provider 拿到的仍是普通连接串
            var (proxyHost, proxyPort) = TunnelTarget.Resolve(profile.ProviderId, profile.ConnectionString);
            var proxyTunnel = ProxyTunnel.Open(proxyOptions, proxyHost, proxyPort, TunnelTimeout(profile), cancellationToken);
            try
            {
                var forwarded = profile with
                {
                    ConnectionString = TunnelTarget.Rewrite(profile.ProviderId, profile.ConnectionString, proxyTunnel.LocalPort),
                    Proxy = null,
                };
                var inner = await factory.OpenAsync(forwarded, cancellationToken);
                var session = new TunneledSession(inner, proxyTunnel);
                _sessions.Add(session);
                return session;
            }
            catch
            {
                proxyTunnel.Dispose();
                throw;
            }
        }

        // 先起隧道再把连接串改写到回环端口：provider 拿到的仍是普通连接串
        var (host, port) = TunnelTarget.Resolve(profile.ProviderId, profile.ConnectionString);
        var tunnel = await SshTunnel.OpenAsync(tunnelOptions, host, port, _knownHosts, TunnelTimeout(profile), cancellationToken);
        try
        {
            var forwarded = profile with
            {
                ConnectionString = TunnelTarget.Rewrite(profile.ProviderId, profile.ConnectionString, tunnel.LocalPort),
                Tunnel = null,
            };
            var inner = await factory.OpenAsync(forwarded, cancellationToken);
            var session = new TunneledSession(inner, tunnel);
            _sessions.Add(session);
            return session;
        }
        catch
        {
            tunnel.Dispose();
            throw;
        }
    }

    private static TimeSpan? TunnelTimeout(ConnectionProfile profile) =>
        profile.ConnectTimeoutSeconds is { } seconds and > 0
            ? TimeSpan.FromSeconds(seconds)
            : null;

    public async ValueTask DisposeAsync()
    {
        foreach (var session in _sessions)
        {
            try
            {
                await session.DisposeAsync();
            }
            catch
            {
                // 关闭阶段的失败不影响其它会话回收
            }
        }

        _sessions.Clear();
    }
}
