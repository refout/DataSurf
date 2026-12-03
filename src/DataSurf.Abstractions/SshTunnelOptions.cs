namespace DataSurf.Abstractions;

/// <summary>
/// SSH 隧道参数。凭据与数据库凭据同源：口令、私钥二选一，由上层解析后传入，本层不落盘。
/// </summary>
public sealed record SshTunnelOptions(
    string Host,
    int Port = 22,
    string? User = null,
    string? Password = null,
    string? PrivateKeyPath = null,
    string? PrivateKeyPassphrase = null,
    bool AcceptUnknownHostKey = false,
    string? ExpectedFingerprint = null);
