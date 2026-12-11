namespace DataSurf.Sql.Structure;

/// <summary>一对括号。Close 为 -1 表示未闭合，Open 为 -1 表示多余的右括号。</summary>
public sealed record SqlBracketPair(int Open, int Close);

/// <summary>
/// 括号配对。字符串、注释、引号标识符里的括号不参与配对，
/// 因此“这段是不是在括号里”不能用简单计数回答。
/// </summary>
public static class SqlBrackets
{
    /// <summary>扫描文本里的括号配对；字符串、注释、引号标识符内的括号不参与。</summary>
    /// <param name="text">待扫描的 SQL 文本。</param>
    /// <returns>配对清单；未闭合的左括号 Close 为 -1，多余右括号 Open 为 -1。</returns>
    public static IReadOnlyList<SqlBracketPair> Scan(string text)
    {
        var pairs = new List<SqlBracketPair>();
        if (string.IsNullOrEmpty(text))
        {
            return pairs;
        }

        var stack = new Stack<int>();
        foreach (var token in SqlLexer.Tokenize(text))
        {
            if (token.Kind != SqlTokenKind.Punctuation)
            {
                continue;
            }

            var symbol = text[token.Start];
            if (symbol == '(')
            {
                stack.Push(token.Start);
            }
            else if (symbol == ')')
            {
                if (stack.Count > 0)
                {
                    pairs.Add(new SqlBracketPair(stack.Pop(), token.Start));
                }
                else
                {
                    pairs.Add(new SqlBracketPair(-1, token.Start));
                }
            }
        }

        foreach (var open in stack)
        {
            pairs.Add(new SqlBracketPair(open, -1));
        }

        return pairs;
    }

    /// <summary>光标落在某个括号上（或紧挨着它）时返回对应的一对，用于高亮配对。</summary>
    public static SqlBracketPair? At(string text, int caret)
    {
        foreach (var pair in Scan(text))
        {
            if (pair.Open >= 0 && (caret == pair.Open || caret == pair.Open + 1))
            {
                return pair;
            }

            if (pair.Close >= 0 && (caret == pair.Close || caret == pair.Close + 1))
            {
                return pair;
            }
        }

        return null;
    }
}
