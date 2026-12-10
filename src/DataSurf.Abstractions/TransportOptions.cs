namespace DataSurf.Abstractions;

/// <summary>TLS 校验强度。Disable 不加密；Prefer 允许明文回退；Require 加密但不校验证书；VerifyCA 校验证书链但不校验主机名；VerifyFull 校验证书链与主机名。</summary>
public enum TlsMode
{
    /// <summary>不加密连接。</summary>
    Disable,

    /// <summary>优先 TLS；服务端不支持时回退明文。</summary>
    Prefer,

    /// <summary>加密连接，但不校验证书。</summary>
    Require,

    /// <summary>校验证书链，不校验主机名。</summary>
    VerifyCA,

    /// <summary>校验证书链与主机名。</summary>
    VerifyFull,
}

/// <summary>传输层证书设置。只存文件路径，证书内容不复制进配置；客户端密钥口令属凭据，由上层从凭据库取，本记录不落盘明文。</summary>
public sealed record TlsOptions(
    TlsMode Mode = TlsMode.Prefer,
    string? RootCertificate = null,
    string? ClientCertificate = null,
    string? ClientKey = null,
    string? TrustStore = null,
    string? ClientKeyPassphrase = null);

/// <summary>代理类型。</summary>
public enum ProxyKind
{
    /// <summary>不走代理。</summary>
    None,

    /// <summary>走 SOCKS5 代理。</summary>
    Socks5,

    /// <summary>走 HTTP CONNECT 代理。</summary>
    HttpConnect,
}

/// <summary>代理设置。口令由上层从凭据库取，本记录不负责落盘。</summary>
public sealed record ProxyOptions(
    ProxyKind Kind,
    string Host,
    int Port = 1080,
    string? User = null,
    string? Password = null);
