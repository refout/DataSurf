namespace DataSurf.Core.Settings;

/// <summary>
/// 数据根目录集中解析：设置 / 连接 / 历史 / 日志 / 崩溃 / 恢复 / 审计全部落在该根下。
/// 优先级：internal 测试覆盖 &gt; 环境变量 <see cref="DataRootEnvironmentVariable"/> &gt; 平台默认 ApplicationData\DataSurf。
/// </summary>
/// <remarks>
/// 职责拆分：解析只返回路径，不建目录、不写盘、不触发日志落盘；需要落盘的调用方在写文件前显式调
/// <see cref="EnsureRoot"/>。纯解析路径上不回写告警日志，避免「解析日志根 → 写日志 → 再解析日志根」互相递归。
/// </remarks>
public static class DataSurfRoot
{
    /// <summary>覆盖数据根目录的环境变量名；指向哪一层，DataSurf 配置与落盘就整体搬到哪一层。</summary>
    public const string DataRootEnvironmentVariable = "DS_DATASURF_DATA_ROOT";
    /// <summary>仅供测试覆盖数据根目录；生产环境保持 <see langword="null"/>，路径解析行为不变。</summary>
    internal static string? TestAppDataRootOverride { get; set; }

    /// <summary>
    /// 纯解析数据根目录：不建目录、不写盘。<paramref name="storeOverride"/> 为单存储内部测试覆盖（保留既有接缝），
    /// 优先级低于 <see cref="TestAppDataRootOverride"/>；内部覆盖按旧布局在其下再挂 <c>DataSurf</c> 子目录。
    /// </summary>
    public static string ResolveRoot(string? storeOverride = null) => ResolvePure(storeOverride);

    /// <summary>
    /// 纯解析日志根目录；语义同 <see cref="ResolveRoot"/>，不建目录、不写盘。
    /// </summary>
    internal static string ResolveLogRoot(string? storeOverride) => ResolvePure(storeOverride);

    /// <summary>纯解析根下的子目录完整路径；不建目录。</summary>
    public static string ResolveSubFolder(string name) => Path.Combine(ResolveRoot(), name);

    /// <summary>
    /// 显式确保数据根目录存在；写文件前调用。建目录失败不阻断，落盘时由各存储记错误。
    /// </summary>
    public static string EnsureRoot(string root)
    {
        try
        {
            Directory.CreateDirectory(root);
        }
        catch (IOException)
        {
            // 建目录失败不阻断；落盘时由各存储记错误
        }
        catch (UnauthorizedAccessException)
        {
            // 无权限建目录同上
        }

        return root;
    }

    private static string ResolvePure(string? storeOverride)
    {
        if (!string.IsNullOrWhiteSpace(storeOverride))
        {
            return storeOverride;
        }

        if (!string.IsNullOrWhiteSpace(TestAppDataRootOverride))
        {
            return Path.Combine(TestAppDataRootOverride, "DataSurf");
        }

        var env = Environment.GetEnvironmentVariable(DataRootEnvironmentVariable);
        if (TryResolveEnv(env, out var resolved))
        {
            return resolved;
        }

        return DefaultRoot();
    }

    private static bool TryResolveEnv(string? candidate, out string resolved)
    {
        resolved = string.Empty;
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        try
        {
            var full = Path.GetFullPath(candidate);
            if (File.Exists(full))
            {
                return false;
            }

            if (full.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            {
                return false;
            }

            resolved = full;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string DefaultRoot()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrEmpty(appData))
        {
            appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
        }

        return Path.Combine(appData, "DataSurf");
    }
}
