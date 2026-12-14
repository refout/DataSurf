using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>
/// 驱动只读信息：名称 + 版本。版本从已加载程序集的 <see cref="AssemblyName.Version"/> 读取，
/// 不手写常量；程序集尚未加载（例如 AOT 裁剪掉某 provider）时只显示驱动名，不伪造版本号、不显示「未知」。
/// </summary>
internal static class DriverInfo
{
    private static readonly Dictionary<string, (string Name, string[] Assemblies)> Catalog =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["postgres"] = ("PostgreSQL", new[] { "Npgsql" }),
            ["postgresql"] = ("PostgreSQL", new[] { "Npgsql" }),
            ["mysql"] = ("MySqlConnector", new[] { "MySqlConnector" }),
            ["sqlserver"] = ("Microsoft.Data.SqlClient", new[] { "Microsoft.Data.SqlClient" }),
            ["mssql"] = ("Microsoft.Data.SqlClient", new[] { "Microsoft.Data.SqlClient" }),
            ["sqlite"] = ("Microsoft.Data.Sqlite", new[] { "Microsoft.Data.Sqlite" }),
            ["redis"] = ("StackExchange.Redis", new[] { "StackExchange.Redis" }),
        };

    /// <summary>生成 General 底部只读行文案，形如 <c>PostgreSQL 8.0</c>；读不到版本时只返回 <c>PostgreSQL</c>。</summary>
    public static string Describe(string providerId)
    {
        if (!Catalog.TryGetValue(providerId, out var entry))
        {
            return ProviderLabel(providerId);
        }

        var version = ResolveVersion(entry.Assemblies);
        return version is null ? entry.Name : entry.Name + " " + version;
    }

    /// <summary>自检用：返回驱动显示名；未登记的 provider 返回原样 id。</summary>
    public static string DriverName(string providerId) =>
        Catalog.TryGetValue(providerId, out var entry) ? entry.Name : ProviderLabel(providerId);

    /// <summary>
    /// 按当前 provider 解析真实驱动元数据：版本与文件路径取自已加载程序集；
    /// 程序集未加载时对应字段为 null，展示层回落「未知」。
    /// </summary>
    public static DriverInfoDescriptor Resolve(string providerId)
    {
        if (!Catalog.TryGetValue(providerId, out var entry))
        {
            return new DriverInfoDescriptor(ProviderLabel(providerId), null, null, null);
        }

        var assembly = FindAssembly(entry.Assemblies);
        if (assembly is null)
        {
            return new DriverInfoDescriptor(entry.Name, null, null, null);
        }

        var version = assembly.GetName().Version;
        var versionText = version is null ? null : version.Major + "." + version.Minor;
        var location = TryGetLocation(assembly);
        bool? builtIn = location is null
            ? null
            : location.StartsWith(AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase);

        return new DriverInfoDescriptor(entry.Name, versionText, location, builtIn);
    }

    /// <summary>生成含版本 / 文件路径 / 内置来源的完整只读行文案；取不到的字段回落「未知」。</summary>
    public static string DescribeFull(string providerId)
    {
        var descriptor = Resolve(providerId);
        if (Catalog.ContainsKey(providerId) && descriptor.Version is null && descriptor.AssemblyFile is null && descriptor.BuiltIn is null)
        {
            return descriptor.DriverName;
        }

        var version = descriptor.Version ?? Ui.T("Connect Dialog Driver Unknown");
        var file = descriptor.AssemblyFile ?? Ui.T("Connect Dialog Driver Unknown");
        var builtIn = descriptor.BuiltIn switch
        {
            true => Ui.T("Connect Dialog Driver BuiltIn"),
            false => Ui.T("Connect Dialog Driver External"),
            null => Ui.T("Connect Dialog Driver Unknown"),
        };

        return $"{descriptor.DriverName} {version} · {file} · {builtIn}";
    }

    private static string? ResolveVersion(string[] assemblyNames)
    {
        var assembly = FindAssembly(assemblyNames);
        var version = assembly?.GetName().Version;
        return version is null ? null : version.Major + "." + version.Minor;
    }

    [UnconditionalSuppressMessage(
        "SingleFile",
        "IL3000",
        Justification = "NativeAOT/single-file embeds the driver assembly; an empty Location is treated as unknown instead of inventing a path.")]
    private static string? TryGetLocation(Assembly assembly)
    {
        var location = assembly.Location;
        return string.IsNullOrWhiteSpace(location) ? null : location;
    }

    private static Assembly? FindAssembly(string[] assemblyNames)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            var name = assembly.GetName().Name;
            if (name is null)
            {
                continue;
            }

            if (assemblyNames.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                return assembly;
            }
        }

        return null;
    }

    private static string ProviderLabel(string providerId) => providerId.ToLowerInvariant() switch
    {
        "postgres" or "postgresql" => "PostgreSQL",
        "sqlite" => "SQLite",
        "mysql" => "MySQL",
        "sqlserver" or "mssql" => "SQL Server",
        "redis" => "Redis",
        _ => providerId,
    };
}

/// <summary>驱动真实元数据快照；取不到的字段为 null，展示层统一回落「未知」。</summary>
/// <param name="DriverName">驱动显示名（取自目录，不随程序集加载状态变化）。</param>
/// <param name="Version">已加载程序集的 Major.Minor 版本；未加载为 null。</param>
/// <param name="AssemblyFile">驱动程序集文件路径；未加载或位置不可得为 null。</param>
/// <param name="BuiltIn">程序集位于应用基目录内为内置；外部目录为外部；位置不可得为 null。</param>
internal sealed record DriverInfoDescriptor(
    string DriverName,
    string? Version,
    string? AssemblyFile,
    bool? BuiltIn);
