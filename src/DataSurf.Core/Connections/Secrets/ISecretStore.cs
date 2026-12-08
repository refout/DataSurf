using DataSurf.Abstractions;

namespace DataSurf.Core.Connections.Secrets;

/// <summary>
/// 凭据安全存储的单一抽象。上层（ConnectionStore）只经此入口密封、取回与删除凭据，
/// 不在对话框或其它层散落加解密调用。
/// </summary>
public interface ISecretStore
{
    /// <summary>后端类型。</summary>
    SecretStoreKind Kind { get; }

    /// <summary>当前后端是否可用；false 时凭据不得落地。</summary>
    bool IsAvailable { get; }

    /// <summary>不可用时的机器可读原因键，供界面映射本地化提示；可用时为 null。</summary>
    string? UnavailableReason { get; }

    /// <summary>持久化明文，返回要写入 credentials.json 的记录。</summary>
    /// <exception cref="ProviderException">后端不可用时抛出。</exception>
    SecretRecord Save(string key, string secret);

    /// <summary>按记录取回明文；记录属于其它后端或已失效时返回 null。</summary>
    string? Load(SecretRecord record);

    /// <summary>删除原生凭据库里的对应条目；文件后端为空操作。</summary>
    void Remove(SecretRecord record);
}
