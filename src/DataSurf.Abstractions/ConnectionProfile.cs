namespace DataSurf.Abstractions;

/// <summary>
/// 一个连接的定义。凭据由上层解析后以连接串形式传入，本层不落盘。
/// <para><see cref="SchemasPattern"/> 为架构模式过滤表达式；<see cref="ObjectFilter"/> 为对象筛选器表达式；均为 null 表示未设置。</para>
/// </summary>
public sealed record ConnectionProfile(
    string ProviderId,
    string Name,
    string ConnectionString,
    bool ReadOnly = false,
    string? Environment = null,
    SshTunnelOptions? Tunnel = null,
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
    string? VmOptions = null,
    string? SchemasPattern = null,
    string? ObjectFilter = null);
