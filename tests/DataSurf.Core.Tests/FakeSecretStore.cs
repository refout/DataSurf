using System.Text;
using DataSurf.Core.Connections.Secrets;

namespace DataSurf.Core.Tests;

/// <summary>
/// 测试替身凭据后端：内存字典密封与取回，供连接剥离、降级回归用例跨平台复用。
/// 不接触真实平台安全存储；blob 以 Base64 承载，记录中不出现明文密码。
/// </summary>
internal sealed class FakeSecretStore : ISecretStore
{
    public SecretStoreKind Kind => SecretStoreKind.Dpapi;

    public bool IsAvailable => true;

    public string? UnavailableReason => null;

    public SecretRecord Save(string key, string secret)
    {
        var blob = Convert.ToBase64String(Encoding.UTF8.GetBytes(secret));
        return new SecretRecord(Kind, blob);
    }

    public string? Load(SecretRecord record)
    {
        if (record.Kind != Kind)
        {
            return null;
        }

        return Encoding.UTF8.GetString(Convert.FromBase64String(record.Blob));
    }

    public void Remove(SecretRecord record)
    {
        // 测试替身无需持久删除语义。
    }
}
