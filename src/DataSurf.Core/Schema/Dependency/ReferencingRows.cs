using DataSurf.Abstractions;
using DataSurf.Core.Sql;

namespace DataSurf.Core.Schema.Dependency;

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
    /// <summary>
    /// 该方言是否有可用的外键目录查询。PostgreSQL 与 SQLite 实现了；mysql/sqlserver 等其它库必须显式返回不支持，
    /// 不能拿 pg_constraint 或 pragma 目录去别的库上碰运气。ansi 是 PG 连接回落的通用方言，仍走 PG 目录。
    /// </summary>
    public static bool SupportsCatalog(ISqlDialect? dialect) =>
        dialect?.Id is "ansi" or "postgres" or "sqlite";

    /// <summary>反向引用目录查询；方言不支持时返回 null。</summary>
    public static string? CatalogSqlFor(string schema, string table, ISqlDialect? dialect = null)
    {
        if (!SupportsCatalog(dialect))
        {
            return null;
        }

        return dialect!.Id switch
        {
            "sqlite" => SqliteSqlFor(schema, table),
            _ => SqlFor(schema, table),
        };
    }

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

    /// <summary>
    /// SQLite 目录：pragma_foreign_key_list 是表值函数，按子表名返回该表的外键列。
    /// 六列与 PostgreSQL 目录一致：约束名、schema、子表、子列、父列、序号；
    /// 约束名按“子表#pragma id”合成，schema 固定 main，组合外键按 seq 保序。
    /// </summary>
    public static string SqliteSqlFor(string schema, string table) =>
        $"""
        select m.name || '#' || p.id,
               {CopyAsSql.Literal(schema)},
               m.name,
               p."from",
               p."to",
               p.seq
        from sqlite_master m
        join pragma_foreign_key_list(m.name) p
        where m.type = 'table'
          and p."table" = {CopyAsSql.Literal(table)}
        order by m.name, p.id, p.seq
        """;

    /// <summary>把目录查询结果按外键约束分组，还原成子表、子列与被引用父列清单。</summary>
    /// <param name="result">目录查询返回的结果集。</param>
    /// <returns>按模式、表名、约束名排序的反向外键清单；列数不足时返回空。</returns>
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
        int limit = 200,
        ISqlDialect? dialect = null)
    {
        if (foreignKey.Columns.Count == 0 || foreignKey.Columns.Count != foreignKey.ReferencedColumns.Count)
        {
            return null;
        }

        dialect ??= new AnsiSqlDialect();
        var conditions = new List<string>();
        for (var i = 0; i < foreignKey.Columns.Count; i++)
        {
            if (!parentValues.TryGetValue(foreignKey.ReferencedColumns[i], out var value))
            {
                return null;
            }

            conditions.Add(dialect.Quote(foreignKey.Columns[i]) + " = " + CopyAsSql.Literal(value));
        }

        var body = "select * from "
                   + dialect.Quote(foreignKey.Schema)
                   + "."
                   + dialect.Quote(foreignKey.Table)
                   + " where "
                   + string.Join(" and ", conditions);
        return dialect.Page(body, limit, 0) + ";";
    }

    /// <summary>生成外键在界面上的展示标签：模式.表 (子列) · 约束名。</summary>
    /// <param name="foreignKey">反向外键描述。</param>
    /// <returns>可读标签文本。</returns>
    public static string Label(ReferencingForeignKey foreignKey) =>
        foreignKey.Schema + "." + foreignKey.Table + " (" + string.Join(", ", foreignKey.Columns) + ") · " + foreignKey.Name;
}
