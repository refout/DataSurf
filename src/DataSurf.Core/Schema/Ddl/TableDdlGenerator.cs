using DataSurf.Abstractions;

namespace DataSurf.Core.Schema.Ddl;

/// <summary>按列信息拼 CREATE TABLE。只做结构还原，不导出索引、约束名和所有者。</summary>
public static class TableDdlGenerator
{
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

    public static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
