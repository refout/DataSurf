namespace DataSurf.Core.Connections.Secrets;

/// <summary>按当前平台挑选安全存储后端；实例进程内缓存。</summary>
internal static class SecretStoreFactory
{
    private static readonly Lazy<ISecretStore> Instance = new(Create);

    /// <summary>进程内默认安全存储后端。</summary>
    public static ISecretStore Default => Instance.Value;

    private static ISecretStore Create()
    {
        if (OperatingSystem.IsWindows())
        {
            return new WindowsDpapiSecretStore();
        }

        if (OperatingSystem.IsMacOS())
        {
            return new MacKeychainSecretStore();
        }

        if (OperatingSystem.IsLinux())
        {
            return new LinuxSecretServiceSecretStore();
        }

        return new UnavailableSecretStore("unsupported-platform");
    }
}
