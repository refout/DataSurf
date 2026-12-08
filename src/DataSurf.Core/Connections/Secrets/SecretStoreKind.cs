namespace DataSurf.Core.Connections.Secrets;

/// <summary>凭据安全存储的后端类型。</summary>
public enum SecretStoreKind
{
    /// <summary>当前平台没有可用的安全存储；凭据不落地，连接时现场询问。</summary>
    Unavailable = 0,

    /// <summary>Windows DPAPI，绑定当前用户（CurrentUser）。</summary>
    Dpapi,

    /// <summary>macOS 钥匙串（Keychain）。</summary>
    Keychain,

    /// <summary>Linux Secret Service（org.freedesktop.secrets）。</summary>
    SecretService,
}
