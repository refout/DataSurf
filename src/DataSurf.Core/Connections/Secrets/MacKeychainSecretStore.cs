using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using DataSurf.Abstractions;

namespace DataSurf.Core.Connections.Secrets;

/// <summary>
/// macOS 钥匙串后端：经 Security.framework 的 SecItemAdd/SecItemCopyMatching/SecItemDelete
/// 读写通用密码条目；服务名固定为 DataSurf，账户即内部凭据键。本后端仅在 macOS 上加载，
/// 当前开发机为 Windows，该路径未在 macOS 上实测，发布前需在 macOS 回归验证。
/// </summary>
[SupportedOSPlatform("macos")]
internal sealed class MacKeychainSecretStore : ISecretStore
{
    private const string SecurityFramework = "/System/Library/Frameworks/Security.framework/Security";
    private const string CoreFoundationFramework = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string ServiceName = "DataSurf";
    private const uint KCFStringEncodingUtf8 = 0x08000100;
    private const int ErrSecSuccess = 0;
    private const int ErrSecItemNotFound = -25300;
    private const int RtldNow = 2;
    private const int RtldLocal = 4;

    private static readonly IntPtr SecurityHandle = dlopen(SecurityFramework, RtldNow | RtldLocal);

    public SecretStoreKind Kind => SecretStoreKind.Keychain;

    public bool IsAvailable => true;

    public string? UnavailableReason => null;

    public SecretRecord Save(string key, string secret)
    {
        RemoveAccount(key);

        var attributes = CreateDictionary(
            (ClassKey(), GenericPasswordClass()),
            (AccountKey(), CfStringCreate(key)),
            (ServiceKey(), CfStringCreate(ServiceName)),
            (ValueDataKey(), CfDataCreate(secret)));
        try
        {
            var result = IntPtr.Zero;
            var status = SecItemAdd(attributes, ref result);
            if (status != ErrSecSuccess)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "keychain-add-failed:" + status);
            }
        }
        finally
        {
            CFRelease(attributes);
        }

        return new SecretRecord(Kind, key);
    }

    public string? Load(SecretRecord record)
    {
        if (record.Kind != SecretStoreKind.Keychain)
        {
            return null;
        }

        var query = CreateDictionary(
            (ClassKey(), GenericPasswordClass()),
            (AccountKey(), CfStringCreate(record.Blob)),
            (ServiceKey(), CfStringCreate(ServiceName)),
            (ReturnDataKey(), TrueBoolean()));
        try
        {
            var result = IntPtr.Zero;
            var status = SecItemCopyMatching(query, ref result);
            if (status == ErrSecItemNotFound)
            {
                return null;
            }

            if (status != ErrSecSuccess)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "keychain-query-failed:" + status);
            }

            var length = CFDataGetLength(result);
            var bytes = new byte[length];
            Marshal.Copy(CFDataGetBytePtr(result), bytes, 0, bytes.Length);
            return Encoding.UTF8.GetString(bytes);
        }
        finally
        {
            CFRelease(query);
        }
    }

    public void Remove(SecretRecord record)
    {
        if (record.Kind != SecretStoreKind.Keychain)
        {
            return;
        }

        RemoveAccount(record.Blob);
    }

    private void RemoveAccount(string account)
    {
        var query = CreateDictionary(
            (ClassKey(), GenericPasswordClass()),
            (AccountKey(), CfStringCreate(account)),
            (ServiceKey(), CfStringCreate(ServiceName)));
        try
        {
            SecItemDelete(query);
        }
        finally
        {
            CFRelease(query);
        }
    }

    private static IntPtr CreateDictionary(params (IntPtr Key, IntPtr Value)[] entries)
    {
        var keys = new IntPtr[entries.Length];
        var values = new IntPtr[entries.Length];
        for (var i = 0; i < entries.Length; i++)
        {
            keys[i] = entries[i].Key;
            values[i] = entries[i].Value;
        }

        return CFDictionaryCreate(IntPtr.Zero, keys, values, entries.Length, IntPtr.Zero, IntPtr.Zero);
    }

    private static IntPtr Symbol(string name) => Marshal.ReadIntPtr(dlsym(SecurityHandle, name));

    private static IntPtr ClassKey() => Symbol("kSecClass");
    private static IntPtr GenericPasswordClass() => Symbol("kSecClassGenericPassword");
    private static IntPtr AccountKey() => Symbol("kSecAttrAccount");
    private static IntPtr ServiceKey() => Symbol("kSecAttrService");
    private static IntPtr ValueDataKey() => Symbol("kSecValueData");
    private static IntPtr ReturnDataKey() => Symbol("kSecReturnData");

    private static IntPtr CfStringCreate(string value) =>
        CFStringCreateWithCString(IntPtr.Zero, value, KCFStringEncodingUtf8);

    private static IntPtr CfDataCreate(string secret)
    {
        var bytes = Encoding.UTF8.GetBytes(secret);
        return CFDataCreate(IntPtr.Zero, bytes, bytes.Length);
    }

    private static IntPtr TrueBoolean() => Symbol("kCFBooleanTrue");

    [DllImport("libdl.dylib", EntryPoint = "dlopen")]
    private static extern IntPtr dlopen(string path, int mode);

    [DllImport("libdl.dylib", EntryPoint = "dlsym")]
    private static extern IntPtr dlsym(IntPtr handle, string symbol);

    [DllImport(CoreFoundationFramework)]
    private static extern IntPtr CFStringCreateWithCString(IntPtr allocator, string cstr, uint encoding);

    [DllImport(CoreFoundationFramework)]
    private static extern IntPtr CFDataCreate(IntPtr allocator, byte[] bytes, int length);

    [DllImport(CoreFoundationFramework)]
    private static extern IntPtr CFDictionaryCreate(
        IntPtr allocator,
        IntPtr[] keys,
        IntPtr[] values,
        int numValues,
        IntPtr keyCallBacks,
        IntPtr valueCallBacks);

    [DllImport(CoreFoundationFramework)]
    private static extern void CFRelease(IntPtr cf);

    [DllImport(CoreFoundationFramework)]
    private static extern IntPtr CFDataGetBytePtr(IntPtr data);

    [DllImport(CoreFoundationFramework)]
    private static extern int CFDataGetLength(IntPtr data);

    [DllImport(SecurityFramework)]
    private static extern int SecItemAdd(IntPtr attributes, ref IntPtr result);

    [DllImport(SecurityFramework)]
    private static extern int SecItemCopyMatching(IntPtr query, ref IntPtr result);

    [DllImport(SecurityFramework)]
    private static extern int SecItemDelete(IntPtr query);
}
