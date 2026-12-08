using DataSurf.Abstractions;

namespace DataSurf.Core.Connections;

/// <summary>
/// 树上「数据库筛选」浮层的单条勾选项：库名、是否当前默认库、是否勾选。
/// </summary>
public sealed record DatabaseScopeEntry(string Name, bool IsDefaultDatabase, bool IsChecked);

/// <summary>
/// 数据库勾选集合与 <see cref="ConnectionProfile.SchemasPattern"/> 表达式之间的互转。
/// <para>
/// 表达式口径与数据源对话框「架构页」共享同一份 <see cref="ConnectionProfile.SchemasPattern"/>：
/// 空 / null 表示未设置（显示全部）；非空时按 <c>,</c>、<c>|</c>、<c>;</c> 切段，
/// 段内 <c>db:schema</c> 形式取冒号前的库名。通配段（<c>*</c>、<c>@</c>、<c>*:*</c>）按全部勾选处理。
/// </para>
/// </summary>
public static class DatabaseScopeSelection
{
    /// <summary>由全量库名、当前默认库与既有表达式构建勾选项列表。</summary>
    public static IReadOnlyList<DatabaseScopeEntry> Build(
        IReadOnlyList<string> allDatabases,
        string? currentDatabase,
        string? schemasPattern)
    {
        var checkedSet = ParseChecked(schemasPattern);
        var allChecked = checkedSet is null;
        return allDatabases
            .Select(name => new DatabaseScopeEntry(
                name,
                IsDefault(name, currentDatabase),
                allChecked || checkedSet!.Contains(name)))
            .ToArray();
    }

    /// <summary>把勾选集合序列化回架构模式表达式；全部勾选（或全不勾选）落 null，即未设置。</summary>
    public static string? Serialize(IReadOnlyList<DatabaseScopeEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var checkedNames = entries
            .Where(entry => entry.IsChecked)
            .Select(entry => entry.Name)
            .ToArray();

        if (checkedNames.Length == 0 || checkedNames.Length == entries.Count)
        {
            return null;
        }

        return string.Join(",", checkedNames);
    }

    private static HashSet<string>? ParseChecked(string? pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return null;
        }

        var tokens = pattern.Split(new[] { ',', '|', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var checkedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var wildcard = false;

        foreach (var token in tokens)
        {
            var trimmed = token.Trim();
            if (trimmed is "*" or "@" or "*:*")
            {
                wildcard = true;
                continue;
            }

            var colon = trimmed.IndexOf(':');
            var dbName = colon >= 0 ? trimmed[..colon] : trimmed;
            dbName = dbName.Trim('{', '}', '*', '@', ' ', '"');
            if (dbName.Length > 0)
            {
                checkedSet.Add(dbName);
            }
        }

        return wildcard ? null : checkedSet;
    }

    private static bool IsDefault(string database, string? currentDatabase) =>
        currentDatabase is not null
        && database.Equals(currentDatabase, StringComparison.OrdinalIgnoreCase);
}
