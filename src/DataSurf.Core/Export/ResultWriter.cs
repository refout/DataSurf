using System.Globalization;
using System.Text;
using System.Text.Json;
using DataSurf.Abstractions;

namespace DataSurf.Core.Export;

/// <summary>
/// 结果导出。三种格式都要能被别的工具直接吃下去：
/// CSV 按 RFC 4180 转义，JSON 保留类型，INSERT 生成可重放的字面量。
/// </summary>
public static class ResultWriter
{
    public static string ToCsv(QueryResult result)
    {
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(',', result.Columns.Select(static column => EscapeCsv(column.Name))));
        foreach (var row in result.Rows)
        {
            builder.AppendLine(string.Join(',', row.Select(FormatCsvValue)));
        }

        return builder.ToString();
    }

    public static string ToJson(QueryResult result)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteStartArray("columns");
            foreach (var column in result.Columns)
            {
                writer.WriteStartObject();
                writer.WriteString("name", column.Name);
                writer.WriteString("type", column.TypeName);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteStartArray("rows");
            foreach (var row in result.Rows)
            {
                writer.WriteStartArray();
                foreach (var value in row)
                {
                    WriteJsonValue(writer, value);
                }

                writer.WriteEndArray();
            }

            writer.WriteEndArray();
            writer.WriteNumber("affected", result.AffectedRows);
            writer.WriteBoolean("truncated", result.Truncated);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>把结果集写成 INSERT 语句。列名与值都按 SQL 字面量规则转义。</summary>
    public static string ToInsertStatements(string schema, string table, QueryResult result, int batchSize = 100)
    {
        if (result.Columns.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        var qualified = string.IsNullOrWhiteSpace(schema)
            ? Quote(table)
            : Quote(schema) + "." + Quote(table);
        var columns = string.Join(", ", result.Columns.Select(static column => Quote(column.Name)));

        foreach (var chunk in result.Rows.Chunk(Math.Max(batchSize, 1)))
        {
            builder.Append("insert into ").Append(qualified).Append(" (").Append(columns).Append(") values\n");
            for (var i = 0; i < chunk.Length; i++)
            {
                builder.Append("  (")
                    .Append(string.Join(", ", chunk[i].Select(FormatLiteral)))
                    .Append(i == chunk.Length - 1 ? ");" : "),")
                    .AppendLine();
            }
        }

        return builder.ToString();
    }

    public static string Quote(string identifier) => '"' + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + '"';

    private static string EscapeCsv(string text) =>
        text.Contains('"', StringComparison.Ordinal) || text.Contains(',', StringComparison.Ordinal) || text.Contains('\n')
            ? '"' + text.Replace("\"", "\"\"", StringComparison.Ordinal) + '"'
            : text;

    private static string FormatCsvValue(object? value) => value switch
    {
        null => string.Empty,
        bool flag => flag ? "true" : "false",
        DateTime time => time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        DateTimeOffset time => time.ToString("yyyy-MM-dd HH:mm:sszzz", CultureInfo.InvariantCulture),
        byte[] bytes => Convert.ToHexString(bytes),
        IFormattable formattable => EscapeCsv(formattable.ToString(null, CultureInfo.InvariantCulture) ?? string.Empty),
        _ => EscapeCsv(value.ToString() ?? string.Empty),
    };

    private static string FormatLiteral(object? value) => value switch
    {
        null => "null",
        bool flag => flag ? "true" : "false",
        byte or short or int or long or float or double or decimal => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "null",
        DateTime time => "'" + time.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture) + "'",
        DateTimeOffset time => "'" + time.ToString("yyyy-MM-dd HH:mm:ss.ffffffzzz", CultureInfo.InvariantCulture) + "'",
        byte[] bytes => "'\\x" + Convert.ToHexString(bytes) + "'",
        string text => "'" + text.Replace("'", "''", StringComparison.Ordinal) + "'",
        _ => "'" + (value.ToString() ?? string.Empty).Replace("'", "''", StringComparison.Ordinal) + "'",
    };

    private static void WriteJsonValue(Utf8JsonWriter writer, object? value)
    {
        switch (value)
        {
            case null:
                writer.WriteNullValue();
                break;
            case bool flag:
                writer.WriteBooleanValue(flag);
                break;
            case byte or short or int or long:
                writer.WriteNumberValue(Convert.ToInt64(value, CultureInfo.InvariantCulture));
                break;
            case float or double or decimal:
                writer.WriteNumberValue(Convert.ToDecimal(value, CultureInfo.InvariantCulture));
                break;
            case DateTime time:
                writer.WriteStringValue(time);
                break;
            case DateTimeOffset time:
                writer.WriteStringValue(time);
                break;
            case byte[] bytes:
                writer.WriteBase64StringValue(bytes);
                break;
            default:
                writer.WriteStringValue(value.ToString());
                break;
        }
    }
}
