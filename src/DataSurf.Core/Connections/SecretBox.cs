using System.Security.Cryptography;
using System.Text;

namespace DataSurf.Core.Connections;

/// <summary>
/// 凭据落盘的加密层。Windows 走 DPAPI（绑定当前用户，换个账户解不开）；
/// 其它平台没有等价设施，退化为 0600 权限的明文文件，并在返回值里标明，
/// 让上层能如实告诉用户“这条密码没有加密”。不做自制加密冒充安全。
/// </summary>
public static class SecretBox
{
    /// <summary>把凭据加密落盘：Windows 用 DPAPI，其它平台退化为明文并在标记中如实标明。</summary>
    /// <param name="secret">要保护的原始明文密码。</param>
    /// <returns>落盘值（Base64）与是否已加密的标记；protected 为 false 表示未加密。</returns>
    public static (string Value, bool Protected) Protect(string secret)
    {
        if (OperatingSystem.IsWindows())
        {
            var bytes = Encoding.UTF8.GetBytes(secret);
            var cipher = ProtectedData.Protect(bytes, optionalEntropy: null, DataProtectionScope.CurrentUser);
            return (Convert.ToBase64String(cipher), true);
        }

        return (Convert.ToBase64String(Encoding.UTF8.GetBytes(secret)), false);
    }

    /// <summary>把落盘凭据还原成明文；DPAPI 密文只能在当初加密的 Windows 账户下解开。</summary>
    /// <param name="value">落盘的 Base64 值。</param>
    /// <param name="isProtected">该值是否为 Windows DPAPI 密文。</param>
    /// <returns>还原后的明文密码。</returns>
    /// <exception cref="InvalidOperationException">密文在非 Windows 平台或当前账户下无法解开时抛出。</exception>
    /// <exception cref="FormatException">落盘值不是合法 Base64 文本时抛出。</exception>
    /// <exception cref="CryptographicException">DPAPI 解密失败时抛出。</exception>
    public static string Unprotect(string value, bool isProtected)
    {
        var bytes = Convert.FromBase64String(value);
        if (!isProtected)
        {
            return Encoding.UTF8.GetString(bytes);
        }

        if (!OperatingSystem.IsWindows())
        {
            throw new InvalidOperationException("这条凭据是用 Windows DPAPI 保护的，当前平台解不开");
        }

        return Encoding.UTF8.GetString(ProtectedData.Unprotect(bytes, optionalEntropy: null, DataProtectionScope.CurrentUser));
    }
}
