using System.Globalization;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Grid.Export;

/// <summary>
/// CSV 复制与导出的可选项。字段口径与 <see cref="UiSettings"/> 的 csv* 属性一一对应，
/// 纯数据结构，不持有控件，方便在无界面测试里直接构造与断言。
/// </summary>
internal sealed record CsvExportOptions(
    string Delimiter,
    string QuoteChar,
    bool IncludeHeader,
    string Encoding,
    string LineEnding,
    string NullText)
{
    /// <summary>与 DataGrip 默认导出一致：逗号分隔、双引号、带表头、UTF-8、CRLF、NULL 留空。</summary>
    public static CsvExportOptions Default { get; } = new(",", "\"", true, "utf-8", "crlf", string.Empty);

    public static CsvExportOptions FromSettings(UiSettings settings) => new(
        settings.CsvDelimiter,
        settings.CsvQuoteChar,
        settings.CsvIncludeHeader,
        settings.CsvEncoding,
        settings.CsvLineEnding,
        settings.CsvNullText);

    public void ApplyTo(UiSettings settings)
    {
        settings.CsvDelimiter = Delimiter;
        settings.CsvQuoteChar = QuoteChar;
        settings.CsvIncludeHeader = IncludeHeader;
        settings.CsvEncoding = Encoding;
        settings.CsvLineEnding = LineEnding;
        settings.CsvNullText = NullText;
    }

    /// <summary>按换行选项解析出实际换行字符串；只认 lf，其余口径都按 CRLF。</summary>
    public string LineSeparator =>
        LineEnding.Equals("lf", StringComparison.OrdinalIgnoreCase) ? "\n" : "\r\n";

    /// <summary>
    /// 按选项把表头与行拼成 CSV 文本。需要转义的字段才加引号；引号字符在字段内翻倍。
    /// </summary>
    /// <param name="headers">表头文本；<paramref name="options"/> 不含表头时仅占位，不输出。</param>
    /// <param name="rows">每行的字段文本；NULL 由调用方先按 <see cref="NullText"/> 格式化。</param>
    /// <param name="options">导出选项。</param>
    public static string Build(
        IReadOnlyList<string> headers,
        IEnumerable<IReadOnlyList<string>> rows,
        CsvExportOptions options)
    {
        ArgumentNullException.ThrowIfNull(rows);
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        Write(headers, rows, options, writer);
        return writer.ToString();
    }

    /// <summary>逐行流式写 CSV 到 <paramref name="writer"/>；大结果集不在内存拼整串。换行按选项口径落。</summary>
    public static void Write(
        IReadOnlyList<string> headers,
        IEnumerable<IReadOnlyList<string>> rows,
        CsvExportOptions options,
        TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(writer);
        if (options.IncludeHeader)
        {
            var headerLine = string.Join(options.Delimiter, headers.Select(header => Field(header, options)));
            writer.Write(headerLine + options.LineSeparator);
        }

        foreach (var row in rows)
        {
            var rowLine = string.Join(options.Delimiter, row.Select(value => Field(value, options)));
            writer.Write(rowLine + options.LineSeparator);
        }
    }

    private static string Field(string? value, CsvExportOptions options)
    {
        var text = value ?? options.NullText;
        if (options.QuoteChar.Length == 0)
        {
            return text;
        }

        var quote = options.QuoteChar;
        var escaped = text.Replace(quote, quote + quote, StringComparison.Ordinal);
        var needsQuote = text.Contains(options.Delimiter, StringComparison.Ordinal)
            || text.Contains(quote, StringComparison.Ordinal)
            || text.Contains('\r')
            || text.Contains('\n');
        return needsQuote ? quote + escaped + quote : escaped;
    }
}
