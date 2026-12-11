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

    /// <summary>创建登记簿，内部会话宿主由给定 provider 工厂初始化。</summary>
    /// <param name="factories">可用的 provider 工厂清单。</param>
    public SessionBroker(IReadOnlyList<IProviderFactory> factories) => _host = new SessionHost(factories);

    /// <summary>已注册的 provider 描述清单。</summary>
    public IReadOnlyList<ProviderDescriptor> Providers => _host.Providers;

    /// <summary>按连接配置打开会话并登记到登记簿。</summary>
    /// <param name="name">连接名称，作为会话登记键。</param>
    /// <param name="providerId">provider 标识。</param>
    /// <param name="connectionString">连接字符串。</param>
    /// <param name="readOnly">是否以只读模式打开。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <param name="tunnel">可选 SSH 隧道配置。</param>
    /// <param name="environment">连接所属环境，用于生产写保护判断。</param>
    /// <param name="allowAgent">是否允许智能体读取元数据与采样值。</param>
    /// <returns>已打开并登记的数据库会话。</returns>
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

    /// <summary>按名称取已登记会话。</summary>
    /// <param name="name">连接名称。</param>
    /// <param name="session">命中的会话；未登记时为默认值。</param>
    /// <returns>存在该会话返回 <see langword="true"/>。</returns>
    public bool TryGet(string name, out IDbSession session) => _sessions.TryGetValue(name, out session!);

    /// <summary>按名称关闭并移除登记会话。</summary>
    /// <param name="name">连接名称。</param>
    /// <returns>移除成功返回 <see langword="true"/>；原本未登记返回 <see langword="false"/>。</returns>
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

    /// <summary>关闭并释放全部登记会话，再释放底层会话宿主。</summary>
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
