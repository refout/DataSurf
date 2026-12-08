using DataSurf.Abstractions;

namespace DataSurf.Core.Connections.Secrets;

/// <summary>
/// 占位后端：平台没有可用安全存储时使用。任何写凭据动作都显式拒绝，
/// 不回落成明文保存；读取返回 null，由上层按“连接时询问”处理。
/// </summary>
internal sealed class UnavailableSecretStore : ISecretStore
{
    /// <summary>按不可用原因键构造占位后端。</summary>
    /// <param name="reason">机器可读的不可用原因键。</param>
    public UnavailableSecretStore(string reason)
    {
        UnavailableReason = reason;
    }

    public SecretStoreKind Kind => SecretStoreKind.Unavailable;

    public bool IsAvailable => false;

    public string? UnavailableReason { get; }

    public SecretRecord Save(string key, string secret) =>
        throw new ProviderException(ProviderErrorKind.Unknown, "secret store unavailable: " + (UnavailableReason ?? "unavailable"));

    public string? Load(SecretRecord record) => null;

    public void Remove(SecretRecord record)
    {
    }
}
