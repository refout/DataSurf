using DataSurf.Abstractions;

namespace DataSurf.Core.Schema.Ddl;

/// <summary>按列信息拼 INSERT 模板；identity 列跳过，非空列按类型给占位值。</summary>
public static class InsertTemplateGenerator
{
    public static string Create(string schema, string table, IReadOnlyList<ColumnInfo> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        var writable = columns
            .Where(static column => !column.IsIdentity)
            .OrderBy(static column => column.Ordinal)
            .ToArray();
        if (writable.Length == 0)
        {
            throw new ArgumentException("没有可插入的列", nameof(columns));
        }

        var names = string.Join(", ", writable.Select(static column => TableDdlGenerator.Quote(column.Name)));
        var values = string.Join(", ", writable.Select(static column =>
            column.Nullable ? "null" : Placeholder(column.TypeName)));
        return "insert into " + TableDdlGenerator.Quote(schema) + "." + TableDdlGenerator.Quote(table)
               + " (" + names + ")\nvalues (" + values + ");";
    }

    public static string Placeholder(string typeName)
    {
        var type = typeName.ToLowerInvariant();
        if (type.Contains("bool", StringComparison.Ordinal))
        {
            return "false";
        }

        if (type.Contains("timestamp", StringComparison.Ordinal)
            || type.Contains("date", StringComparison.Ordinal)
            || type.Contains("time", StringComparison.Ordinal))
        {
            return "now()";
        }

        if (type.Contains("int", StringComparison.Ordinal)
            || type.Contains("numeric", StringComparison.Ordinal)
            || type.Contains("decimal", StringComparison.Ordinal)
            || type.Contains("real", StringComparison.Ordinal)
            || type.Contains("double", StringComparison.Ordinal)
            || type.Contains("serial", StringComparison.Ordinal))
        {
            return "0";
        }

        return "''";
    }
}
