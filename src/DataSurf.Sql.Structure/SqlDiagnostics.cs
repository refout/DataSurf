namespace DataSurf.Sql.Structure;

/// <summary>一处诊断。区间指向原文，界面按区间染色。</summary>
public sealed record SqlDiagnostic(int Start, int Length, string Word, string Message, string? Suggestion);

/// <summary>
/// 结构检查：不连库，只拿当前连接的元数据快照比对。
/// 规则只有两条——表在不在、列在不在；不认识的词一律不报，避免制造噪音。
/// </summary>
public static class SqlDiagnostics
{
    public static IReadOnlyList<SqlDiagnostic> Run(
        string text,
        IReadOnlyDictionary<string, IReadOnlyList<string>> schema)
    {
        var result = new List<SqlDiagnostic>();
        if (string.IsNullOrEmpty(text))
        {
            return result;
        }

        var tokens = SqlLexer.Tokenize(text);
        var scope = SqlScope.Analyze(text);

        // 括号不配对与连库无关，先查
        foreach (var pair in SqlBrackets.Scan(text))
        {
            if (pair.Close < 0)
            {
                result.Add(new SqlDiagnostic(pair.Open, 1, "(", "左括号没有闭合", null));
            }
            else if (pair.Open < 0)
            {
                result.Add(new SqlDiagnostic(pair.Close, 1, ")", "多了右括号", null));
            }
        }

        var tables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var knownTable = false;

        foreach (var table in scope.Tables)
        {
            if (!tables.Add(table.Name))
            {
                continue;
            }

            if (schema.TryGetValue(table.Name, out var tableColumns))
            {
                knownTable = true;
                foreach (var column in tableColumns)
                {
                    columns.Add(column);
                }
            }
            else
            {
                result.Add(new SqlDiagnostic(
                    table.Start,
                    table.Length,
                    table.Name,
                    "当前连接里没有这个表",
                    null));
            }
        }

        if (!knownTable)
        {
            return Sort(result);
        }

        var seen = new HashSet<int>();
        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            if (token.Kind != SqlTokenKind.Word)
            {
                continue;
            }

            var word = token.TextOf(text);
            if (Spelling.IsKeyword(word) || tables.Contains(word) || scope.Aliases.Contains(word))
            {
                continue;
            }

            // 限定名的前一段（o.usr_id 里的 o）不当作列名
            if (i + 1 < tokens.Count && tokens[i + 1].Kind == SqlTokenKind.Punctuation && tokens[i + 1].TextOf(text) == ".")
            {
                continue;
            }

            // 函数调用（now() 里的 now）不当作列名
            if (i + 1 < tokens.Count && tokens[i + 1].Kind == SqlTokenKind.Punctuation && tokens[i + 1].TextOf(text) == "(")
            {
                continue;
            }

            // select id as uid 里的 uid 是新起的别名，不是列
            if (i > 0 && tokens[i - 1].Kind == SqlTokenKind.Word
                && tokens[i - 1].TextOf(text).Equals("as", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (columns.Contains(word) || !seen.Add(token.Start))
            {
                continue;
            }

            var suggestion = Spelling.Suggest(word, columns);
            result.Add(new SqlDiagnostic(
                token.Start,
                token.Length,
                word,
                suggestion is null ? "列名不存在" : "列名不存在，是否要写 " + suggestion,
                suggestion));
        }

        return Sort(result);
    }

    private static IReadOnlyList<SqlDiagnostic> Sort(List<SqlDiagnostic> diagnostics) =>
        diagnostics.Count <= 1
            ? diagnostics
            : diagnostics.OrderBy(static d => d.Start).ToArray();
}
