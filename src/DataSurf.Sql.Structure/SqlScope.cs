namespace DataSurf.Sql.Structure;

/// <summary>文本里出现的一处表引用。Start/Length 指向表名本身，用于定位诊断。</summary>
public sealed record SqlTableRef(string Name, string? Alias, int Start, int Length);

/// <summary>语句作用域分析结果。</summary>
/// <param name="Tables">识别出的表引用清单。</param>
/// <param name="Aliases">表别名集合（大小写不敏感）。</param>
/// <param name="CteNames">WITH 子句定义的 CTE 名字集合。</param>
/// <param name="HasDerivedScope">是否含子查询等派生表，此时列名无法可靠判定。</param>
public sealed record SqlScopeResult(
    IReadOnlyList<SqlTableRef> Tables,
    IReadOnlySet<string> Aliases,
    IReadOnlySet<string> CteNames,
    bool HasDerivedScope);

/// <summary>
/// 提取语句引用了哪些表、各自起了什么别名。只做到“够用”这一层：
/// 不解析子查询与 CTE 的作用域，宁可少报也不乱报。
/// </summary>
public static class SqlScope
{
    private static readonly HashSet<string> Introducers = new(StringComparer.OrdinalIgnoreCase)
    {
        "from", "join", "update", "into"
    };

    /// <summary>提取语句引用的表、别名与 CTE 名字；不解析子查询作用域，拿不准的少报。</summary>
    /// <param name="text">待分析的 SQL 文本。</param>
    /// <returns>表引用、别名、CTE 名字与是否含派生表的分析结果。</returns>
    public static SqlScopeResult Analyze(string text)
    {
        var tokens = SqlLexer.Tokenize(text);
        var tables = new List<SqlTableRef>();
        var aliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ctes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var derived = false;

        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            if (token.Kind != SqlTokenKind.Word)
            {
                continue;
            }

            var word = token.TextOf(text);

            // CTE：with t as (…)，t 是派生表名，不能当成真实表去报"没有这个表"
            if (word.Equals("with", StringComparison.OrdinalIgnoreCase))
            {
                var c = i + 1;
                if (c < tokens.Count && tokens[c].Kind == SqlTokenKind.Word
                    && tokens[c].TextOf(text).Equals("recursive", StringComparison.OrdinalIgnoreCase))
                {
                    c++;
                }

                while (c + 2 < tokens.Count
                       && tokens[c].Kind == SqlTokenKind.Word
                       && tokens[c + 1].Kind == SqlTokenKind.Word
                       && tokens[c + 1].TextOf(text).Equals("as", StringComparison.OrdinalIgnoreCase))
                {
                    ctes.Add(tokens[c].TextOf(text));
                    c += 2;
                    // 跳过 as ( … ) 的内容，括号深度归零后再看有没有逗号接下一个 CTE
                    if (c < tokens.Count && tokens[c].Kind == SqlTokenKind.Punctuation && tokens[c].TextOf(text) == "(")
                    {
                        var depth = 0;
                        while (c < tokens.Count)
                        {
                            if (tokens[c].Kind == SqlTokenKind.Punctuation)
                            {
                                var symbol = tokens[c].TextOf(text);
                                if (symbol == "(")
                                {
                                    depth++;
                                }
                                else if (symbol == ")")
                                {
                                    depth--;
                                    if (depth == 0)
                                    {
                                        c++;
                                        break;
                                    }
                                }
                            }

                            c++;
                        }
                    }

                    if (c < tokens.Count && tokens[c].Kind == SqlTokenKind.Punctuation && tokens[c].TextOf(text) == ",")
                    {
                        c++;
                        continue;
                    }

                    break;
                }
            }

            if (!Introducers.Contains(word))
            {
                continue;
            }

            var j = i + 1;
            // from (select …) 这类派生表：作用域里的列算不出来，整体降级成"不查列名"
            if (j < tokens.Count && tokens[j].Kind == SqlTokenKind.Punctuation && tokens[j].TextOf(text) == "(")
            {
                derived = true;
                continue;
            }

            if (j >= tokens.Count || tokens[j].Kind != SqlTokenKind.Word)
            {
                continue;
            }

            var nameToken = tokens[j];
            var name = nameToken.TextOf(text);

            // schema.table 形式：表名取点号后面那一段
            if (j + 2 < tokens.Count
                && tokens[j + 1].Kind == SqlTokenKind.Punctuation
                && tokens[j + 1].TextOf(text) == "."
                && tokens[j + 2].Kind == SqlTokenKind.Word)
            {
                nameToken = tokens[j + 2];
                name = nameToken.TextOf(text);
                j += 2;
            }

            string? alias = null;
            var k = j + 1;
            if (k < tokens.Count && tokens[k].Kind == SqlTokenKind.Word)
            {
                var candidate = tokens[k].TextOf(text);
                if (candidate.Equals("as", StringComparison.OrdinalIgnoreCase)
                    && k + 1 < tokens.Count
                    && tokens[k + 1].Kind == SqlTokenKind.Word)
                {
                    alias = tokens[k + 1].TextOf(text);
                }
                else if (!Spelling.IsKeyword(candidate) && AliasBoundary(tokens, k + 1, text))
                {
                    alias = candidate;
                }
            }

            tables.Add(new SqlTableRef(name, alias, nameToken.Start, nameToken.Length));
            if (alias is not null)
            {
                aliases.Add(alias);
            }
        }

        return new SqlScopeResult(tables, aliases, ctes, derived);
    }

    /// <summary>
    /// 表名后面那个词到底是不是别名：后面必须紧跟子句、连接符或语句结束。
    /// 否则像 "from users wheer id = 1" 会把打错的关键字当别名吞掉，诊断就报不出来。
    /// </summary>
    private static bool AliasBoundary(IReadOnlyList<SqlToken> tokens, int index, string text)
    {
        if (index >= tokens.Count)
        {
            return true;
        }

        var token = tokens[index];
        if (token.Kind == SqlTokenKind.Word)
        {
            var word = token.TextOf(text);
            return Spelling.IsKeyword(word) || ClauseWords.Contains(word);
        }

        if (token.Kind == SqlTokenKind.Punctuation)
        {
            var symbol = token.TextOf(text);
            return symbol is ";" or ")" or ",";
        }

        return false;
    }

    private static readonly HashSet<string> ClauseWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "cross", "natural", "full", "lateral", "using", "for", "fetch", "window", "returning"
    };
}
