namespace DataSurf.Abstractions;

/// <summary>
/// 已保存的连接。连接串里不含密码：密码在凭据库里单独存，
/// 列表与日志拿到这条记录也不会漏出凭据。
/// </summary>
public sealed record SavedConnection(
    string Id,
    string Name,
    string ProviderId,
    string ConnectionString,
    string? Environment = null,
    bool ReadOnly = false,
    SshTunnelOptions? Tunnel = null,
    bool HasSecret = false,
    TlsOptions? Tls = null,
    ProxyOptions? Proxy = null,
    bool AllowAgent = true,
    int? ConnectTimeoutSeconds = null,
    int? CommandTimeoutSeconds = null,
    string? TimeZone = null,
    bool SavePassword = true,
    string? AuthMethod = null,
    string? JdbcUrl = null,
    string? StartupScript = null,
    string? IntrospectionScope = null,
    int? IdleDisconnectSeconds = null,
    string? TrustStore = null,
    IReadOnlyDictionary<string, string>? Properties = null,
    string? VmOptions = null);
