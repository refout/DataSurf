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
    /// <summary>把结果集格式化为 RFC 4180 口径的 CSV 文本，NULL 写成可识别的占位符。</summary>
    /// <param name="result">待导出的查询结果。</param>
    /// <returns>CSV 字符串。</returns>
    public static string ToCsv(QueryResult result)
    {
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        WriteCsv(result, writer);
        return writer.ToString();
    }

    /// <summary>逐行流式写 CSV 到 <paramref name="writer"/>；大结果集不在内存拼整串。转义口径与 <see cref="ToCsv"/> 一致。</summary>
    public static void WriteCsv(QueryResult result, TextWriter writer)
    {
        writer.WriteLine(string.Join(',', result.Columns.Select(static column => EscapeCsv(column.Name))));
        foreach (var row in result.Rows)
        {
            writer.WriteLine(string.Join(',', row.Select(FormatCsvValue)));
        }
    }

    /// <summary>把结果集格式化为缩进 JSON，保留列名、类型、行值、影响行数与是否被截断。</summary>
    /// <param name="result">待导出的查询结果。</param>
    /// <returns>UTF-8 JSON 字符串。</returns>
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
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        WriteInsertStatements(schema, table, result, writer, batchSize);
        return writer.ToString();
    }

    /// <summary>按批次流式写 INSERT 到 <paramref name="writer"/>；大结果集不整表驻留内存。字面量口径与 <see cref="ToInsertStatements"/> 一致。</summary>
    public static void WriteInsertStatements(
        string schema,
        string table,
        QueryResult result,
        TextWriter writer,
        int batchSize = 100)
    {
        if (result.Columns.Count == 0)
        {
            return;
        }

        var qualified = string.IsNullOrWhiteSpace(schema)
            ? Quote(table)
            : Quote(schema) + "." + Quote(table);
        var columns = string.Join(", ", result.Columns.Select(static column => Quote(column.Name)));

        foreach (var chunk in result.Rows.Chunk(Math.Max(batchSize, 1)))
        {
            writer.Write("insert into " + qualified + " (" + columns + ") values\n");
            for (var i = 0; i < chunk.Length; i++)
            {
                var suffix = i == chunk.Length - 1 ? ");" : "),";
                writer.WriteLine("  (" + string.Join(", ", chunk[i].Select(FormatLiteral)) + suffix);
            }
        }
    }

    /// <summary>把标识符按双引号口径引用，内部双引号翻倍转义。</summary>
    /// <param name="identifier">原始标识符。</param>
    /// <returns>加引号后的限定片段。</returns>
    public static string Quote(string identifier) => '"' + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + '"';

    private static string EscapeCsv(string text) =>
        text.Contains('"', StringComparison.Ordinal) || text.Contains(',', StringComparison.Ordinal) || text.Contains('\n')
            ? '"' + text.Replace("\"", "\"\"", StringComparison.Ordinal) + '"'
            : text;

    private static string FormatCsvValue(object? value) => value switch
    {
        // NULL 用可识别占位符写出，避免与空字符串 '' 在 CSV 里都落成空字段而无法区分。
        null => "NULL",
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
