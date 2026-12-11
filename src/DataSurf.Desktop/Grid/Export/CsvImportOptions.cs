using System.Text;

namespace DataSurf.Desktop.Grid.Export;

/// <summary>CSV 导入选项：分隔符、引号、编码、是否含表头行与 NULL 占位文本。</summary>
public sealed record CsvImportOptions(char Delimiter, char Quote, string EncodingName, bool IncludeHeader, string NullText)
{
    /// <summary>默认导入选项：逗号分隔、双引号包裹、UTF-8、含表头、空 NULL 占位文本。</summary>
    public static CsvImportOptions Default { get; } = new(',', '"', "UTF-8", true, string.Empty);

    /// <summary>按配置的编码名解析出文本编码。</summary>
    /// <returns>与 <see cref="EncodingName"/> 对应的 <see cref="Encoding"/>。</returns>
    public Encoding GetEncoding() => Encoding.GetEncoding(EncodingName);
}

/// <summary>遵循所选分隔符/引号的 CSV 解析；引号内允许出现分隔符与换行，引号双写转义。</summary>
internal static class GridCsvParser
{
    public static IReadOnlyList<string[]> Parse(string text, CsvImportOptions options)
    {
        var rows = new List<string[]>();
        var field = new StringBuilder();
        var record = new List<string>();
        var inQuotes = false;
        var i = 0;

        while (i < text.Length)
        {
            var ch = text[i];
            if (inQuotes)
            {
                if (ch == options.Quote)
                {
                    if (i + 1 < text.Length && text[i + 1] == options.Quote)
                    {
                        field.Append(options.Quote);
                        i += 2;
                        continue;
                    }

                    inQuotes = false;
                    i++;
                    continue;
                }

                field.Append(ch);
                i++;
                continue;
            }

            if (ch == options.Quote)
            {
                inQuotes = true;
                i++;
                continue;
            }

            if (ch == options.Delimiter)
            {
                record.Add(FieldText(field, options));
                field.Clear();
                i++;
                continue;
            }

            if (ch is '\r' or '\n')
            {
                if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }

                record.Add(FieldText(field, options));
                field.Clear();
                if (record.Count > 1 || record[0].Length > 0)
                {
                    rows.Add(record.ToArray());
                }

                record.Clear();
                i++;
                continue;
            }

            field.Append(ch);
            i++;
        }

        record.Add(FieldText(field, options));
        if (record.Count > 1 || record[0].Length > 0)
        {
            rows.Add(record.ToArray());
        }

        return rows;
    }

    private static string FieldText(StringBuilder field, CsvImportOptions options)
    {
        var value = field.ToString();
        return string.Equals(value, options.NullText, StringComparison.Ordinal) ? string.Empty : value;
    }
}
