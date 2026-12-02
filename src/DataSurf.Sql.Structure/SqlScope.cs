namespace DataSurf.Sql.Structure;

/// <summary>文本里出现的一处表引用。Start/Length 指向表名本身，用于定位诊断。</summary>
public sealed record SqlTableRef(string Name, string? Alias, int Start, int Length);

public sealed record SqlScopeResult(IReadOnlyList<SqlTableRef> Tables, IReadOnlySet<string> Aliases);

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

    public static SqlScopeResult Analyze(string text)
    {
        var tokens = SqlLexer.Tokenize(text);
        var tables = new List<SqlTableRef>();
        var aliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            if (token.Kind != SqlTokenKind.Word || !Introducers.Contains(token.TextOf(text)))
            {
                continue;
            }

            var j = i + 1;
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
                else if (!Spelling.IsKeyword(candidate))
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

        return new SqlScopeResult(tables, aliases);
    }
}
