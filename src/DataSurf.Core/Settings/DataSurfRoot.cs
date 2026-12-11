using DataSurf.Core.Diagnostics;

namespace DataSurf.Core.Settings;

/// <summary>
/// 数据根目录集中解析：设置 / 连接 / 历史 / 日志 / 崩溃 / 恢复 / 审计全部落在该根下。
/// 优先级：internal 测试覆盖 &gt; 环境变量 <see cref="DataRootEnvironmentVariable"/> &gt; 平台默认 ApplicationData\DataSurf。
/// </summary>
public static class DataSurfRoot
{
    /// <summary>覆盖数据根目录的环境变量名；指向哪一层，DataSurf 配置与落盘就整体搬到哪一层。</summary>
    public const string DataRootEnvironmentVariable = "DS_DATASURF_DATA_ROOT";
    /// <summary>仅供测试覆盖数据根目录；生产环境保持 <see langword="null"/>，路径解析行为不变。</summary>
    internal static string? TestAppDataRootOverride { get; set; }

    /// <summary>
    /// 解析数据根目录。<paramref name="storeOverride"/> 为单存储内部测试覆盖（保留既有接缝），
    /// 优先级低于 <see cref="TestAppDataRootOverride"/>；内部覆盖按旧布局在其下再挂 <c>DataSurf</c> 子目录。
    /// </summary>
    public static string ResolveRoot(string? storeOverride = null)
    {
        if (!string.IsNullOrWhiteSpace(storeOverride))
        {
            return EnsureCreated(storeOverride);
        }

        if (!string.IsNullOrWhiteSpace(TestAppDataRootOverride))
        {
            return EnsureCreated(Path.Combine(TestAppDataRootOverride, "DataSurf"));
        }

        var env = Environment.GetEnvironmentVariable(DataRootEnvironmentVariable);
        if (TryResolveEnv(env, out var resolved))
        {
            return EnsureCreated(resolved);
        }

        return EnsureCreated(DefaultRoot());
    }

    /// <summary>
    /// 供日志目录在不重复校验、不再回写告警的前提下解析根；避免解析器记日志与日志目录解析互相递归。
    /// </summary>
    internal static string ResolveLogRoot(string? storeOverride)
    {
        if (!string.IsNullOrWhiteSpace(storeOverride))
        {
            return EnsureCreated(storeOverride);
        }

        if (!string.IsNullOrWhiteSpace(TestAppDataRootOverride))
        {
            return EnsureCreated(Path.Combine(TestAppDataRootOverride, "DataSurf"));
        }

        var env = Environment.GetEnvironmentVariable(DataRootEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(env))
        {
            return EnsureCreated(Path.GetFullPath(env));
        }

        return EnsureCreated(DefaultRoot());
    }

    /// <summary>解析根下的子目录完整路径。</summary>
    public static string ResolveSubFolder(string name) => Path.Combine(ResolveRoot(), name);

    private static bool TryResolveEnv(string? candidate, out string resolved)
    {
        resolved = string.Empty;
        if (string.IsNullOrWhiteSpace(candidate))
        {
            Log.Warn("data-root", "env-root-empty", "环境变量 DS_DATASURF_DATA_ROOT 为空，回退默认数据根");
            return false;
        }

        try
        {
            var full = Path.GetFullPath(candidate);
            if (File.Exists(full))
            {
                Log.Warn("data-root", "env-root-is-file", "环境变量指向文件而非目录，回退默认数据根");
                return false;
            }

            if (full.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            {
                Log.Warn("data-root", "env-root-invalid-chars", "环境变量含非法路径字符，回退默认数据根");
                return false;
            }

            resolved = full;
            return true;
        }
        catch (Exception ex)
        {
            Log.Warn("data-root", "env-root-invalid", "环境变量路径解析失败，回退默认数据根：" + ex.Message);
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

    private static string EnsureCreated(string root)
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
}
