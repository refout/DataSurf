using System.Globalization;
using System.Text;
using DataSurf.Abstractions;

namespace DataSurf.Core.Sql;

/// <summary>
/// 把结果集里的一行还原成 INSERT / UPDATE 文本。
/// 值按类型写成字面量，标识符加双引号，SQLite 与 PostgreSQL 都认这套写法。
/// </summary>
public static class CopyAsSql
{
    public static string Insert(string? schema, string table, QueryResult result, int rowIndex)
    {
        var row = Row(result, rowIndex);
        var columns = result.Columns.Select(static c => Quote(c.Name));
        var values = new List<string>(row.Length);
        for (var i = 0; i < row.Length; i++)
        {
            values.Add(Literal(row[i]));
        }

        return "insert into " + Qualified(schema, table)
            + " (" + string.Join(", ", columns) + ")"
            + " values (" + string.Join(", ", values) + ");";
    }

    /// <summary>SET 只写非键列，键列进 WHERE；没有键列时退化成整行等于，调用方负责确认。</summary>
    public static string Update(
        string? schema,
        string table,
        QueryResult result,
        int rowIndex,
        IReadOnlyCollection<string> keyColumns)
    {
        var row = Row(result, rowIndex);
        var set = new List<string>();
        var where = new List<string>();

        for (var i = 0; i < row.Length; i++)
        {
            var column = result.Columns[i].Name;
            var pair = Quote(column) + " = " + Literal(row[i]);
            if (keyColumns.Contains(column, StringComparer.OrdinalIgnoreCase))
            {
                where.Add(pair);
            }
            else
            {
                set.Add(pair);
            }
        }

        var text = "update " + Qualified(schema, table) + " set " + string.Join(", ", set);
        return where.Count == 0 ? text + ";" : text + " where " + string.Join(" and ", where) + ";";
    }

    /// <summary>单个值写成 SQL 字面量；未知类型按文本加引号，不猜。</summary>
    public static string Literal(object? value)
    {
        switch (value)
        {
            case null or DBNull:
                return "NULL";
            case bool flag:
                return flag ? "true" : "false";
            case string text:
                return QuoteText(text);
            case char ch:
                return QuoteText(ch.ToString());
            case byte[] bytes:
                return QuoteText("\\x" + Convert.ToHexString(bytes).ToLowerInvariant());
            case DateTime time:
                return QuoteText(time.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture));
            case DateTimeOffset offset:
                return QuoteText(offset.ToString("yyyy-MM-dd HH:mm:ss.ffffffzzz", CultureInfo.InvariantCulture));
            case DateOnly date:
                return QuoteText(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            case TimeOnly clock:
                return QuoteText(clock.ToString("HH:mm:ss.ffffff", CultureInfo.InvariantCulture));
            case TimeSpan span:
                return QuoteText(span.ToString("c", CultureInfo.InvariantCulture));
            case sbyte or byte or short or ushort or int or uint or long or ulong
                or float or double or decimal:
                return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "NULL";
            default:
                return QuoteText(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
        }
    }

    public static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static string Qualified(string? schema, string table) =>
        string.IsNullOrEmpty(schema) ? Quote(table) : Quote(schema) + "." + Quote(table);

    private static string QuoteText(string value)
    {
        var builder = new StringBuilder(value.Length + 2);
        builder.Append('\'');
        foreach (var ch in value)
        {
            if (ch == '\'')
            {
                builder.Append('\'');
            }

            builder.Append(ch);
        }

        builder.Append('\'');
        return builder.ToString();
    }

    private static object?[] Row(QueryResult result, int rowIndex)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (rowIndex < 0 || rowIndex >= result.Rows.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(rowIndex), "行号超出结果集范围");
        }

        return result.Rows[rowIndex];
    }
}
