namespace DataSurf.Core.Connections.Secrets;

/// <summary>
/// 一条凭据落盘到 credentials.json 的持久化记录。
/// <see cref="Blob"/> 对文件后端是密文 Base64，对原生后端是指向 OS 凭据库的引用句柄；
/// 记录里永远不出现明文密码。
/// </summary>
/// <param name="Kind">密封该记录的后端类型。</param>
/// <param name="Blob">密文 Base64 或原生凭据库引用句柄。</param>
public sealed record SecretRecord(SecretStoreKind Kind, string Blob);
