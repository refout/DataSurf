using DataSurf.Abstractions;

namespace DataSurf.Core.Connections.Secrets;

/// <summary>
/// Linux 后端：探测会话总线与 Secret Service（org.freedesktop.secrets）是否可达。
/// 当前版本尚未接入 Secret Service / KWallet 的凭据读写协议（遗留缺口见 docs 凭据存储
/// 一节与对应 PR 说明）；探测不到可用安全存储时按不可用处理：凭据不落地，连接时现场询问，
/// 绝不回落成明文保存。
/// </summary>
internal sealed class LinuxSecretServiceSecretStore : ISecretStore
{
    private readonly string? _reason;

    /// <summary>初始化 Linux 后端并记录不可用原因。</summary>
    public LinuxSecretServiceSecretStore()
    {
        var address = Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS");
        _reason = string.IsNullOrWhiteSpace(address) ? "no-dbus-session" : "secret-service-unavailable";
    }

    public SecretStoreKind Kind => SecretStoreKind.SecretService;

    public bool IsAvailable => false;

    public string? UnavailableReason => _reason;

    public SecretRecord Save(string key, string secret) =>
        throw new ProviderException(ProviderErrorKind.Unknown, "secret store unavailable: " + (_reason ?? "unavailable"));

    public string? Load(SecretRecord record) => null;

    public void Remove(SecretRecord record)
    {
    }
}
