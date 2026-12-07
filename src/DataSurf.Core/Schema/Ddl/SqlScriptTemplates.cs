using DataSurf.Abstractions;
using DataSurf.Core.Schema.Diff;

namespace DataSurf.Core.Schema.Ddl;

/// <summary>
/// 对象节点右键「SQL 脚本」生成：按当前对象与方言出 SELECT / INSERT / UPDATE / DELETE 模板原文。
/// 引号、占位值都走 <see cref="ISqlDialect"/> 与 <see cref="InsertTemplateGenerator"/>，
/// 不在桌面层写死方言字符；生成文本可直接粘进控制台执行。
/// </summary>
public static class SqlScriptTemplates
{
    /// <summary>一次出四类模板；键列进 WHERE，identity 列不进 INSERT/UPDATE 的 SET。</summary>
    public static IReadOnlyDictionary<string, string> All(
        ISqlDialect dialect,
        string container,
        string table,
        IReadOnlyList<ColumnInfo> columns)
    {
        ArgumentNullException.ThrowIfNull(dialect);
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        ArgumentNullException.ThrowIfNull(columns);

        var qualified = SchemaActions.QuoteQualified(dialect, container, table);
        var ordered = columns.OrderBy(static column => column.Ordinal).ToArray();
        var keyColumns = ordered.Where(static column => column.IsPrimaryKey).ToArray();
        var writable = ordered.Where(static column => !column.IsIdentity).ToArray();

        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["select"] = Select(dialect, qualified, ordered),
            ["insert"] = Insert(dialect, qualified, writable),
            ["update"] = Update(dialect, qualified, writable, keyColumns),
            ["delete"] = Delete(dialect, qualified, keyColumns),
        };
        return result;
    }

    /// <summary>SELECT 模板：列出全部列；拿不到列清单时退化为 *。</summary>
    public static string Select(ISqlDialect dialect, string qualified, IReadOnlyList<ColumnInfo> columns)
    {
        var projection = columns.Count == 0
            ? "*"
            : string.Join(", ", columns.Select(column => dialect.Quote(column.Name)));
        return "select " + projection + " from " + qualified + ";";
    }

    /// <summary>INSERT 模板：跳过 identity 列；非空列按类型给占位值，可空列给 null。</summary>
    public static string Insert(ISqlDialect dialect, string qualified, IReadOnlyList<ColumnInfo> writable)
    {
        if (writable.Count == 0)
        {
            return "insert into " + qualified + " /* 无普通列 */;";
        }

        var names = string.Join(", ", writable.Select(column => dialect.Quote(column.Name)));
        var values = string.Join(", ", writable.Select(column =>
            column.Nullable ? "null" : InsertTemplateGenerator.Placeholder(column.TypeName)));
        return "insert into " + qualified + " (" + names + ")\nvalues (" + values + ");";
    }

    /// <summary>UPDATE 模板：SET 普通可写列；有主键按主键定位，否则退化为 1=0 防止误改全表。</summary>
    public static string Update(
        ISqlDialect dialect,
        string qualified,
        IReadOnlyList<ColumnInfo> writable,
        IReadOnlyList<ColumnInfo> keyColumns)
    {
        var setColumns = writable.Where(static column => !column.IsPrimaryKey).ToArray();
        var set = setColumns.Length == 0
            ? string.Empty
            : " set " + string.Join(", ", setColumns.Select(column =>
                dialect.Quote(column.Name) + " = " +
                (column.Nullable ? "null" : InsertTemplateGenerator.Placeholder(column.TypeName))));
        return "update " + qualified + set + Where(dialect, keyColumns);
    }

    /// <summary>DELETE 模板：有主键按主键定位；没有主键先给 1=0，避免一句清空整张表。</summary>
    public static string Delete(ISqlDialect dialect, string qualified, IReadOnlyList<ColumnInfo> keyColumns) =>
        "delete from " + qualified + Where(dialect, keyColumns);

    private static string Where(ISqlDialect dialect, IReadOnlyList<ColumnInfo> keyColumns)
    {
        if (keyColumns.Count == 0)
        {
            return " where 1=0;";
        }

        var conditions = string.Join(" and ", keyColumns.Select(column =>
            dialect.Quote(column.Name) + " = " + InsertTemplateGenerator.Placeholder(column.TypeName)));
        return " where " + conditions + ";";
    }
}
