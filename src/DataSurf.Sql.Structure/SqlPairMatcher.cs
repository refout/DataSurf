namespace DataSurf.Sql.Structure;

/// <summary>配对类型：括号族与字符串/引号族。</summary>
public enum SqlPairKind
{
    /// <summary>圆括号 <c>()</c>。</summary>
    Paren,

    /// <summary>方括号 <c>[]</c>。</summary>
    Bracket,

    /// <summary>花括号 <c>{}</c>。</summary>
    Brace,

    /// <summary>单引号字符串 <c>''</c>。</summary>
    SingleQuote,

    /// <summary>双引号或反引号标识符 <c>""</c>。</summary>
    DoubleQuote,

    /// <summary>美元引用字符串 <c>$$</c>。</summary>
    DollarQuote,
}

/// <summary>
/// 一对可配对符号。<see cref="Open"/> 为 -1 表示多余的右半；
/// <see cref="Close"/> 为 -1 表示未闭合。<see cref="Closed"/> 为 false 即问题项。
/// </summary>
public sealed record SqlPair(int Open, int Close, SqlPairKind Kind, bool Closed);

/// <summary>
/// 括号与引号配对：<c>()</c>、<c>[]</c>、<c>{}</c>、<c>''</c>、<c>""</c>、<c>$$</c>。
/// 配对结果只记偏移，界面据此高亮与标红；字符串与注释里的符号由词法层先剥掉，不参与计数。
/// </summary>
public static class SqlPairMatcher
{
    /// <summary>扫描全文，返回全部配对（含未闭合与多余右半）。</summary>
    public static IReadOnlyList<SqlPair> Scan(string text)
    {
        var pairs = new List<SqlPair>();
        if (string.IsNullOrEmpty(text))
        {
            return pairs;
        }

        var stack = new Stack<(int Offset, SqlPairKind Kind)>();
        foreach (var token in SqlLexer.Tokenize(text))
        {
            if (token.Kind == SqlTokenKind.Punctuation)
            {
                ScanPunctuation(text, token, stack, pairs);
                continue;
            }

            if (token.Kind is SqlTokenKind.String or SqlTokenKind.QuotedIdentifier)
            {
                ScanQuote(text, token, pairs);
            }
        }

        foreach (var (offset, kind) in stack)
        {
            pairs.Add(new SqlPair(offset, -1, kind, Closed: false));
        }

        return pairs;
    }

    /// <summary>光标落在某一半上（或紧挨着它）时返回对应的一对，用于高亮配对项。</summary>
    public static SqlPair? At(string text, int caret)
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

    /// <summary>未闭合（左半多、右半缺）的配对；多余右半不在此列。</summary>
    public static IReadOnlyList<SqlPair> Unclosed(string text) =>
        Scan(text).Where(static pair => !pair.Closed && pair.Open >= 0).ToArray();

    private static void ScanPunctuation(
        string text,
        SqlToken token,
        Stack<(int Offset, SqlPairKind Kind)> stack,
        List<SqlPair> pairs)
    {
        var symbol = text[token.Start];
        var openKind = symbol switch
        {
            '(' => SqlPairKind.Paren,
            '[' => SqlPairKind.Bracket,
            '{' => SqlPairKind.Brace,
            _ => SqlPairKind.Paren,
        };

        if (symbol is '(' or '[' or '{')
        {
            stack.Push((token.Start, openKind));
            return;
        }

        var closeKind = symbol switch
        {
            ')' => SqlPairKind.Paren,
            ']' => SqlPairKind.Bracket,
            '}' => SqlPairKind.Brace,
            _ => SqlPairKind.Paren,
        };

        if (symbol is not (')' or ']' or '}'))
        {
            return;
        }

        if (stack.Count == 0 || stack.Peek().Kind != closeKind)
        {
            pairs.Add(new SqlPair(-1, token.Start, closeKind, Closed: false));
            return;
        }

        var open = stack.Pop();
        pairs.Add(new SqlPair(open.Offset, token.Start, open.Kind, Closed: true));
    }

    private static void ScanQuote(string text, SqlToken token, List<SqlPair> pairs)
    {
        var first = text[token.Start];
        var last = token.Start + token.Length - 1;
        var (kind, closed) = first switch
        {
            '\'' => (SqlPairKind.SingleQuote, token.Length >= 2 && text[last] == '\''),
            '"' => (SqlPairKind.DoubleQuote, token.Length >= 2 && text[last] == '"'),
            '`' => (SqlPairKind.DoubleQuote, token.Length >= 2 && text[last] == '`'),
            '[' => (SqlPairKind.Bracket, token.Length >= 2 && text[last] == ']'),
            '$' => (SqlPairKind.DollarQuote, last < text.Length),
            _ => (SqlPairKind.SingleQuote, false),
        };

        pairs.Add(new SqlPair(token.Start, closed ? last : -1, kind, closed));
    }
}
