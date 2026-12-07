using DataSurf.Abstractions;

namespace DataSurf.Desktop.Connections.Wizard;

/// <summary>
/// 新建数据源向导的纯逻辑：provider 排序、连接名校验、必填项口径；不碰 UI，便于在 Ui.Tests 里断言。
/// </summary>
internal static class NewDataSourceWizardModel
{
    private static readonly string[] PreferredOrder = ["postgres", "mysql", "sqlserver", "sqlite", "redis"];

    /// <summary>向导里 provider 的展示顺序：常见服务端库在前，其余按名称排序。</summary>
    public static IReadOnlyList<ProviderDescriptor> OrderProviders(IEnumerable<ProviderDescriptor> providers)
    {
        return providers
            .OrderBy(static provider => Array.IndexOf(PreferredOrder, provider.Id.ToLowerInvariant()))
            .ThenBy(static provider => provider.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>连接名校验：空名 / 重名返回提示文案；通过返回 null。</summary>
    public static string? ValidateName(string? name, IReadOnlyList<string> existingNames)
    {
        var trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return "给数据源起个名字";
        }

        return existingNames.Any(existing => existing.Equals(trimmed, StringComparison.OrdinalIgnoreCase))
            ? "已有同名连接“" + trimmed + "”，换个名字或先删除原连接"
            : null;
    }

    /// <summary>该 provider 连接是否需要主机地址（SQLite 用文件路径，其余服务端库填主机/库/用户）。</summary>
    public static bool RequiresHost(string providerId) =>
        !providerId.Equals("sqlite", StringComparison.OrdinalIgnoreCase);

    /// <summary>向导驱动列表里每个 provider 的说明文案。</summary>
    public static string Description(string providerId) => providerId.ToLowerInvariant() switch
    {
        "postgres" => "PostgreSQL 服务端库",
        "mysql" => "MySQL / MariaDB 服务端库",
        "sqlserver" => "SQL Server 服务端库",
        "sqlite" => "本机 SQLite 数据库文件",
        "redis" => "Redis 缓存库",
        _ => providerId,
    };
}
