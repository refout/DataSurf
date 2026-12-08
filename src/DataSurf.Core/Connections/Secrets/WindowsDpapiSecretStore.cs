using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace DataSurf.Core.Connections.Secrets;

/// <summary>
/// Windows DPAPI 后端：直接 P/Invoke <c>crypt32.dll</c> 的 <c>CryptProtectData</c>/<c>CryptUnprotectData</c>，
/// 作用域 CurrentUser，密文绑定当前 Windows 账户。不依赖托管包装包，NativeAOT/裁剪下只走静态封送，
/// 不触发反射；互操作边界集中在本类，不在其它层散落调用。
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsDpapiSecretStore : ISecretStore
{
    private const uint CRYPTPROTECT_UI_FORBIDDEN = 0x1;

    public SecretStoreKind Kind => SecretStoreKind.Dpapi;

    public bool IsAvailable => true;

    public string? UnavailableReason => null;

    public SecretRecord Save(string key, string secret)
    {
        var plain = Encoding.UTF8.GetBytes(secret);
        var cipher = ProtectData(plain);
        return new SecretRecord(Kind, Convert.ToBase64String(cipher));
    }

    public string? Load(SecretRecord record)
    {
        if (record.Kind != SecretStoreKind.Dpapi)
        {
            return null;
        }

        var cipher = Convert.FromBase64String(record.Blob);
        return Encoding.UTF8.GetString(UnprotectData(cipher));
    }

    public void Remove(SecretRecord record)
    {
        // 文件后端：密文随 credentials.json 条目一起删除，无需额外动作。
    }

    /// <summary>封包成旧版 DPAPI 密文，供迁移测试构造历史条目使用。</summary>
    /// <param name="plain">待密封的明文字节。</param>
    /// <returns>DPAPI 密文原始字节。</returns>
    internal static byte[] ProtectLegacy(byte[] plain) => ProtectData(plain);

    /// <summary>解出旧版 DPAPI 密文，供一次性迁移读取历史条目使用。</summary>
    /// <param name="cipher">旧版 DPAPI 密文原始字节。</param>
    /// <returns>还原后的明文。</returns>
    internal static string UnprotectLegacy(byte[] cipher) => Encoding.UTF8.GetString(UnprotectData(cipher));

    private static byte[] ProtectData(byte[] plain)
    {
        var input = new DATA_BLOB
        {
            cbData = (uint)plain.Length,
            pbData = Marshal.AllocHGlobal(plain.Length),
        };
        Marshal.Copy(plain, 0, input.pbData, plain.Length);

        var output = default(DATA_BLOB);
        try
        {
            if (!CryptProtectData(ref input, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, ref output))
            {
                Marshal.ThrowExceptionForHR(Marshal.GetLastWin32Error());
            }

            return CopyAndFree(output);
        }
        finally
        {
            Marshal.FreeHGlobal(input.pbData);
        }
    }

    private static byte[] UnprotectData(byte[] cipher)
    {
        var input = new DATA_BLOB
        {
            cbData = (uint)cipher.Length,
            pbData = Marshal.AllocHGlobal(cipher.Length),
        };
        Marshal.Copy(cipher, 0, input.pbData, cipher.Length);

        var output = default(DATA_BLOB);
        try
        {
            if (!CryptUnprotectData(ref input, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, ref output))
            {
                Marshal.ThrowExceptionForHR(Marshal.GetLastWin32Error());
            }

            return CopyAndFree(output);
        }
        finally
        {
            Marshal.FreeHGlobal(input.pbData);
        }
    }

    private static byte[] CopyAndFree(DATA_BLOB blob)
    {
        try
        {
            var result = new byte[blob.cbData];
            Marshal.Copy(blob.pbData, result, 0, result.Length);
            return result;
        }
        finally
        {
            Marshal.FreeHGlobal(blob.pbData);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DATA_BLOB
    {
        public uint cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(
        ref DATA_BLOB dataIn,
        string? description,
        IntPtr optionalEntropy,
        IntPtr reserved,
        IntPtr prompt,
        uint flags,
        ref DATA_BLOB dataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData(
        ref DATA_BLOB dataIn,
        string? description,
        IntPtr optionalEntropy,
        IntPtr reserved,
        IntPtr prompt,
        uint flags,
        ref DATA_BLOB dataOut);
}
