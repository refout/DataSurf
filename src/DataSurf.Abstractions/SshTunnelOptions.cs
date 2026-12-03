namespace DataSurf.Abstractions;

/// <summary>跳板机在键盘交互里追问时，把问题交给上层（界面或命令行）作答。</summary>
public delegate string? SshPromptHandler(string prompt, bool echo);

/// <summary>
/// SSH 隧道参数。凭据与数据库凭据同源：口令、私钥二选一，由上层解析后传入，本层不落盘。
/// 多因素走键盘交互：口令仍从 Password 给，动态码从 OneTimeCode 给，其它追问交给 Prompt。
/// </summary>
public sealed record SshTunnelOptions(
    string Host,
    int Port = 22,
    string? User = null,
    string? Password = null,
    string? PrivateKeyPath = null,
    string? PrivateKeyPassphrase = null,
    bool AcceptUnknownHostKey = false,
    string? ExpectedFingerprint = null,
    string? OneTimeCode = null,
    SshPromptHandler? Prompt = null);
