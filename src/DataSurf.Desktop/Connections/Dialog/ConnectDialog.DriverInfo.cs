using System.Reflection;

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

    private static string? ResolveVersion(string[] assemblyNames)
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
                var version = assembly.GetName().Version;
                return version is null ? null : version.Major + "." + version.Minor;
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
