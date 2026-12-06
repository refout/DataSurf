namespace DataSurf.Core.Actions;

/// <summary>
/// 查询页 / 控制台的方言切换口径：默认跟随会话 provider，可按 PG / MySQL / SQL Server 显式覆盖。
/// 解析、补全、执行路径都以解析后的方言为准；覆盖值只影响当前查询上下文，不改连接本身。
/// </summary>
public static class DialectSwitch
{
    /// <summary>本批次接入显式切换的三种方言标识。</summary>
    public static readonly IReadOnlyList<string> KnownDialects = ["postgres", "mysql", "sqlserver"];

    /// <summary>解析生效方言：覆盖值非空且可识别时用覆盖，否则回落会话 provider。</summary>
    public static string Resolve(string providerId, string? overrideDialect)
    {
        if (!string.IsNullOrWhiteSpace(overrideDialect) && IsKnown(overrideDialect))
        {
            return overrideDialect.Trim().ToLowerInvariant();
        }

        return string.IsNullOrWhiteSpace(providerId) ? "ansi" : providerId;
    }

    /// <summary>覆盖值是否落在已接入的三种方言内。</summary>
    public static bool IsKnown(string? dialectId) =>
        !string.IsNullOrWhiteSpace(dialectId)
        && KnownDialects.Contains(dialectId.Trim().ToLowerInvariant(), StringComparer.OrdinalIgnoreCase);

    /// <summary>按方言给一条可执行的方言特有探测语句，用于切换后回查解析/执行路径。</summary>
    public static string ProbeStatement(string dialectId) => dialectId switch
    {
        "mysql" => "select version();",
        "sqlserver" => "select @@version;",
        _ => "select current_setting('server_version');",
    };
}
