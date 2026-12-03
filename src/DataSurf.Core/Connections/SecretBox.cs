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
