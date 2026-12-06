using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Windows;
/// <summary>对象检索命中：表 / 视图 / 例程本体，或挂在某张表上的列。</summary>
internal sealed record ObjectSearchEntry(string Schema, string Name, string Kind, string? Column, string Detail)
{
    public string Qualified => string.IsNullOrEmpty(Schema) ? Name : Schema + "." + Name;
}

/// <summary>
/// 当前库的对象检索索引：跨 schema 拉取表、视图、例程与列名，
/// 检索只在内存里做模糊匹配，不为搜索回扫数据库。
/// </summary>
internal static class ObjectSearchCatalog
{
    private static readonly string[] TableKinds = { "table", "view" };

    /// <summary>按会话元数据建索引；某个 schema 读取失败时跳过该 schema，不整体作废。</summary>
    public static async Task<IReadOnlyList<ObjectSearchEntry>> LoadAsync(
        IDbSession session,
        CancellationToken cancellationToken)
    {
        var entries = new List<ObjectSearchEntry>();

        IReadOnlyList<ContainerInfo> containers;
        try
        {
            containers = await session.GetContainersAsync(cancellationToken);
        }
        catch (ProviderException)
        {
            return entries;
        }

        foreach (ContainerInfo container in containers)
        {
            IReadOnlyList<DbObject> objects;
            try
            {
                objects = await session.GetObjectsAsync(container.Name, cancellationToken);
            }
            catch (ProviderException)
            {
                continue;
            }

            foreach (DbObject obj in objects)
            {
                entries.Add(new ObjectSearchEntry(obj.Schema, obj.Name, obj.Kind, null, KindLabel(obj.Kind)));
                if (!TableKinds.Contains(obj.Kind, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                IReadOnlyList<ColumnInfo> columns;
                try
                {
                    columns = await session.GetColumnsAsync(obj.Schema, obj.Name, cancellationToken);
                }
                catch (ProviderException)
                {
                    continue;
                }

                foreach (ColumnInfo column in columns)
                {
                    entries.Add(new ObjectSearchEntry(obj.Schema, obj.Name, "column", column.Name, obj.Kind));
                }
            }
        }

        return entries;
    }

    /// <summary>空格分词，每个词都要出现在 schema、对象名、列名或类型里；按相关度排序。</summary>
    public static IReadOnlyList<ObjectSearchEntry> Filter(
        IReadOnlyList<ObjectSearchEntry> entries,
        string query)
    {
        var tokens = (query ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0)
        {
            return entries;
        }

        return entries
            .Where(entry => tokens.All(token => Matches(entry, token)))
            .OrderByDescending(entry => Score(entry, tokens))
            .ThenBy(entry => entry.Qualified, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static bool Matches(ObjectSearchEntry entry, string token)
    {
        return entry.Name.Contains(token, StringComparison.OrdinalIgnoreCase)
            || entry.Schema.Contains(token, StringComparison.OrdinalIgnoreCase)
            || (entry.Column?.Contains(token, StringComparison.OrdinalIgnoreCase) ?? false)
            || entry.Kind.Contains(token, StringComparison.OrdinalIgnoreCase);
    }

    private static int Score(ObjectSearchEntry entry, string[] tokens)
    {
        var score = 0;
        foreach (string token in tokens)
        {
            if (entry.Name.StartsWith(token, StringComparison.OrdinalIgnoreCase))
            {
                score += 3;
            }
            else if (entry.Name.Contains(token, StringComparison.OrdinalIgnoreCase))
            {
                score += 2;
            }
            else if (entry.Schema.Contains(token, StringComparison.OrdinalIgnoreCase)
                     || (entry.Column?.Contains(token, StringComparison.OrdinalIgnoreCase) ?? false))
            {
                score += 1;
            }
        }

        return entry.Column is null ? score : score - 1;
    }

    private static string KindLabel(string kind) => kind switch
    {
        "table" => "表",
        "view" => "视图",
        "function" => "函数",
        "procedure" => "存储过程",
        "sequence" => "序列",
        "trigger" => "触发器",
        "domain" => "域类型",
        "type" => "类型",
        _ => kind,
    };
}
