using DataSurf.Abstractions;

namespace DataSurf.Core.Schema.Ddl;

/// <summary>按列信息拼 INSERT 模板；identity 列跳过，非空列按类型给占位值。</summary>
public static class InsertTemplateGenerator
{
    /// <summary>生成一张表的 INSERT 模板；identity 列跳过，可空列给 null，非空列按类型给占位值。</summary>
    /// <param name="schema">所在模式，可为空。</param>
    /// <param name="table">表名。</param>
    /// <param name="columns">表列元数据。</param>
    /// <returns>带列清单与占位值的 INSERT 语句文本。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="columns"/> 为 <see langword="null"/>。</exception>
    /// <exception cref="ArgumentException">跳过 identity 列后没有可插入列。</exception>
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

    /// <summary>按列类型名给出模板占位字面量：布尔 false、日期时间 now()、数值 0、其余空串。</summary>
    /// <param name="typeName">列类型名。</param>
    /// <returns>可直接放进 VALUES 子句的占位字面量。</returns>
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
