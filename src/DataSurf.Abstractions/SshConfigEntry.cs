namespace DataSurf.Abstractions;

/// <summary>
/// 独立 SSH 配置条目：对应 DataGrip <c>SshConfig</c> 实体与其代理补丁（<c>patch.proxyParams</c>）。
/// 数据源主页只引用该条目（下拉摘要 + 本地端口），主机/端口/用户名/认证/私钥/口令与代理参数
/// 都收在条目内，由「SSH 配置」编辑器对话框编辑；取证见 docs/decompile/ssh-ssl.md §6.3、§9。
/// 本记录只持有值，凭据不落盘。落盘口径：连接保存时整条配置折叠成 ConnectionProfile.Tunnel 单条隧道
/// （ConnectDialog.Transport.cs `FromProfile` 反向回填），没有 DataGrip SshConfigs 那种多条目配置库；
/// 多条目库属缺口，不在本记录内实现。
/// </summary>
public sealed record SshConfigEntry(
    string Id,
    string Host,
    int Port = 22,
    string? User = null,
    bool UseKeyAuth = false,
    string? Password = null,
    string? PrivateKeyPath = null,
    string? PrivateKeyPassphrase = null,
    ProxyOptions? Proxy = null)
{
    /// <summary>生成新条目 id。</summary>
    public static string NewId() => Guid.NewGuid().ToString("N");

    /// <summary>从既有 profile 的隧道与代理参数还原一条配置条目（回填用）。</summary>
    public static SshConfigEntry FromProfile(ConnectionProfile profile)
    {
        var tunnel = profile.Tunnel;
        var useKey = !string.IsNullOrWhiteSpace(tunnel?.PrivateKeyPath);
        return new SshConfigEntry(
            NewId(),
            tunnel?.Host ?? string.Empty,
            tunnel?.Port ?? 22,
            tunnel?.User,
            useKey,
            useKey ? null : tunnel?.Password,
            useKey ? tunnel?.PrivateKeyPath : null,
            tunnel?.PrivateKeyPassphrase,
            profile.Proxy);
    }

    /// <summary>条目转隧道参数：口令/私钥二选一，与既有 <see cref="SshTunnelOptions"/> 读取口径一致。</summary>
    public SshTunnelOptions ToTunnel(bool AcceptUnknownHostKey = false) =>
        new(
            Host,
            Port,
            User,
            UseKeyAuth ? null : Password,
            UseKeyAuth ? PrivateKeyPath : null,
            UseKeyAuth && !string.IsNullOrWhiteSpace(PrivateKeyPassphrase) ? PrivateKeyPassphrase : null,
            AcceptUnknownHostKey: AcceptUnknownHostKey);
}
