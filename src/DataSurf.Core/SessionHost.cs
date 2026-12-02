using DataSurf.Abstractions;

namespace DataSurf.Core;

/// <summary>
/// 会话宿主：唯一持有连接的地方。界面与智能体都只拿会话引用，不自己建连接。
/// </summary>
public sealed class SessionHost : IAsyncDisposable
{
    private readonly Dictionary<string, IProviderFactory> _factories;
    private readonly List<IDbSession> _sessions = new();

    public SessionHost(IEnumerable<IProviderFactory> factories)
    {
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

        var session = await factory.OpenAsync(profile, cancellationToken);
        _sessions.Add(session);
        return session;
    }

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
