namespace DataSurf.Sql.Structure;

/// <summary>提示等级：错误画实心波浪线，警告画虚下划线，两者分开开关。</summary>
public enum SqlDiagnosticSeverity
{
    /// <summary>阻断性问题，如未闭合符号、表或列不存在。</summary>
    Error,

    /// <summary>提示性问题，如关键字拼写可疑。</summary>
    Warning,
}

/// <summary>一处诊断。区间指向原文，界面按区间染色。</summary>
public sealed record SqlDiagnostic(
    int Start,
    int Length,
    string Word,
    string Message,
    string? Suggestion,
    SqlDiagnosticSeverity Severity = SqlDiagnosticSeverity.Error);

/// <summary>
/// 结构检查：不连库，只拿当前连接的元数据快照比对。
/// 规则分三类——括号与表在不在、关键字拼错（警告）、列名在不在；
/// 拿不准的一律不报，宁可漏也不制造噪音。
/// </summary>
public static class SqlDiagnostics
{
    /// <summary>
    /// 对当前文本做离线结构检查：括号/引号配对、关键字拼写、表名与列名是否存在；拿不准的不报。
    /// </summary>
    /// <param name="text">待检查的 SQL 文本。</param>
    /// <param name="schema">表名到列名清单的映射，来自当前连接的元数据快照。</param>
    /// <returns>按起始位置排序的诊断清单。</returns>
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

        // 括号与引号不配对和连库无关，先查：() [] {} '' "" $$
        foreach (var pair in SqlPairMatcher.Scan(text))
        {
            if (pair.Close < 0 && pair.Open >= 0)
            {
                result.Add(new SqlDiagnostic(pair.Open, 1, PairSymbol(pair.Kind), UnclosedMessage(pair.Kind), null));
            }
            else if (pair.Open < 0 && pair.Close >= 0)
            {
                result.Add(new SqlDiagnostic(pair.Close, 1, PairSymbol(pair.Kind), "多了右符号", null));
            }
        }

        var tables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var knownTable = false;

        foreach (var table in scope.Tables)
        {
            // CTE 名字是派生表，库里本来就没有，不报
            if (scope.CteNames.Contains(table.Name) || !tables.Add(table.Name))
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

        // 派生表（CTE、from (select …)）里的列算不出来，只查关键字拼写
        var checkColumns = knownTable && !scope.HasDerivedScope && scope.CteNames.Count == 0;

        var seen = new HashSet<int>();
        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            if (token.Kind != SqlTokenKind.Word)
            {
                continue;
            }

            var word = token.TextOf(text);
            if (Spelling.IsKeyword(word) || tables.Contains(word) || scope.Aliases.Contains(word)
                || scope.CteNames.Contains(word))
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

            if (!seen.Add(token.Start))
            {
                continue;
            }

            // 先看是不是关键字打错：只认距离 1 的唯一候选，画警告不画错误。
            // 已有的列名优先，避免把 id 这类短词误判成 is。
            if (word.Length >= 3 && !columns.Contains(word)
                && Spelling.Suggest(word, Spelling.Keywords, maxDistance: 1) is { } keyword)
            {
                result.Add(new SqlDiagnostic(
                    token.Start,
                    token.Length,
                    word,
                    "关键字可能有误，是否是 " + keyword.ToLowerInvariant(),
                    keyword,
                    SqlDiagnosticSeverity.Warning));
                continue;
            }

            if (!checkColumns || columns.Contains(word))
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

    private static string PairSymbol(SqlPairKind kind) => kind switch
    {
        SqlPairKind.Paren => "(",
        SqlPairKind.Bracket => "[",
        SqlPairKind.Brace => "{",
        SqlPairKind.SingleQuote => "'",
        SqlPairKind.DoubleQuote => "\"",
        SqlPairKind.DollarQuote => "$$",
        _ => "(",
    };

    private static string UnclosedMessage(SqlPairKind kind) => kind switch
    {
        SqlPairKind.Paren => "左括号没有闭合",
        SqlPairKind.Bracket => "方括号没有闭合",
        SqlPairKind.Brace => "花括号没有闭合",
        SqlPairKind.SingleQuote => "字符串引号没有闭合",
        SqlPairKind.DoubleQuote => "引号标识符没有闭合",
        SqlPairKind.DollarQuote => "美元引用没有闭合",
        _ => "符号没有闭合",
    };

    private static IReadOnlyList<SqlDiagnostic> Sort(List<SqlDiagnostic> diagnostics) =>
        diagnostics.Count <= 1
            ? diagnostics
            : diagnostics.OrderBy(static d => d.Start).ToArray();
}
