using System.Text;
using DataSurf.Abstractions;

namespace DataSurf.Core.Schema.Diff;

/// <summary>一侧库里的一张表：列与索引的当前状态。</summary>
public sealed record TableSnapshot(
    string Schema,
    string Name,
    IReadOnlyList<ColumnInfo> Columns,
    IReadOnlyList<IndexInfo> Indexes);

/// <summary>结构差异的归属方向。</summary>
public enum SchemaDiffKind
{
    /// <summary>仅左侧库存在。</summary>
    LeftOnly,

    /// <summary>仅右侧库存在。</summary>
    RightOnly,

    /// <summary>两侧都存在，但列或索引状态不同。</summary>
    Changed,
}

/// <summary>两侧库之间的一条结构差异：所属模式、对象名、对象类别、方向与明细说明。</summary>
/// <param name="Schema">对象所在模式。</param>
/// <param name="Object">对象名。</param>
/// <param name="Kind">对象类别，如表、列、索引。</param>
/// <param name="Direction">差异归属方向。</param>
/// <param name="Details">逐条差异说明。</param>
public sealed record SchemaDifference(
    string Schema,
    string Object,
    string Kind,
    SchemaDiffKind Direction,
    IReadOnlyList<string> Details);

/// <summary>
/// 两个库的结构比较。只读两侧元数据，脚本只从左侧往右侧补，
/// 不生成删除语句，也不执行。
/// </summary>
public static class SchemaCompare
{
    /// <summary>遍历会话可见的模式与表，抓取列与索引，组成一侧库的结构快照。</summary>
    /// <param name="session">已连接的数据库会话。</param>
    /// <param name="cancellationToken">取消抓取的令牌。</param>
    /// <returns>表结构快照清单。</returns>
    public static async Task<IReadOnlyList<TableSnapshot>> SnapshotAsync(
        IDbSession session,
        CancellationToken cancellationToken)
    {
        var result = new List<TableSnapshot>();
        var containers = await session.GetContainersAsync(cancellationToken);
        foreach (var container in containers)
        {
            var objects = await session.GetObjectsAsync(container.Name, cancellationToken);
            foreach (var item in objects.Where(static o => o.Kind.Equals("table", StringComparison.OrdinalIgnoreCase)))
            {
                var columns = await session.GetColumnsAsync(container.Name, item.Name, cancellationToken);
                var indexes = await session.GetIndexesAsync(container.Name, item.Name, cancellationToken);
                result.Add(new TableSnapshot(container.Name, item.Name, columns, indexes));
            }
        }

        return result;
    }

    /// <summary>
    /// 比较两侧表快照，产出差异清单与“从左侧补到右侧”的脚本；不生成删除语句，也不执行。
    /// </summary>
    /// <param name="left">左侧库快照。</param>
    /// <param name="right">右侧库快照。</param>
    /// <param name="providerId">提供方标识，决定类型修改语句是否可用。</param>
    /// <returns>差异清单与补全脚本文本。</returns>
    public static (IReadOnlyList<SchemaDifference> Differences, string Script) Compare(
        IReadOnlyList<TableSnapshot> left,
        IReadOnlyList<TableSnapshot> right,
        string providerId)
    {
        var differences = new List<SchemaDifference>();
        var script = new StringBuilder();
        var leftMap = left.ToDictionary(Key, StringComparer.OrdinalIgnoreCase);
        var rightMap = right.ToDictionary(Key, StringComparer.OrdinalIgnoreCase);

        foreach (var item in left)
        {
            if (!rightMap.ContainsKey(Key(item)))
            {
                differences.Add(new SchemaDifference(item.Schema, item.Name, "表", SchemaDiffKind.LeftOnly,
                    new[] { "仅在左侧存在，脚本不生成删除" }));
            }
        }

        foreach (var item in right)
        {
            if (!leftMap.TryGetValue(Key(item), out var counterpart))
            {
                differences.Add(new SchemaDifference(item.Schema, item.Name, "表", SchemaDiffKind.RightOnly,
                    new[] { "仅在右侧存在，脚本生成建表" }));
                script.AppendLine(CreateTable(item, providerId));
                continue;
            }

            var details = new List<string>();
            var statements = new List<string>();
            CompareColumns(item, counterpart, details, statements, providerId);
            CompareIndexes(item, counterpart, details, statements);
            if (details.Count > 0)
            {
                differences.Add(new SchemaDifference(item.Schema, item.Name, "表", SchemaDiffKind.Changed, details));
                foreach (var statement in statements)
                {
                    script.AppendLine(statement + ";");
                }
            }
        }

        return (differences, script.ToString());
    }

    private static void CompareColumns(
        TableSnapshot right,
        TableSnapshot left,
        List<string> details,
        List<string> statements,
        string providerId)
    {
        var leftColumns = left.Columns.ToDictionary(column => column.Name, StringComparer.OrdinalIgnoreCase);
        var rightColumns = right.Columns.ToDictionary(column => column.Name, StringComparer.OrdinalIgnoreCase);
        var qualified = Quote(right.Schema) + "." + Quote(right.Name);

        foreach (var column in right.Columns)
        {
            if (!leftColumns.ContainsKey(column.Name))
            {
                details.Add("列 " + column.Name + "：仅右侧有（" + column.TypeName + "）");
                var add = "alter table " + qualified + " add column " + Quote(column.Name) + " " + column.TypeName;
                if (!column.Nullable)
                {
                    add += " not null";
                }

                statements.Add(add);
                continue;
            }

            var counterpart = leftColumns[column.Name];
            if (!counterpart.TypeName.Equals(column.TypeName, StringComparison.OrdinalIgnoreCase))
            {
                details.Add("列 " + column.Name + "：左 " + counterpart.TypeName + "，右 " + column.TypeName);
                if (!providerId.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
                {
                    statements.Add("alter table " + qualified + " alter column " + Quote(column.Name) + " type " + column.TypeName);
                }
            }

            if (counterpart.Nullable != column.Nullable)
            {
                details.Add("列 " + column.Name + "：可空 左 " + (counterpart.Nullable ? "是" : "否")
                            + "，右 " + (column.Nullable ? "是" : "否"));
                statements.Add("alter table " + qualified + " alter column " + Quote(column.Name)
                               + (column.Nullable ? " drop not null" : " set not null"));
            }
        }

        foreach (var column in left.Columns.Where(column => !rightColumns.ContainsKey(column.Name)))
        {
            details.Add("列 " + column.Name + "：仅左侧有（不生成删除）");
        }
    }

    private static void CompareIndexes(TableSnapshot right, TableSnapshot left, List<string> details, List<string> statements)
    {
        var leftIndexes = left.Indexes.ToDictionary(index => index.Name, StringComparer.OrdinalIgnoreCase);
        var rightIndexes = right.Indexes.ToDictionary(index => index.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var index in right.Indexes)
        {
            if (!leftIndexes.ContainsKey(index.Name))
            {
                details.Add("索引 " + index.Name + "：仅右侧有");
                statements.Add("create " + (index.IsUnique ? "unique " : string.Empty) + "index " + Quote(index.Name)
                               + " on " + Quote(right.Schema) + "." + Quote(right.Name)
                               + " (" + string.Join(", ", index.Columns.Select(Quote)) + ")");
            }
        }

        foreach (var index in left.Indexes.Where(index => !rightIndexes.ContainsKey(index.Name)))
        {
            details.Add("索引 " + index.Name + "：仅左侧有（不生成删除）");
        }
    }

    private static string CreateTable(TableSnapshot table, string providerId)
    {
        var lines = table.Columns.Select(column =>
        {
            var line = "    " + Quote(column.Name) + " " + column.TypeName;
            if (!column.Nullable)
            {
                line += " not null";
            }

            return line;
        }).ToList();
        var keys = table.Columns.Where(static column => column.IsPrimaryKey).Select(static column => Quote(column.Name)).ToArray();
        if (keys.Length > 0)
        {
            lines.Add("    primary key (" + string.Join(", ", keys) + ")");
        }

        return "create table " + Quote(table.Schema) + "." + Quote(table.Name) + " (\n"
               + string.Join(",\n", lines) + "\n);";
    }

    private static string Key(TableSnapshot table) => table.Schema + "." + table.Name;

    private static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
