using System.Globalization;
using System.Text;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    /// <summary>第三批复制格式：面向脚本、文档与工单系统的常用字面量。</summary>
    private IReadOnlyList<(string Title, Func<string> Format)> ExtraFormats() => new (string, Func<string>)[]
    {
        ("SQL INSERT 多行", () => SqlInsert(false)),
        ("SQL INSERT 逐行", () => SqlInsert(true)),
        ("SQL UPDATE 批量", SqlUpdateBatch),
        ("SQL DELETE IN", SqlDeleteIn),
        ("SQL MERGE 骨架", SqlMerge),
        ("JSON 对象（首列为键）", JsonKeyedObject),
        ("JSON 数组的数组", JsonArrayOfArrays),
        ("JSON 带类型", JsonTyped),
        ("JSON Lines 带列名", JsonLinesNamed),
        ("XML 属性", XmlAttributes),
        ("XML 无表头", XmlRowsOnly),
        ("YAML 列表", YamlList),
        ("YAML 字典", YamlMap),
        ("HTML 定义列表", HtmlDefinitionList),
        ("Markdown 表格左对齐", () => MarkdownTable(true, true)),
        ("Markdown 表格右对齐", () => MarkdownTable(false, true)),
        ("Markdown 无表头", () => MarkdownTable(true, false)),
        ("CSV 分号", () => DelimitedText(';', true)),
        ("CSV 竖线", () => DelimitedText('|', true)),
        ("CSV 引号全包", () => DelimitedText(',', true, quoteAll: true)),
        ("TSV 转义", () => DelimitedText('\t', false, escapeOnly: true)),
        ("固定宽度右对齐", () => FixedWidthAligned(true)),
        ("SQL VALUES 带 CAST", ValuesWithCast),
        ("SQL SELECT 带别名", SqlSelectAliases),
        ("SQL 列名双引号", SqlQuotedNames),
        ("SQL WHERE IN 数字", () => WhereIn(false)),
        ("SQL WHERE IN 文本", () => WhereIn(true)),
        ("Python 列表", PythonList),
        ("Python 字典列表", PythonDicts),
        ("Python 元组列表", PythonTuples),
        ("Java 数组", JavaArray),
        ("C# 数组", CSharpArray),
        ("TypeScript 对象数组", TypeScriptRows),
        ("JavaScript 对象数组", JavaScriptRows),
        ("Kotlin map", KotlinRows),
        ("Go slice", GoRows),
        ("PHP 数组", PhpRows),
        ("Ruby 哈希", RubyRows),
        ("R 向量", RRows),
        ("Pandas DataFrame", PandasRows),
        ("LaTeX 表格", LatexTable),
        ("AsciiDoc 表格", AsciiDocTable),
        ("reStructuredText 表格", RstTable),
        ("Jira 表格", JiraTable),
        ("Confluence 表格", ConfluenceTable),
        ("Slack 表格", SlackTable),
        ("TSV 带引号", () => DelimitedText('\t', true, quoteAll: true)),
        ("行号列表", RowNumbers),
        ("列名引号列表", QuotedColumnNames),
        ("结果维度摘要", DimensionSummary),
    };

    private string SqlInsert(bool onePerRow)
    {
        if (_result is null || _rows.Count == 0)
        {
            return string.Empty;
        }

        var columns = string.Join(", ", _result.Columns.Select(column => column.Name));
        var rows = _rows.Select(row => "(" + string.Join(", ", Enumerable.Range(0, _result.Columns.Count)
            .Select(column => SqlValue(row.Current(column)))) + ")").ToList();
        return onePerRow
            ? string.Join(Environment.NewLine, rows.Select(row => "insert into table_name (" + columns + ") values " + row + ";"))
            : "insert into table_name (" + columns + ") values" + Environment.NewLine +
              string.Join("," + Environment.NewLine, rows) + ";";
    }

    private string SqlUpdateBatch()
    {
        if (_result is null || _result.Columns.Count < 2 || _rows.Count == 0)
        {
            return string.Empty;
        }

        var key = _result.Columns[0].Name;
        return string.Join(Environment.NewLine, _rows.Select(row =>
            "update table_name set " + string.Join(", ", Enumerable.Range(1, _result.Columns.Count - 1)
                .Select(column => _result.Columns[column].Name + " = " + SqlValue(row.Current(column)))) +
            " where " + key + " = " + SqlValue(row.Current(0)) + ";"));
    }

    private string SqlDeleteIn()
    {
        if (_result is null || _result.Columns.Count == 0 || _rows.Count == 0)
        {
            return string.Empty;
        }

        return "delete from table_name where " + _result.Columns[0].Name + " in (" +
               string.Join(", ", _rows.Select(row => SqlValue(row.Current(0)))) + ");";
    }

    private string SqlMerge()
    {
        if (_result is null || _result.Columns.Count == 0)
        {
            return string.Empty;
        }

        var key = _result.Columns[0].Name;
        var sets = string.Join(", ", _result.Columns.Skip(1)
            .Select(column => "t." + column.Name + " = s." + column.Name));
        return "merge into table_name t\nusing (values " +
               string.Join(", ", _rows.Select(row => "(" + string.Join(", ", Enumerable.Range(0, _result.Columns.Count)
                   .Select(column => SqlValue(row.Current(column)))) + ")")) +
               ") as s(" + string.Join(", ", _result.Columns.Select(column => column.Name)) + ")\n" +
               "on s." + key + " = t." + key + "\nwhen matched then update set " + sets + "\n" +
               "when not matched then insert values (" + string.Join(", ", _result.Columns.Select(column => "s." + column.Name)) + ");";
    }

    private string JsonKeyedObject()
    {
        if (_result is null || _result.Columns.Count == 0 || _rows.Count == 0)
        {
            return string.Empty;
        }

        var items = _rows.Select(row =>
            JsonString(Format(row.Current(0))) + ": " + RowJson(row, typed: false));
        return "{" + string.Join(",", items) + "}";
    }

    private string JsonArrayOfArrays()
    {
        if (_result is null || _rows.Count == 0)
        {
            return string.Empty;
        }

        return "[" + string.Join(",", _rows.Select(row =>
            "[" + string.Join(",", Enumerable.Range(0, _result.Columns.Count).Select(column => JsonValue(row.Current(column)))) + "]")) + "]";
    }

    private string JsonTyped()
    {
        if (_result is null || _result.Columns.Count == 0)
        {
            return string.Empty;
        }

        var columns = string.Join(",", _result.Columns.Select(column =>
            "{\"name\":" + JsonString(column.Name) + ",\"type\":" + JsonString(column.TypeName) + "}"));
        var rows = string.Join(",", _rows.Select(row => RowJson(row, typed: true)));
        return "{\"columns\":[" + columns + "],\"rows\":[" + rows + "]}";
    }

    private string JsonLinesNamed()
    {
        if (_result is null || _result.Columns.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(Environment.NewLine, _rows.Select(row => RowJson(row, typed: false)));
    }

    private string RowJson(DataRow row, bool typed)
    {
        if (_result is null)
        {
            return "{}";
        }

        var pairs = Enumerable.Range(0, _result.Columns.Count).Select(column =>
            JsonString(_result.Columns[column].Name) + ":" + JsonValue(row.Current(column)));
        var body = "{" + string.Join(",", pairs) + "}";
        return typed ? body : body;
    }

    private string XmlAttributes()
    {
        if (_result is null || _result.Columns.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(Environment.NewLine, _rows.Select(row =>
            "<row " + string.Join(" ", Enumerable.Range(0, _result.Columns.Count)
                .Select(column => _result.Columns[column].Name + "=\"" + XmlEscape(Format(row.Current(column))) + "\"")) + " />"));
    }

    private string XmlRowsOnly()
    {
        if (_result is null || _result.Columns.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(Environment.NewLine, _rows.Select(row =>
            "<row>" + string.Join(string.Empty, Enumerable.Range(0, _result.Columns.Count)
                .Select(column => "<" + _result.Columns[column].Name + ">" + XmlEscape(Format(row.Current(column))) +
                                  "</" + _result.Columns[column].Name + ">")) + "</row>"));
    }

    private string YamlList()
    {
        if (_result is null || _result.Columns.Count == 0 || _rows.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(Environment.NewLine, _rows.Select(row =>
            "- " + string.Join(Environment.NewLine + "  ", Enumerable.Range(0, _result.Columns.Count)
                .Select(column => _result.Columns[column].Name + ": " + YamlQuoteValue(Format(row.Current(column)))))));
    }

    private string YamlMap()
    {
        if (_result is null || _result.Columns.Count == 0 || _rows.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(Environment.NewLine, _rows.Select((row, index) =>
            "row" + (index + 1) + ":" + Environment.NewLine + string.Join(Environment.NewLine,
                Enumerable.Range(0, _result.Columns.Count).Select(column =>
                    "  " + _result.Columns[column].Name + ": " + YamlQuoteValue(Format(row.Current(column)))))));
    }

    private static string YamlQuoteValue(string value) =>
        value.Length == 0 || value.Any(ch => ":#{}[],&*?|-<>=!%@`\"'".Contains(ch, StringComparison.Ordinal))
            ? JsonString(value)
            : value;

    private string HtmlDefinitionList()
    {
        if (_result is null || _result.Columns.Count == 0 || _rows.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("<dl>");
        foreach (var row in _rows)
        {
            for (var column = 0; column < _result.Columns.Count; column++)
            {
                builder.Append("<dt>").Append(EscapeHtml(_result.Columns[column].Name)).Append("</dt><dd>")
                    .Append(EscapeHtml(Format(row.Current(column)))).Append("</dd>");
            }
        }

        return builder.Append("</dl>").ToString();
    }

    private string MarkdownTable(bool leftAlign, bool header)
    {
        if (_result is null || _result.Columns.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        if (header)
        {
            builder.Append("| ").Append(string.Join(" | ", _result.Columns.Select(column => column.Name))).AppendLine(" |");
            builder.Append("| ").Append(string.Join(" | ", _result.Columns.Select(_ => leftAlign ? ":---" : "---:"))).AppendLine(" |");
        }

        foreach (var row in _rows)
        {
            builder.Append("| ").Append(string.Join(" | ", Enumerable.Range(0, _result.Columns.Count)
                .Select(column => Format(row.Current(column)).Replace("|", "\\|", StringComparison.Ordinal)))).AppendLine(" |");
        }

        return builder.ToString();
    }

    private string DelimitedText(char separator, bool header, bool quoteAll = false, bool escapeOnly = false)
    {
        if (_result is null || _result.Columns.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        if (header)
        {
            builder.AppendLine(string.Join(separator, _result.Columns.Select(column => quoteAll ? Quote(column.Name, '"') : column.Name)));
        }

        foreach (var row in _rows)
        {
            builder.AppendLine(string.Join(separator, Enumerable.Range(0, _result.Columns.Count)
                .Select(column =>
                {
                    var text = Format(row.Current(column));
                    if (escapeOnly)
                    {
                        return text.Replace("\\", "\\\\", StringComparison.Ordinal)
                            .Replace("\t", "\\t", StringComparison.Ordinal)
                            .Replace("\r", "\\r", StringComparison.Ordinal)
                            .Replace("\n", "\\n", StringComparison.Ordinal);
                    }

                    return quoteAll || text.Contains(separator, StringComparison.Ordinal) || text.Contains('"', StringComparison.Ordinal)
                        ? Quote(text, '"')
                        : text;
                })));
        }

        return builder.ToString();
    }

    private static string Quote(string value, char quote) =>
        quote + value.Replace(quote.ToString(), new string(quote, 2), StringComparison.Ordinal) + quote;

    private string FixedWidthAligned(bool right)
    {
        if (_result is null || _result.Columns.Count == 0)
        {
            return string.Empty;
        }

        var widths = _result.Columns.Select((column, index) => Math.Max(column.Name.Length,
            _rows.Count == 0 ? 0 : _rows.Max(row => Format(row.Current(index)).Length))).ToArray();
        var builder = new StringBuilder();
        builder.AppendLine(string.Join("  ", _result.Columns.Select((column, index) =>
            right ? column.Name.PadLeft(widths[index]) : column.Name.PadRight(widths[index]))));
        foreach (var row in _rows)
        {
            builder.AppendLine(string.Join("  ", Enumerable.Range(0, _result.Columns.Count)
                .Select(column =>
                {
                    var text = Format(row.Current(column));
                    return right ? text.PadLeft(widths[column]) : text.PadRight(widths[column]);
                })));
        }

        return builder.ToString();
    }

    private string ValuesWithCast()
    {
        if (_result is null || _result.Columns.Count == 0)
        {
            return string.Empty;
        }

        return string.Join("," + Environment.NewLine, _rows.Select(row =>
            "(" + string.Join(", ", Enumerable.Range(0, _result.Columns.Count)
                .Select(column => "cast(" + SqlValue(row.Current(column)) + " as " + _result.Columns[column].TypeName + ")")) + ")"));
    }

    private string SqlSelectAliases()
    {
        if (_result is null || _result.Columns.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(", ", _result.Columns.Select(column => column.Name + " as " + column.Name));
    }

    private string SqlQuotedNames()
    {
        if (_result is null || _result.Columns.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(", ", _result.Columns.Select(column => Quote(column.Name, '"')));
    }

    private string WhereIn(bool text)
    {
        if (_result is null || _result.Columns.Count == 0)
        {
            return string.Empty;
        }

        var values = _rows.Select(row => text ? SqlValue(row.Current(0)) : SqlValue(row.Current(0))).Distinct();
        return "(" + string.Join(", ", values) + ")";
    }

    private string PythonList() => "[" + string.Join(", ", _rows.Select(row => Quote(Format(row.Current(0)), '\''))) + "]";

    private string PythonDicts()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        return "[" + string.Join(", ", _rows.Select(row =>
            "{" + string.Join(", ", Enumerable.Range(0, _result.Columns.Count)
                .Select(column => Quote(_result.Columns[column].Name, '\'') + ": " + PyValue(row.Current(column)))) + "}")) + "]";
    }

    private static string PyValue(object? value) => value switch
    {
        null or DBNull => "None",
        bool flag => flag ? "True" : "False",
        sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal =>
            System.Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0",
        _ => Quote(Format(value), '\''),
    };

    private string PythonTuples() =>
        "[" + string.Join(", ", _rows.Select(row => "(" + string.Join(", ", Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => PyValue(row.Current(column)))) + ")")) + "]";

    private string JavaArray() =>
        "new Object[][]{" + string.Join(",", _rows.Select(row =>
            "{" + string.Join(",", Enumerable.Range(0, _result!.Columns.Count)
                .Select(column => JavaValue(row.Current(column)))) + "}")) + "}";

    private static string JavaValue(object? value) => value switch
    {
        null or DBNull => "null",
        bool flag => flag ? "true" : "false",
        sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal =>
            System.Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0",
        _ => Quote(Format(value), '"'),
    };

    private string CSharpArray() =>
        "new object[,] {" + string.Join(",", _rows.Select(row =>
            "{" + string.Join(",", Enumerable.Range(0, _result!.Columns.Count)
                .Select(column => JavaValue(row.Current(column)))) + "}")) + "}";

    private string TypeScriptRows() =>
        "const rows = [" + string.Join(",", _rows.Select(row => "{" + JsonPairs(row) + "}")) + "];";

    private string JavaScriptRows() =>
        "var rows = [" + string.Join(",", _rows.Select(row => "{" + JsonPairs(row) + "}")) + "];";

    private string JsonPairs(DataRow row)
    {
        if (_result is null)
        {
            return string.Empty;
        }

        return string.Join(",", Enumerable.Range(0, _result.Columns.Count)
            .Select(column => _result.Columns[column].Name + ": " + JsonValue(row.Current(column))));
    }

    private string KotlinRows() =>
        "listOf(" + string.Join(", ", _rows.Select(row => "mapOf(" + KotlinPairs(row) + ")")) + ")";

    private string KotlinPairs(DataRow row)
    {
        if (_result is null)
        {
            return string.Empty;
        }

        return string.Join(", ", Enumerable.Range(0, _result.Columns.Count)
            .Select(column => Quote(_result.Columns[column].Name, '"') + " to " + KotlinValue(row.Current(column))));
    }

    private static string KotlinValue(object? value) => value switch
    {
        null or DBNull => "null",
        bool flag => flag ? "true" : "false",
        sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal =>
            System.Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0",
        _ => Quote(Format(value), '"'),
    };

    private string GoRows() =>
        "[]map[string]any{" + string.Join(",", _rows.Select(row => "{" + GoPairs(row) + "}")) + "}";

    private string GoPairs(DataRow row)
    {
        if (_result is null)
        {
            return string.Empty;
        }

        return string.Join(",", Enumerable.Range(0, _result.Columns.Count)
            .Select(column => Quote(_result.Columns[column].Name, '"') + ": " + KotlinValue(row.Current(column))));
    }

    private string PhpRows() =>
        "[" + string.Join(",", _rows.Select(row => "[" + PhpPairs(row) + "]")) + "]";

    private string PhpPairs(DataRow row)
    {
        if (_result is null)
        {
            return string.Empty;
        }

        return string.Join(", ", Enumerable.Range(0, _result.Columns.Count)
            .Select(column => Quote(_result.Columns[column].Name, '\'') + " => " + PyValue(row.Current(column))));
    }

    private string RubyRows() =>
        "[" + string.Join(", ", _rows.Select(row => "{" + RubyPairs(row) + "}")) + "]";

    private string RubyPairs(DataRow row)
    {
        if (_result is null)
        {
            return string.Empty;
        }

        return string.Join(", ", Enumerable.Range(0, _result.Columns.Count)
            .Select(column => _result.Columns[column].Name + ": " + PyValue(row.Current(column))));
    }

    private string RRows()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        return "data.frame(" + string.Join(", ", Enumerable.Range(0, _result.Columns.Count).Select(column =>
            _result.Columns[column].Name + " = c(" + string.Join(", ", _rows.Select(row => RValue(row.Current(column)))) + ")")) + ")";
    }

    private static string RValue(object? value) => value switch
    {
        null or DBNull => "NA",
        bool flag => flag ? "TRUE" : "FALSE",
        sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal =>
            System.Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0",
        _ => Quote(Format(value), '"'),
    };

    private string PandasRows() =>
        "pd.DataFrame([" + string.Join(", ", _rows.Select(row => "{" + JsonPairs(row) + "}")) + "])";

    private string LatexTable()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        builder.Append("\\begin{tabular}{").Append(new string('l', _result.Columns.Count)).AppendLine("}");
        builder.AppendLine("\\hline");
        builder.Append(string.Join(" & ", _result.Columns.Select(column => column.Name))).AppendLine(" \\\\");
        builder.AppendLine("\\hline");
        foreach (var row in _rows)
        {
            builder.Append(string.Join(" & ", Enumerable.Range(0, _result.Columns.Count)
                .Select(column => Format(row.Current(column)).Replace("&", "\\&", StringComparison.Ordinal)))).AppendLine(" \\\\");
        }

        builder.AppendLine("\\hline").Append("\\end{tabular}");
        return builder.ToString();
    }

    private string AsciiDocTable()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("|===").AppendLine();
        builder.AppendLine(string.Join(" | ", _result.Columns.Select(column => column.Name)));
        foreach (var row in _rows)
        {
            builder.AppendLine(string.Join(" | ", Enumerable.Range(0, _result.Columns.Count)
                .Select(column => Format(row.Current(column)))));
        }

        return builder.Append("|===").ToString();
    }

    private string RstTable()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var widths = _result.Columns.Select((column, index) => Math.Max(column.Name.Length,
            _rows.Count == 0 ? 0 : _rows.Max(row => Format(row.Current(index)).Length))).ToArray();
        var border = "+" + string.Join("+", widths.Select(width => new string('-', width + 2))) + "+";
        var builder = new StringBuilder(border).AppendLine();
        builder.AppendLine("| " + string.Join(" | ", _result.Columns.Select((column, index) => column.Name.PadRight(widths[index]))) + " |");
        builder.AppendLine(border);
        foreach (var row in _rows)
        {
            builder.AppendLine("| " + string.Join(" | ", Enumerable.Range(0, _result.Columns.Count)
                .Select(column => Format(row.Current(column)).PadRight(widths[column]))) + " |");
        }

        return builder.Append(border).ToString();
    }

    private string JiraTable()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("||" + string.Join("||", _result.Columns.Select(column => column.Name)) + "||").AppendLine();
        foreach (var row in _rows)
        {
            builder.AppendLine("|" + string.Join("|", Enumerable.Range(0, _result.Columns.Count)
                .Select(column => Format(row.Current(column)))) + "|");
        }

        return builder.ToString();
    }

    private string ConfluenceTable()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("<table><tbody><tr>");
        builder.Append(string.Join(string.Empty, _result.Columns.Select(column => "<th>" + EscapeHtml(column.Name) + "</th>")));
        builder.Append("</tr>");
        foreach (var row in _rows)
        {
            builder.Append("<tr>").Append(string.Join(string.Empty, Enumerable.Range(0, _result.Columns.Count)
                .Select(column => "<td>" + EscapeHtml(Format(row.Current(column))) + "</td>"))).Append("</tr>");
        }

        return builder.Append("</tbody></table>").ToString();
    }

    private string SlackTable()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("| " + string.Join(" | ", _result.Columns.Select(column => column.Name)) + " |").AppendLine();
        foreach (var row in _rows)
        {
            builder.AppendLine("| " + string.Join(" | ", Enumerable.Range(0, _result.Columns.Count)
                .Select(column => Format(row.Current(column)))) + " |");
        }

        return builder.ToString();
    }

    private string RowNumbers() => string.Join(", ", _rows.Select(row => row.Number));

    private string QuotedColumnNames() =>
        _result is null ? string.Empty : string.Join(", ", _result.Columns.Select(column => Quote(column.Name, '"')));

    private string DimensionSummary()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        return "rows=" + _rows.Count + "; columns=" + _result.Columns.Count + "; header=" +
               string.Join(",", _result.Columns.Select(column => column.Name));
    }
}
