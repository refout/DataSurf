using DataSurf.Abstractions;

namespace DataSurf.Core.Schema.Ddl;

/// <summary>按列信息拼 CREATE TABLE。只做结构还原，不导出索引、约束名和所有者。</summary>
public static class TableDdlGenerator
{
    /// <summary>按列信息还原 CREATE TABLE 语句，带默认值、可空性与主键；不导出索引、约束名和所有者。</summary>
    /// <param name="schema">所在模式。</param>
    /// <param name="table">表名。</param>
    /// <param name="columns">表列元数据。</param>
    /// <param name="dialect">引用标识符的方言；为空时按 ANSI 双引号处理。</param>
    /// <param name="qualifySchema">目标名是否带模式前缀。</param>
    /// <returns>CREATE TABLE 语句文本。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="columns"/> 为 <see langword="null"/>。</exception>
    /// <exception cref="ArgumentException">列清单为空。</exception>
    public static string CreateTable(
        string schema,
        string table,
        IReadOnlyList<ColumnInfo> columns,
        ISqlDialect? dialect = null,
        bool qualifySchema = true)
    {
        ArgumentNullException.ThrowIfNull(columns);
        if (columns.Count == 0)
        {
            throw new ArgumentException("没有列信息，无法生成 DDL", nameof(columns));
        }

        dialect ??= new AnsiSqlDialect();
        var targetName = qualifySchema && !string.IsNullOrWhiteSpace(schema)
            ? dialect.Quote(schema) + "." + dialect.Quote(table)
            : dialect.Quote(table);
        var lines = columns
            .OrderBy(static column => column.Ordinal)
            .Select(column =>
            {
                var line = "    " + dialect.Quote(column.Name) + " " + column.TypeName;
                if (column.IsIdentity)
                {
                    line += dialect.IdentitySuffix(column.TypeName);
                }
                else if (!string.IsNullOrWhiteSpace(column.DefaultValue))
                {
                    line += " default " + column.DefaultValue;
                }

                if (!column.Nullable)
                {
                    line += " not null";
                }

                return line;
            })
            .ToList();

        var keys = columns
            .Where(static column => column.IsPrimaryKey)
            .OrderBy(static column => column.Ordinal)
            .Select(column => dialect.Quote(column.Name))
            .ToArray();
        if (keys.Length > 0)
        {
            lines.Add("    primary key (" + string.Join(", ", keys) + ")");
        }

        return "create table " + targetName + " (\n"
               + string.Join(",\n", lines) + "\n);";
    }

    /// <summary>把标识符按 ANSI 双引号口径引用，内部双引号翻倍转义。</summary>
    /// <param name="identifier">原始标识符。</param>
    /// <returns>加引号后的标识符。</returns>
    public static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
