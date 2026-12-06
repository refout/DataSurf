using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AvaloniaGrid = Avalonia.Controls.Grid;
using DataSurf.Abstractions;
using DataSurf.Core.Values;

namespace DataSurf.Desktop.Grid;

internal sealed partial class ResultGridView
{
    /// <summary>当前行的列名与显示值，供记录视图纵向展示。</summary>
    public IReadOnlyList<(string Column, string Value)> CurrentRowValues()
    {
        if (_result is null || _rows.Count == 0)
        {
            return Array.Empty<(string, string)>();
        }

        var row = _rows[Math.Clamp(_grid.SelectedIndex, 0, _rows.Count - 1)];
        var values = new List<(string, string)>(_result.Columns.Count);
        for (var index = 0; index < _result.Columns.Count; index++)
        {
            values.Add((_result.Columns[index].Name, Format(row.Current(index))));
        }

        return values;
    }

    /// <summary>列名与声明类型，一行一列，供复制到文档或建表脚本。</summary>
    public string ColumnNamesAndTypesText()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        return string.Join(
            Environment.NewLine,
            _result.Columns.Select(static column => column.Name + "\t" + column.TypeName));
    }

    /// <summary>转置当前可见行：第一列是原列名，后面每列对应一行数据。只读，最多 200 行。</summary>
    public string TransposeText(int maxRows = 200)
    {
        if (_result is null || _result.Columns.Count == 0 || _rows.Count == 0)
        {
            return string.Empty;
        }

        var rows = _rows.Take(Math.Max(1, maxRows)).ToArray();
        var builder = new System.Text.StringBuilder();
        builder.Append("column");
        for (var i = 0; i < rows.Length; i++)
        {
            builder.Append('\t').Append("row ").Append(i + 1);
        }

        for (var column = 0; column < _result.Columns.Count; column++)
        {
            builder.AppendLine();
            builder.Append(_result.Columns[column].Name);
            foreach (var row in rows)
            {
                builder.Append('\t').Append(OneLine(CellText(row, column)));
            }
        }

        return builder.ToString();
    }

    private static string OneLine(string value) =>
        value.Replace("\r", " ", StringComparison.Ordinal)
             .Replace("\n", " ", StringComparison.Ordinal)
             .Replace("\t", " ", StringComparison.Ordinal);

    private string CurrentCellWhere()
    {
        var column = CurrentOutputColumn;
        if (_result is null || column < 0 || _grid.SelectedIndex < 0 || _grid.SelectedIndex >= _rows.Count)
        {
            return string.Empty;
        }

        return QuoteIdentifier(_result.Columns[column].Name) + " = "
               + SqlValue(_rows[_grid.SelectedIndex].Current(column));
    }

    private async Task CopyCurrentCellWhereAsync()
    {
        var where = CurrentCellWhere();
        if (where.Length == 0)
        {
            StatusRequested?.Invoke("先选中一个单元格");
            return;
        }

        var ok = await ClipboardText.SetAsync(this, where);
        StatusRequested?.Invoke(ok ? "已复制 WHERE 条件" : "复制失败：剪贴板不可用");
    }

    internal string ColumnNameListText() =>
        _result is null
            ? string.Empty
            : string.Join(", ", Enumerable.Range(0, _result.Columns.Count)
                .Where(IsColumnVisible)
                .Select(DisplayColumnNameAt));

    private async Task CopyColumnNamesAsync()
    {
        var text = ColumnNameListText();
        if (text.Length == 0)
        {
            StatusRequested?.Invoke("没有可复制的列名");
            return;
        }

        var ok = await ClipboardText.SetAsync(this, text);
        StatusRequested?.Invoke(ok ? "已复制列名清单" : "复制失败：剪贴板不可用");
    }

    private async Task CopyCurrentCellSqlAsync()
    {
        var column = CurrentOutputColumn;
        if (_result is null || column < 0 || _grid.SelectedIndex < 0 || _grid.SelectedIndex >= _rows.Count)
        {
            StatusRequested?.Invoke("先选中一个单元格");
            return;
        }

        var sql = SqlValue(_rows[_grid.SelectedIndex].Current(column));
        var ok = await ClipboardText.SetAsync(this, sql);
        StatusRequested?.Invoke(ok ? "已复制 SQL 表达式" : "复制失败：剪贴板不可用");
    }

    private async Task CopyCurrentRowAsync()
    {
        var values = CurrentRowValues();
        if (values.Count == 0)
        {
            StatusRequested?.Invoke("没有可复制的行");
            return;
        }

        var ok = await ClipboardText.SetAsync(this, string.Join("\t", values.Select(value => value.Value)));
        StatusRequested?.Invoke(ok ? "已复制当前行 " + values.Count + " 个值" : "复制失败：剪贴板不可用");
    }

    private async Task CopyCurrentColumnAsync()
    {
        var column = CurrentOutputColumn;
        if (column < 0 || _rows.Count == 0)
        {
            StatusRequested?.Invoke("先选中要复制的列");
            return;
        }

        var text = string.Join("\n", _rows.Select(row => Format(row.Current(column))));
        var ok = await ClipboardText.SetAsync(this, text);
        StatusRequested?.Invoke(ok ? "已复制第 " + (column + 1) + " 列 " + _rows.Count + " 个值" : "复制失败：剪贴板不可用");
    }

    private async Task CopyCellAsync()
    {
        if (TryGetCurrentCell(out _, out var value))
        {
            await CopyTextAsync(Format(value));
        }
    }

    private async Task CopyRowAsync()
    {
        var index = _grid.SelectedIndex;
        if (index < 0 || index >= _rows.Count)
        {
            StatusRequested?.Invoke("先选中一行再复制");
            return;
        }

        var row = _rows[index];
        var values = Enumerable.Range(0, row.Values.Length)
            .Select(column => Format(row.Current(column)));
        await CopyTextAsync(string.Join("\t", values));
    }

    private async Task CopyColumnAsync()
    {
        var column = CurrentColumnIndex;
        if (column < 0)
        {
            StatusRequested?.Invoke("先选中一列再复制");
            return;
        }

        await CopyTextAsync(string.Join(Environment.NewLine,
            _rows.Select(row => Format(row.Current(column)))));
    }

    private async Task CopyTextAsync(string text)
    {
        var copied = await ClipboardText.SetAsync(this, text);
        StatusRequested?.Invoke(copied ? "已复制 " + text.Length + " 个字符" : "复制失败：剪贴板不可用");
    }

    private string MarkdownTable()
    {
        var result = _result;
        if (result is null)
        {
            return string.Empty;
        }

        var builder = new System.Text.StringBuilder();
        builder.Append("| ").Append(string.Join(" | ", ColumnNames.Select(EscapeMarkdown))).AppendLine(" |");
        builder.Append('|').Append(string.Join('|', ColumnNames.Select(static _ => " --- "))).AppendLine("|");
        foreach (var row in _rows)
        {
            builder.Append("| ")
                .Append(string.Join(" | ", Enumerable.Range(0, result.Columns.Count)
                    .Select(column => EscapeMarkdown(Format(row.Current(column))))))
                .AppendLine(" |");
        }

        return builder.ToString();
    }

    private static string EscapeMarkdown(string value) =>
        value.Replace("|", "\\|", StringComparison.Ordinal).ReplaceLineEndings("<br>");

    /// <summary>整页复制为 JSON 数组，列名做键；重复列名追加序号，避免丢列。</summary>
    private string JsonArray()
    {
        var result = _result;
        if (result is null)
        {
            return "[]";
        }

        var builder = new System.Text.StringBuilder();
        builder.AppendLine("[");
        for (var rowIndex = 0; rowIndex < _rows.Count; rowIndex++)
        {
            builder.AppendLine("  {");
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (var column = 0; column < result.Columns.Count; column++)
            {
                var name = result.Columns[column].Name;
                var unique = name;
                for (var suffix = 2; !used.Add(unique); suffix++)
                {
                    unique = name + "#" + suffix;
                }

                builder.Append("    ").Append(JsonString(unique)).Append(": ")
                    .Append(JsonValue(_rows[rowIndex].Current(column)));
                builder.AppendLine(column == result.Columns.Count - 1 ? string.Empty : ",");
            }

            builder.Append("  }").AppendLine(rowIndex == _rows.Count - 1 ? string.Empty : ",");
        }

        builder.AppendLine("]");
        return builder.ToString();
    }

    private string JsonFirstRow()
    {
        var result = _result;
        if (result is null || _rows.Count == 0)
        {
            return "{}";
        }

        var row = _rows[Math.Clamp(_grid.SelectedIndex, 0, _rows.Count - 1)];
        var builder = new System.Text.StringBuilder();
        builder.AppendLine("{");
        for (var column = 0; column < result.Columns.Count; column++)
        {
            builder.Append("  ").Append(JsonString(result.Columns[column].Name)).Append(": ")
                .Append(JsonValue(row.Current(column)));
            builder.AppendLine(column == result.Columns.Count - 1 ? string.Empty : ",");
        }

        builder.AppendLine("}");
        return builder.ToString();
    }

    /// <summary>不依赖反射序列化，AOT 下也能复制 JSON。</summary>
    private static string JsonValue(object? value)
    {
        switch (value)
        {
            case null:
                return "null";
            case bool flag:
                return flag ? "true" : "false";
            case byte[] bytes:
                return JsonString(System.Convert.ToBase64String(bytes));
            case sbyte or byte or short or ushort or int or uint or long or ulong:
                return System.Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0";
            case float single when float.IsFinite(single):
                return single.ToString("R", CultureInfo.InvariantCulture);
            case double number when double.IsFinite(number):
                return number.ToString("R", CultureInfo.InvariantCulture);
            case decimal decimalValue:
                return decimalValue.ToString(CultureInfo.InvariantCulture);
            case DateTime dateTime:
                return JsonString(dateTime.ToString("O", CultureInfo.InvariantCulture));
            case DateTimeOffset offset:
                return JsonString(offset.ToString("O", CultureInfo.InvariantCulture));
            case DateOnly date:
                return JsonString(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            case TimeOnly time:
                return JsonString(time.ToString("HH:mm:ss.fffffff", CultureInfo.InvariantCulture));
            case Guid guid:
                return JsonString(guid.ToString());
            default:
                return JsonString(Format(value));
        }
    }

    private static string JsonString(string value)
    {
        var builder = new System.Text.StringBuilder(value.Length + 2);
        builder.Append('"');
        foreach (var character in value)
        {
            switch (character)
            {
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                default:
                    if (character < 0x20)
                    {
                        builder.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        builder.Append(character);
                    }

                    break;
            }
        }

        builder.Append('"');
        return builder.ToString();
    }

    /// <summary>带表头的 CSV；字段含逗号、引号或换行时按 RFC 4180 转义。</summary>
    private string CsvText()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var builder = new System.Text.StringBuilder();
        builder.AppendLine(string.Join(",", ColumnNames.Select(CsvField)));
        foreach (var row in _rows)
        {
            builder.AppendLine(string.Join(",", Enumerable.Range(0, _result.Columns.Count)
                .Select(column => CsvField(Format(row.Current(column))))));
        }

        return builder.ToString();
    }

    private static string CsvField(string value) =>
        value.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : value;

    /// <summary>带表头的制表符文本，粘到 Excel 直接分列。</summary>
    private string TsvWithHeader()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var builder = new System.Text.StringBuilder();
        builder.AppendLine(string.Join("\t", ColumnNames));
        foreach (var row in _rows)
        {
            builder.AppendLine(string.Join("\t", Enumerable.Range(0, _result.Columns.Count)
                .Select(column => Format(row.Current(column)))));
        }

        return builder.ToString();
    }

    private string HtmlTable()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var builder = new System.Text.StringBuilder();
        builder.AppendLine("<table>").AppendLine("  <thead>").AppendLine("    <tr>");
        foreach (var name in ColumnNames)
        {
            builder.Append("      <th>").Append(EscapeHtml(name)).AppendLine("</th>");
        }

        builder.AppendLine("    </tr>").AppendLine("  </thead>").AppendLine("  <tbody>");
        foreach (var row in _rows)
        {
            builder.AppendLine("    <tr>");
            for (var column = 0; column < _result.Columns.Count; column++)
            {
                builder.Append("      <td>").Append(EscapeHtml(Format(row.Current(column)))).AppendLine("</td>");
            }

            builder.AppendLine("    </tr>");
        }

        builder.AppendLine("  </tbody>").AppendLine("</table>");
        return builder.ToString();
    }

    private static string EscapeHtml(string value) => value
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal)
        .Replace("\"", "&quot;", StringComparison.Ordinal);

    private string CurrentColumnInList()
    {
        var column = CurrentColumnIndex;
        if (column < 0)
        {
            return string.Empty;
        }

        return "(" + string.Join(", ", _rows.Select(row => SqlValue(row.Current(column)))) + ")";
    }

    private string ValuesList()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        return string.Join("," + Environment.NewLine, _rows.Select(row =>
            "(" + string.Join(", ", Enumerable.Range(0, _result.Columns.Count)
                .Select(column => SqlValue(row.Current(column)))) + ")"));
    }

    private static string SqlValue(object? value) => value switch
    {
        null => "NULL",
        bool flag => flag ? "true" : "false",
        sbyte or byte or short or ushort or int or uint or long or ulong =>
            System.Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0",
        float single when float.IsFinite(single) => single.ToString("R", CultureInfo.InvariantCulture),
        double number when double.IsFinite(number) => number.ToString("R", CultureInfo.InvariantCulture),
        decimal decimalValue => decimalValue.ToString(CultureInfo.InvariantCulture),
        _ => TableDdlBuilder.Literal(Format(value)),
    };

    /// <summary>结果转置：列为字段，行为原结果的行；超过 200 行只取前 200 行。</summary>
    public string TransposeText()
    {
        if (_result is null || _result.Columns.Count == 0 || _rows.Count == 0)
        {
            return string.Empty;
        }

        var rows = _rows.Take(200).ToList();
        var builder = new StringBuilder();
        builder.Append("字段");
        foreach (var row in rows)
        {
            builder.Append('\t').Append('#').Append(row.Number);
        }

        builder.AppendLine();
        for (var column = 0; column < _result.Columns.Count; column++)
        {
            builder.Append(_result.Columns[column].Name);
            foreach (var row in rows)
            {
                builder.Append('\t').Append(Format(row.Current(column)).ReplaceLineEndings(" "));
            }

            builder.AppendLine();
        }

        return builder.ToString();
    }

    private string XmlTable()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("<table>\n");
        builder.Append("  <columns>").Append(string.Join(",", ColumnNames.Select(name => "<column>" + XmlEscape(name) + "</column>"))).AppendLine("</columns>");
        foreach (var row in _rows)
        {
            builder.Append("  <row>");
            for (var column = 0; column < _result.Columns.Count; column++)
            {
                builder.Append("<c>").Append(XmlEscape(CellText(row, column))).Append("</c>");
            }

            builder.AppendLine("</row>");
        }

        builder.Append("</table>");
        return builder.ToString();
    }

    private string YamlTable()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("columns:\n");
        foreach (var column in ColumnNames)
        {
            builder.Append("  - ").AppendLine(YamlQuote(column));
        }

        builder.AppendLine("rows:");
        foreach (var row in _rows)
        {
            builder.AppendLine("  -");
            for (var column = 0; column < _result.Columns.Count; column++)
            {
                builder.Append("    ").Append(ColumnNames[column]).Append(": ").AppendLine(YamlQuote(CellText(row, column)));
            }
        }

        return builder.ToString();
    }

    private string JsonLines()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var lines = _rows.Select(row =>
        {
            var pairs = Enumerable.Range(0, _result.Columns.Count)
                .Select(column => JsonProperty(_result.Columns[column].Name) + ":" + JsonValue(row.Current(column)));
            return "{" + string.Join(",", pairs) + "}";
        });
        return string.Join(Environment.NewLine, lines);
    }

    private string HtmlList()
    {
        var builder = new StringBuilder("<ul>\n");
        foreach (var row in _rows)
        {
            builder.Append("  <li>").Append(XmlEscape(string.Join(" | ", Enumerable.Range(0, _result?.Columns.Count ?? 0).Select(column => CellText(row, column))))).AppendLine("</li>");
        }

        builder.Append("</ul>");
        return builder.ToString();
    }

    private string MarkdownList()
    {
        var builder = new StringBuilder();
        foreach (var row in _rows)
        {
            builder.Append("- ").AppendLine(string.Join(" | ", Enumerable.Range(0, _result?.Columns.Count ?? 0).Select(column => CellText(row, column))));
        }

        return builder.ToString();
    }

    private string CsvWithoutHeader()
    {
        var builder = new StringBuilder();
        foreach (var row in _rows)
        {
            builder.AppendLine(string.Join(",", Enumerable.Range(0, _result?.Columns.Count ?? 0).Select(column => CsvField(CellText(row, column)))));
        }

        return builder.ToString();
    }

    private string TsvWithoutHeader()
    {
        var builder = new StringBuilder();
        foreach (var row in _rows)
        {
            builder.AppendLine(string.Join("\t", Enumerable.Range(0, _result?.Columns.Count ?? 0).Select(column => CellText(row, column))));
        }

        return builder.ToString();
    }

    private string FixedWidth()
    {
        var rows = _rows.Select(row => Enumerable.Range(0, _result?.Columns.Count ?? 0).Select(column => CellText(row, column)).ToArray()).ToArray();
        if (rows.Length == 0)
        {
            return string.Empty;
        }

        var widths = Enumerable.Range(0, rows[0].Length)
            .Select(column => rows.Max(values => values[column].Length))
            .ToArray();
        var builder = new StringBuilder();
        foreach (var values in rows)
        {
            builder.AppendLine(string.Join("  ", values.Select((value, column) => value.PadRight(widths[column]))));
        }

        return builder.ToString();
    }

    private string SqlSelectList()
    {
        var names = ColumnNames;
        var lines = new List<string>(names.Count);
        for (var index = 0; index < names.Count; index++)
        {
            lines.Add(index == names.Count - 1 ? names[index] : names[index] + ",");
        }

        return string.Join(Environment.NewLine, lines);
    }

    private string SqlQuotedSelectList() =>
        string.Join("," + Environment.NewLine, ColumnNames.Select(QuoteIdentifier));

    private string CurrentRowKeyValue()
    {
        var row = CurrentRow();
        if (row is null || _result is null)
        {
            return string.Empty;
        }

        return string.Join(Environment.NewLine,
            Enumerable.Range(0, _result.Columns.Count)
                .Select(column => _result.Columns[column].Name + " = " + CellText(row, column)));
    }

    private string CurrentRowXml()
    {
        var row = CurrentRow();
        if (row is null || _result is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("<row>\n");
        for (var column = 0; column < _result.Columns.Count; column++)
        {
            builder.Append("  <c name=\"").Append(XmlEscape(_result.Columns[column].Name)).Append("\">")
                .Append(XmlEscape(CellText(row, column))).AppendLine("</c>");
        }

        builder.Append("</row>");
        return builder.ToString();
    }

    private string CurrentColumnJson()
    {
        var column = CurrentColumn();
        var values = _rows.Select(row => JsonValue(row.Current(column)));
        return "[" + string.Join(",", values) + "]";
    }

    private string CurrentColumnCommaQuoted()
    {
        var column = CurrentColumn();
        return string.Join(", ", _rows.Select(row => "'" + CellText(row, column).Replace("'", "''", StringComparison.Ordinal) + "'"));
    }

    private string CurrentColumnLineQuoted()
    {
        var column = CurrentColumn();
        return string.Join(Environment.NewLine, _rows.Select(row => "'" + CellText(row, column).Replace("'", "''", StringComparison.Ordinal) + "'"));
    }

    private string ColumnDefinitionTable()
    {
        if (_result is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("name\ttype\tnullable\n");
        foreach (var column in _result.Columns)
        {
            builder.Append(column.Name).Append('\t').Append(column.TypeName).Append('\t').AppendLine(column.Nullable ? "null" : "not null");
        }

        return builder.ToString();
    }

    private string CurrentRowYaml()
    {
        var row = CurrentRow();
        if (row is null || _result is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        for (var column = 0; column < _result.Columns.Count; column++)
        {
            builder.Append(_result.Columns[column].Name).Append(": ").AppendLine(YamlQuote(CellText(row, column)));
        }

        return builder.ToString();
    }

    private string CurrentRowHtml()
    {
        var row = CurrentRow();
        if (row is null || _result is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("<tr>");
        for (var column = 0; column < _result.Columns.Count; column++)
        {
            builder.Append("<td>").Append(XmlEscape(CellText(row, column))).Append("</td>");
        }

        builder.Append("</tr>");
        return builder.ToString();
    }

    private string ResultSummary() =>
        "rows=" + _rows.Count + " columns=" + ColumnNames.Count + " total=" + (_result?.Rows.Count ?? 0);

    private string ResultSchemaJson()
    {
        if (_result is null)
        {
            return "[]";
        }

        var columns = _result.Columns.Select(column =>
            "{\"name\":" + JsonString(column.Name) +
            ",\"type\":" + JsonString(column.TypeName) +
            ",\"nullable\":" + (column.Nullable ? "true" : "false") +
            ",\"primaryKey\":" + (column.IsPrimaryKey ? "true" : "false") + "}");
        return "[" + string.Join(",", columns) + "]";
    }

    private static string JsonProperty(string name) => JsonString(name) + ":";

    private IReadOnlyList<(string Title, Func<string> Format)> ExtendedFormats()
    {
        return new (string, Func<string>)[]
        {
            ("XML 表格", XmlTable),            ("YAML 表格", YamlTable),
            ("JSON Lines", JsonLines),
            ("HTML 列表", HtmlList),
            ("Markdown 列表", MarkdownList),
            ("CSV（无表头）", CsvWithoutHeader),
            ("TSV（无表头）", TsvWithoutHeader),
            ("固定宽度", FixedWidth),
            ("SQL SELECT 列表", SqlSelectList),
            ("SQL 引号 SELECT 列表", SqlQuotedSelectList),
            ("当前行 key=value", CurrentRowKeyValue),
            ("当前行 XML", CurrentRowXml),
            ("当前列 JSON 数组", CurrentColumnJson),
            ("当前列逗号引号", CurrentColumnCommaQuoted),
            ("当前列换行引号", CurrentColumnLineQuoted),
            ("当前列长度统计", CurrentColumnLengthStats),
            ("当前列 NULL 数", CurrentColumnNullCount),
            ("当前列去重数", CurrentColumnDistinctCount),
            ("列定义表", ColumnDefinitionTable),
            ("当前单元格长度", CurrentCellLength),
            ("当前列统计 JSON", CurrentColumnStatsJson),
            ("当前行 YAML", CurrentRowYaml),
            ("当前行 HTML", CurrentRowHtml),
            ("结果摘要", ResultSummary),
            ("结果 schema JSON", ResultSchemaJson),
        }.Concat(ExtraFormats()).Concat(MoreFormats()).ToArray();
    }

    private static string XmlEscape(string value) =>
        value.Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal)
            .Replace("'", "&apos;", StringComparison.Ordinal);

    private static string YamlQuote(string value) =>
        "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal) + "\"";
}
