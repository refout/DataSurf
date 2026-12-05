using System.Text;
using DataSurf.Abstractions;
using DataSurf.Core.Sql;

namespace DataSurf.Core.Schema;

/// <summary>一条指向当前表的外键：子表、子表列、被引用的父表列。</summary>
public sealed record ReferencingForeignKey(
    string Name,
    string Schema,
    string Table,
    IReadOnlyList<string> Columns,
    IReadOnlyList<string> ReferencedColumns);

/// <summary>
/// 反向引用：找出哪些子表通过外键指向当前表，并按当前行的键值生成查询。
/// 只做 PostgreSQL 目录查询和 SQL 文本生成，不执行。
/// </summary>
public static class ReferencingRows
{
    /// <summary>按外键约束 + 列顺序展开，一行一对列，方便分组。</summary>
    public static string SqlFor(string schema, string table) =>
        """
        select con.conname,
               n.nspname,
               c.relname,
               a.attname,
               fa.attname,
               k.ord
        from pg_constraint con
        join pg_class c on c.oid = con.conrelid
        join pg_namespace n on n.oid = c.relnamespace
        join pg_class fc on fc.oid = con.confrelid
        join pg_namespace fn on fn.oid = fc.relnamespace
        join lateral unnest(con.conkey, con.confkey) with ordinality as k(attnum, fattnum, ord) on true
        join pg_attribute a on a.attrelid = con.conrelid and a.attnum = k.attnum
        join pg_attribute fa on fa.attrelid = con.confrelid and fa.attnum = k.fattnum
        where con.contype = 'f'
          and fn.nspname = 
        """ + CopyAsSql.Literal(schema) + "\n  and fc.relname = " + CopyAsSql.Literal(table) + "\norder by con.conname, k.ord";

    public static IReadOnlyList<ReferencingForeignKey> Parse(QueryResult result)
    {
        if (result.Columns.Count < 6)
        {
            return Array.Empty<ReferencingForeignKey>();
        }

        var grouped = new Dictionary<string, (string Schema, string Table, List<string> Columns, List<string> Referenced)>(StringComparer.Ordinal);
        foreach (var row in result.Rows)
        {
            var name = row[0]?.ToString() ?? string.Empty;
            if (name.Length == 0)
            {
                continue;
            }

            if (!grouped.TryGetValue(name, out var entry))
            {
                entry = (
                    row[1]?.ToString() ?? string.Empty,
                    row[2]?.ToString() ?? string.Empty,
                    new List<string>(),
                    new List<string>());
                grouped[name] = entry;
            }

            entry.Columns.Add(row[3]?.ToString() ?? string.Empty);
            entry.Referenced.Add(row[4]?.ToString() ?? string.Empty);
        }

        return grouped
            .Select(pair => new ReferencingForeignKey(
                pair.Key,
                pair.Value.Schema,
                pair.Value.Table,
                pair.Value.Columns,
                pair.Value.Referenced))
            .OrderBy(fk => fk.Schema, StringComparer.Ordinal)
            .ThenBy(fk => fk.Table, StringComparer.Ordinal)
            .ThenBy(fk => fk.Name, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>按当前行的父键值生成“查子表引用行”的 SELECT；缺值返回 null。</summary>
    public static string? SelectFor(
        ReferencingForeignKey foreignKey,
        IReadOnlyDictionary<string, object?> parentValues,
        int limit = 200)
    {
        if (foreignKey.Columns.Count == 0 || foreignKey.Columns.Count != foreignKey.ReferencedColumns.Count)
        {
            return null;
        }

        var conditions = new List<string>();
        for (var i = 0; i < foreignKey.Columns.Count; i++)
        {
            if (!parentValues.TryGetValue(foreignKey.ReferencedColumns[i], out var value))
            {
                return null;
            }

            conditions.Add(CopyAsSql.Quote(foreignKey.Columns[i]) + " = " + CopyAsSql.Literal(value));
        }

        var builder = new StringBuilder();
        builder.Append("select * from ")
            .Append(CopyAsSql.Quote(foreignKey.Schema))
            .Append('.')
            .Append(CopyAsSql.Quote(foreignKey.Table))
            .Append(" where ")
            .Append(string.Join(" and ", conditions))
            .Append(" limit ")
            .Append(limit)
            .Append(';');
        return builder.ToString();
    }

    public static string Label(ReferencingForeignKey foreignKey) =>
        foreignKey.Schema + "." + foreignKey.Table + " (" + string.Join(", ", foreignKey.Columns) + ") · " + foreignKey.Name;
}
