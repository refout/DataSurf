namespace DataSurf.Abstractions;

/// <summary>TLS 校验强度。Disable 不加密；Prefer 允许明文回退；Require 加密但不校验证书；VerifyCA 校验证书链但不校验主机名；VerifyFull 校验证书链与主机名。</summary>
public enum TlsMode
{
    Disable,
    Prefer,
    Require,
    VerifyCA,
    VerifyFull,
}

/// <summary>传输层证书设置。只存文件路径，证书内容不复制进配置。</summary>
public sealed record TlsOptions(
    TlsMode Mode = TlsMode.Prefer,
    string? RootCertificate = null,
    string? ClientCertificate = null,
    string? ClientKey = null,
    string? TrustStore = null);

/// <summary>代理类型。</summary>
public enum ProxyKind
{
    None,
    Socks5,
    HttpConnect,
}

/// <summary>代理设置。口令由上层从凭据库取，本记录不负责落盘。</summary>
public sealed record ProxyOptions(
    ProxyKind Kind,
    string Host,
    int Port = 1080,
    string? User = null,
    string? Password = null);
