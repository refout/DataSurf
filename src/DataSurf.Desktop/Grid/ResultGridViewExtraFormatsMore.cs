using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DataSurf.Desktop;

internal sealed partial class ResultGridView
{
    /// <summary>第四批复制格式：SQL 变体、JSON/XML/YAML、文档表格与主流语言字面量。</summary>
    private IReadOnlyList<(string Title, Func<string> Format)> MoreFormats() => new (string, Func<string>)[]
    {
        ("SQL INSERT DO NOTHING", SqlInsertDoNothing),
        ("SQL INSERT RETURNING", SqlInsertReturning),
        ("SQL UPSERT", SqlUpsert),
        ("SQL MERGE 按源表", SqlMergeSource),
        ("SQL UPDATE CASE", SqlUpdateCase),
        ("SQL DELETE 主键列表", SqlDeleteKeys),
        ("SQL CREATE TABLE", SqlCreateTable),
        ("SQL 列注释", SqlColumnComments),
        ("SQL SELECT 字面量", SqlSelectLiterals),
        ("SQL CTE VALUES", SqlCteValues),

        ("JSON 对象数组", JsonObjectArray),
        ("JSON 列数组", JsonColumnArrays),
        ("JSON Lines 数组", JsonLinesArray),
        ("JSON 仅非空", JsonNonNull),
        ("JSON 分组嵌套", JsonGrouped),
        ("JSON Schema 骨架", JsonSchema),
        ("JSON 扁平键值", JsonFlatPairs),
        ("JSON 数组对", JsonPairs),

        ("XML 带声明", XmlDeclaration),
        ("XML CDATA", XmlCdata),
        ("YAML 块", YamlBlock),
        ("YAML 内联", YamlInline),
        ("TOML 数组", TomlArray),
        ("INI 段", IniSection),

        ("Markdown 居中", () => MarkdownAlign(":---:")),
        ("Markdown 紧凑", MarkdownCompact),
        ("MediaWiki 表格", MediaWikiTable),
        ("Textile 表格", TextileTable),
        ("BBCode 表格", BbCodeTable),
        ("Org-mode 表格", OrgTable),
        ("DokuWiki 表格", DokuTable),
        ("CSV CRLF", () => DelimitedMore(',', true, "\r\n")),
        ("CSV 无表头", () => DelimitedMore(',', false, "\n")),
        ("TSV 无表头", () => DelimitedMore('\t', false, "\n")),
        ("PSV", () => DelimitedMore('|', true, "\n")),
        ("Excel 公式数组", ExcelFormulaArray),
        ("HTML 带类名", HtmlClassTable),
        ("HTML 语义表格", HtmlSemanticTable),

        ("Python pandas 字典", PythonPandas),
        ("Python SQLAlchemy", PythonSqlAlchemy),
        ("Java List.of", JavaListOf),
        ("C# List", CSharpList),
        ("TypeScript const", TypeScriptConst),
        ("Go map slice", GoMapSlice),
        ("Rust vec", RustVec),
        ("Kotlin listOf", KotlinListOf),
        ("Swift 数组", SwiftArray),
        ("PHP 关联数组", PhpAssoc),
        ("Ruby 数组", RubyArray),
        ("R data.frame", RDataFrame),
    };

    private string SqlInsertDoNothing() =>
        "insert into " + TableName() + " (" + ColumnList() + ")\nvalues\n" + RowValues(false) + "\non conflict do nothing;";

    private string SqlInsertReturning() =>
        "insert into " + TableName() + " (" + ColumnList() + ")\nvalues\n" + RowValues(false) + "\nreturning *;";

    private string SqlUpsert() =>
        "insert into " + TableName() + " (" + ColumnList() + ")\nvalues\n" + RowValues(false) +
        "\non conflict (" + QuoteIdentifier(_result!.Columns[0].Name) + ") do update set " +
        string.Join(", ", _result.Columns.Skip(1).Select(column =>
            QuoteIdentifier(column.Name) + " = excluded." + QuoteIdentifier(column.Name))) + ";";

    private string SqlMergeSource() =>
        "merge into " + TableName() + " t\nusing (values\n" + RowValues(true) +
        "\n) s (" + ColumnList() + ") on s." + QuoteIdentifier(_result!.Columns[0].Name) + " = t." + QuoteIdentifier(_result.Columns[0].Name) +
        "\nwhen matched then update set " + string.Join(", ", _result.Columns.Skip(1).Select(column =>
            QuoteIdentifier(column.Name) + " = s." + QuoteIdentifier(column.Name))) +
        "\nwhen not matched then insert (" + ColumnList() + ") values (" +
        string.Join(", ", _result.Columns.Select(column => "s." + QuoteIdentifier(column.Name))) + ");";

    private string SqlUpdateCase()
    {
        var key = _result!.Columns[0].Name;
        var value = _result.Columns.Count > 1 ? _result.Columns[1].Name : key;
        var cases = string.Join("\n    ", _rows.Select(row =>
            "when " + QuoteIdentifier(key) + " = " + SqlValue(row.Current(0)) + " then " + SqlValue(row.Current(1))));
        return "update " + TableName() + "\nset " + QuoteIdentifier(value) + " = case\n    " + cases +
               "\n    else " + QuoteIdentifier(value) + "\nend\nwhere " + QuoteIdentifier(key) + " in (" +
               string.Join(", ", _rows.Select(row => SqlValue(row.Current(0)))) + ");";
    }

    private string SqlDeleteKeys()
    {
        var keys = string.Join(", ", _rows.Select(row => SqlValue(row.Current(0))));
        return "delete from " + TableName() + "\nwhere " + QuoteIdentifier(_result!.Columns[0].Name) + " in (" + keys + ");";
    }

    private string SqlCreateTable()
    {
        var columns = _result!.Columns.Select((column, index) =>
            "    " + QuoteIdentifier(column.Name) + " " + column.TypeName + (column.Nullable ? string.Empty : " not null"));
        return "create table " + TableName() + " (\n" + string.Join(",\n", columns) + "\n);";
    }

    private string SqlColumnComments() =>
        string.Join(Environment.NewLine, _result!.Columns.Select(column =>
            "comment on column " + TableName() + "." + QuoteIdentifier(column.Name) + " is '" +
            column.Name.Replace("'", "''", StringComparison.Ordinal) + "';"));

    private string SqlSelectLiterals() =>
        string.Join(Environment.NewLine + "union all" + Environment.NewLine, _rows.Select(row =>
            "select " + string.Join(", ", Enumerable.Range(0, _result!.Columns.Count)
                .Select(column => SqlValue(row.Current(column)) + " as " + QuoteIdentifier(_result.Columns[column].Name)))));

    private string SqlCteValues() =>
        "with data (" + ColumnList() + ") as (\nvalues\n" + RowValues(true) + "\n)\nselect *\nfrom data;";

    private string JsonObjectArray() =>
        "[" + string.Join(",", _rows.Select(row => "{" + string.Join(",", Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => JsonString(_result.Columns[column].Name) + ":" + JsonValue(row.Current(column)))) + "}")) + "]";

    private string JsonColumnArrays() =>
        "{" + string.Join(",", Enumerable.Range(0, _result!.Columns.Count).Select(column =>
            JsonString(_result.Columns[column].Name) + ":[" +
            string.Join(",", _rows.Select(row => JsonValue(row.Current(column)))) + "]")) + "}";

    private string JsonLinesArray() =>
        "[" + string.Join(",", _rows.Select(row => "{" + string.Join(",", Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => JsonString(_result.Columns[column].Name) + ":" + JsonValue(row.Current(column)))) + "}")) + "]";

    private string JsonNonNull() =>
        "[" + string.Join(",", _rows.Select(row => "{" + string.Join(",", Enumerable.Range(0, _result!.Columns.Count)
            .Where(column => row.Current(column) is not null and not DBNull)
            .Select(column => JsonString(_result.Columns[column].Name) + ":" + JsonValue(row.Current(column)))) + "}")) + "]";

    private string JsonGrouped()
    {
        var groups = _rows.GroupBy(row => Format(row.Current(0)));
        return "{" + string.Join(",", groups.Select(group =>
            JsonString(group.Key) + ":[" + string.Join(",", group.Select(row =>
                "{" + string.Join(",", Enumerable.Range(1, Math.Max(0, _result!.Columns.Count - 1))
                    .Select(column => JsonString(_result.Columns[column].Name) + ":" + JsonValue(row.Current(column)))) + "}")) + "]")) + "}";
    }

    private string JsonSchema() =>
        "{" + string.Join(",", _result!.Columns.Select(column =>
            JsonString(column.Name) + ":{" + JsonString("type") + ":" + JsonString(column.TypeName) +
            "," + JsonString("nullable") + ":" + (column.Nullable ? "true" : "false") + "}")) + "}";

    private string JsonFlatPairs()
    {
        if (_result!.Columns.Count < 2)
        {
            return JsonObjectArray();
        }

        return "{" + string.Join(",", _rows.Select(row =>
            JsonString(Format(row.Current(0))) + ":" + JsonValue(row.Current(1)))) + "}";
    }

    private string JsonPairs() =>
        "[" + string.Join(",", _rows.Select(row => "[" + JsonValue(row.Current(0)) + "," + JsonValue(row.Current(1)) + "]")) + "]";

    private string XmlDeclaration() =>
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<rows>\n" + XmlRows() + "\n</rows>";

    private string XmlCdata() =>
        "<rows>\n" + string.Join("\n", _rows.Select(row =>
            "  <row>" + string.Join(string.Empty, Enumerable.Range(0, _result!.Columns.Count)
                .Select(column => "<" + _result.Columns[column].Name + "><![CDATA[" + Format(row.Current(column)) + "]]></" + _result.Columns[column].Name + ">")) + "</row>")) + "\n</rows>";

    private string YamlBlock() =>
        string.Join("\n", _rows.Select(row => "- " + string.Join("\n  ", Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => _result.Columns[column].Name + ": " + YamlValue(Format(row.Current(column)))))));

    private string YamlInline() =>
        "[" + string.Join(", ", _rows.Select(row => "{" + string.Join(", ", Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => _result.Columns[column].Name + ": " + YamlValue(Format(row.Current(column))))) + "}")) + "]";

    private string TomlArray() =>
        string.Join("\n", _rows.Select(row => "[[" + TableName() + "]]\n" + string.Join("\n", Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => _result.Columns[column].Name + " = " + TomlValue(row.Current(column))))));

    private string IniSection() =>
        "[" + TableName() + "]\n" + string.Join("\n", Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => _result.Columns[column].Name + "=" + Format(_rows[0].Current(column))));

    private string MarkdownAlign(string separator) =>
        "| " + string.Join(" | ", _result!.Columns.Select(column => column.Name)) + " |\n| " +
        string.Join(" | ", _result.Columns.Select(_ => separator)) + " |\n" +
        string.Join("\n", _rows.Select(row => "| " + string.Join(" | ", Enumerable.Range(0, _result.Columns.Count)
            .Select(column => Md(Format(row.Current(column))))) + " |"));

    private string MarkdownCompact() =>
        "|" + string.Join("|", _result!.Columns.Select(column => column.Name)) + "|\n|" +
        string.Join("|", _result.Columns.Select(_ => "---")) + "|\n" +
        string.Join("\n", _rows.Select(row => "|" + string.Join("|", Enumerable.Range(0, _result.Columns.Count)
            .Select(column => Md(Format(row.Current(column))))) + "|"));

    private string MediaWikiTable() =>
        "{| class=\"wikitable\"\n|-\n! " + string.Join(" !! ", _result!.Columns.Select(column => column.Name)) +
        "\n" + string.Join("\n", _rows.Select(row => "|-\n| " + string.Join(" || ", Enumerable.Range(0, _result.Columns.Count)
            .Select(column => Format(row.Current(column))))) + "\n|}");

    private string TextileTable() =>
        "|_. " + string.Join(" |_. ", _result!.Columns.Select(column => column.Name)) + " |\n" +
        string.Join("\n", _rows.Select(row => "| " + string.Join(" | ", Enumerable.Range(0, _result.Columns.Count)
            .Select(column => Format(row.Current(column)))) + " |"));

    private string BbCodeTable() =>
        "[table]\n[tr]" + string.Join(string.Empty, _result!.Columns.Select(column => "[th]" + column.Name + "[/th]")) + "[/tr]\n" +
        string.Join("\n", _rows.Select(row => "[tr]" + string.Join(string.Empty, Enumerable.Range(0, _result.Columns.Count)
            .Select(column => "[td]" + Format(row.Current(column)) + "[/td]"))) + "[/tr]") + "\n[/table]";

    private string OrgTable() =>
        "| " + string.Join(" | ", _result!.Columns.Select(column => column.Name)) + " |\n|" +
        string.Join("+", _result.Columns.Select(_ => "---")) + "|\n" +
        string.Join("\n", _rows.Select(row => "| " + string.Join(" | ", Enumerable.Range(0, _result.Columns.Count)
            .Select(column => Format(row.Current(column)))) + " |"));

    private string DokuTable() =>
        "^ " + string.Join(" ^ ", _result!.Columns.Select(column => column.Name)) + " ^\n" +
        string.Join("\n", _rows.Select(row => "| " + string.Join(" | ", Enumerable.Range(0, _result.Columns.Count)
            .Select(column => Format(row.Current(column)))) + " |"));

    private string DelimitedMore(char delimiter, bool header, string newline)
    {
        var lines = new List<string>();
        if (header)
        {
            lines.Add(string.Join(delimiter, _result!.Columns.Select(column => CsvField(column.Name))));
        }

        lines.AddRange(_rows.Select(row => string.Join(delimiter, Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => CsvField(Format(row.Current(column)))))));
        return string.Join(newline, lines);
    }

    private string ExcelFormulaArray() =>
        "={" + string.Join(";", _rows.Select(row => string.Join(",", Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => row.Current(column) is null or DBNull ? "0" : Format(row.Current(column)))))) + "}";

    private string HtmlClassTable() =>
        "<table class=\"result\">\n  <thead><tr>" + string.Join(string.Empty, _result!.Columns.Select(column => "<th>" + XmlText(column.Name) + "</th>")) +
        "</tr></thead>\n  <tbody>\n" + string.Join("\n", _rows.Select(row => "    <tr>" +
            string.Join(string.Empty, Enumerable.Range(0, _result.Columns.Count).Select(column => "<td>" + XmlText(Format(row.Current(column))) + "</td>"))) + "</tr>") +
        "\n  </tbody>\n</table>";

    private string HtmlSemanticTable() =>
        "<table>\n<caption>" + XmlText(TableName()) + "</caption>\n<thead><tr>" +
        string.Join(string.Empty, _result!.Columns.Select(column => "<th scope=\"col\">" + XmlText(column.Name) + "</th>")) +
        "</tr></thead>\n<tbody>\n" + string.Join("\n", _rows.Select(row => "<tr>" +
            string.Join(string.Empty, Enumerable.Range(0, _result.Columns.Count).Select(column => "<td>" + XmlText(Format(row.Current(column))) + "</td>"))) + "</tr>") +
        "\n</tbody>\n</table>";

    private string PythonPandas() =>
        "[" + string.Join(", ", _rows.Select(row => "{" + string.Join(", ", Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => PythonKey(_result.Columns[column].Name) + ": " + PyValue(row.Current(column)))) + "}")) + "]";

    private string PythonSqlAlchemy() =>
        "[" + string.Join(", ", _rows.Select(row => TableName() + ". ** {" + string.Join(", ", Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => PythonKey(_result.Columns[column].Name) + ": " + PyValue(row.Current(column)))) + "}")) + "]";

    private string JavaListOf() =>
        "List.of(" + string.Join(", ", _rows.Select(row => "Map.of(" + string.Join(", ", Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => JsonString(_result.Columns[column].Name) + ", " + JavaValue(row.Current(column)))) + ")")) + ")";

    private string CSharpList() =>
        "new List<Dictionary<string, object?>> {" + string.Join(",", _rows.Select(row => "new() {" +
            string.Join(",", Enumerable.Range(0, _result!.Columns.Count)
                .Select(column => "[" + JsonString(_result.Columns[column].Name) + "] = " + JavaValue(row.Current(column)))) + "}")) + "}";

    private string TypeScriptConst() =>
        "const rows: Array<Record<string, unknown>> = [" + string.Join(",", _rows.Select(row => "{" +
            string.Join(",", Enumerable.Range(0, _result!.Columns.Count)
                .Select(column => _result.Columns[column].Name + ": " + JsonValue(row.Current(column)))) + "}")) + "];";

    private string GoMapSlice() =>
        "[]map[string]any{" + string.Join(",", _rows.Select(row => "{" +
            string.Join(",", Enumerable.Range(0, _result!.Columns.Count)
                .Select(column => JsonString(_result.Columns[column].Name) + ": " + JsonValue(row.Current(column)))) + "}")) + "}";

    private string RustVec() =>
        "vec![" + string.Join(",", _rows.Select(row => "[" + string.Join(",", Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => JsonValue(row.Current(column)))) + "]")) + "]";

    private string KotlinListOf() =>
        "listOf(" + string.Join(", ", _rows.Select(row => "mapOf(" + string.Join(", ", Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => JsonString(_result.Columns[column].Name) + " to " + JavaValue(row.Current(column)))) + ")")) + ")";

    private string SwiftArray() =>
        "[" + string.Join(", ", _rows.Select(row => "[" + string.Join(", ", Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => JsonValue(row.Current(column)))) + "]")) + "]";

    private string PhpAssoc() =>
        "[" + string.Join(",", _rows.Select(row => "[" + string.Join(",", Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => JsonString(_result.Columns[column].Name) + " => " + JsonValue(row.Current(column)))) + "]")) + "]";

    private string RubyArray() =>
        "[" + string.Join(", ", _rows.Select(row => "{" + string.Join(", ", Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => RubyKey(_result.Columns[column].Name) + " => " + JsonValue(row.Current(column)))) + "}")) + "]";

    private string RDataFrame() =>
        "data.frame(" + string.Join(", ", Enumerable.Range(0, _result!.Columns.Count).Select(column =>
            _result.Columns[column].Name + " = c(" + string.Join(", ", _rows.Select(row => RValue(row.Current(column)))) + ")")) + ")";

    private string TableName() => "table_name";

    private string ColumnList() => string.Join(", ", _result!.Columns.Select(column => QuoteIdentifier(column.Name)));

    private string RowValues(bool parenthesized)
    {
        var rows = _rows.Select(row => "(" + string.Join(", ", Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => SqlValue(row.Current(column)))) + ")");
        return parenthesized ? string.Join(",\n", rows) : string.Join(",\n", rows);
    }

    private static string YamlValue(string value) =>
        value.Length == 0 || value.Any(ch => ":#[]{},&*!|>'\"%@`".Contains(ch)) ? JsonString(value) : value;

    private static string TomlValue(object? value) => value switch
    {
        null or DBNull => "\"\"",
        bool flag => flag ? "true" : "false",
        sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal =>
            System.Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0",
        _ => JsonString(Format(value)),
    };

    private static string Md(string value) => value.Replace("|", "\\|", StringComparison.Ordinal).ReplaceLineEndings(" ");

    private static string XmlText(string value) =>
        value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private static string PythonKey(string value) => JsonString(value);

    private static string RubyKey(string value) => ":" + RegexSafe(value);

    private static string RegexSafe(string value) => new(value.Select(ch => char.IsLetterOrDigit(ch) || ch == '_' ? ch : '_').ToArray());

    private string XmlRows() =>
        string.Join("\n", _rows.Select(row => "  <row>" + string.Join(string.Empty, Enumerable.Range(0, _result!.Columns.Count)
            .Select(column => "<" + _result.Columns[column].Name + ">" + XmlText(Format(row.Current(column))) + "</" + _result.Columns[column].Name + ">")) + "</row>"));
}
