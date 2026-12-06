using System.Collections.Concurrent;
using DataSurf.Abstractions;
using DataSurf.Core;

namespace DataSurf.Agent;

/// <summary>
/// MCP 侧的会话登记簿：智能体按名字拿会话，不自己管连接。
/// 与桌面共用同一个 SessionHost，因此“写操作确认”“只读拦截”这类规则只有一份。
/// </summary>
public sealed class SessionBroker : IAsyncDisposable
{
    private readonly SessionHost _host;
    private readonly ConcurrentDictionary<string, IDbSession> _sessions = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, string> _environments = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, bool> _agentAccess = new(StringComparer.OrdinalIgnoreCase);

    public SessionBroker(IReadOnlyList<IProviderFactory> factories) => _host = new SessionHost(factories);

    public IReadOnlyList<ProviderDescriptor> Providers => _host.Providers;

    public async Task<IDbSession> OpenAsync(
        string name,
        string providerId,
        string connectionString,
        bool readOnly,
        CancellationToken cancellationToken,
        SshTunnelOptions? tunnel = null,
        string? environment = null,
        bool allowAgent = true)
    {
        var session = await _host.OpenAsync(
            new ConnectionProfile(providerId, name, connectionString, readOnly, environment, tunnel),
            cancellationToken);

        _sessions[name] = session;
        _environments[name] = environment ?? string.Empty;
        _agentAccess[name] = allowAgent;
        return session;
    }

    /// <summary>该连接是否允许智能体读取元数据与采样值。</summary>
    public bool IsAgentAllowed(string name) =>
        !_agentAccess.TryGetValue(name, out var allowed) || allowed;

    /// <summary>会话所属环境，未声明时为空串。用于生产环境写保护判断。</summary>
    public string? EnvironmentOf(string name) =>
        _environments.TryGetValue(name, out var value) && value.Length > 0 ? value : null;

    public bool TryGet(string name, out IDbSession session) => _sessions.TryGetValue(name, out session!);

    public async Task<bool> CloseAsync(string name)
    {
        if (!_sessions.TryRemove(name, out var session))
        {
            return false;
        }

        await session.DisposeAsync();
        _agentAccess.TryRemove(name, out _);
        return true;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var session in _sessions.Values)
        {
            try
            {
                await session.DisposeAsync();
            }
            catch
            {
                // 关闭阶段的失败不影响其余会话回收
            }
        }

        _sessions.Clear();
        await _host.DisposeAsync();
    }
}
