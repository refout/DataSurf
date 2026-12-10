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

    /// <summary>用已注册的提供方工厂与已知主机清单初始化会话宿主。</summary>
    /// <param name="factories">各数据库提供方工厂，按标识注册。</param>
    /// <param name="knownHosts">SSH 已知主机记录；为空时用默认单例。</param>
    public SessionHost(IEnumerable<IProviderFactory> factories, KnownHosts? knownHosts = null)
    {
        _knownHosts = knownHosts ?? KnownHosts.Default;
        _factories = new Dictionary<string, IProviderFactory>(StringComparer.OrdinalIgnoreCase);
        foreach (var factory in factories)
        {
            _factories[factory.Descriptor.Id] = factory;
        }
    }

    /// <summary>已注册提供方的描述符清单。</summary>
    public IReadOnlyList<ProviderDescriptor> Providers =>
        _factories.Values.Select(static factory => factory.Descriptor).ToArray();

    /// <summary>
    /// 按连接档案打开会话；配置了代理或 SSH 隧道时先建链路，再把连接串改写到回环端口，会话纳入宿主统一回收。
    /// </summary>
    /// <param name="profile">连接档案，含提供方、连接串与链路选项。</param>
    /// <param name="cancellationToken">取消打开过程的令牌。</param>
    /// <returns>已连接的数据库会话。</returns>
    /// <exception cref="ProviderException">提供方未注册。</exception>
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

    /// <summary>关闭宿主持有的全部会话并清空清单；单个会话关闭失败不影响其它会话回收。</summary>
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
