namespace DataSurf.Sql.Structure;

/// <summary>词法单元类别。</summary>
public enum SqlTokenKind
{
    /// <summary>标识符、关键字或带前缀的词。</summary>
    Word,

    /// <summary>数值字面量。</summary>
    Number,

    /// <summary>单引号或美元引用的字符串。</summary>
    String,

    /// <summary>双引号、反引号或方括号包裹的标识符。</summary>
    QuotedIdentifier,

    /// <summary>行注释或块注释。</summary>
    Comment,

    /// <summary>运算符与分隔符等标点。</summary>
    Punctuation
}

/// <summary>词法单元。只记位置，文本回原文取，避免为每个 token 复制字符串。</summary>
public readonly record struct SqlToken(SqlTokenKind Kind, int Start, int Length)
{
    /// <summary>从原文取出本词法单元覆盖的文本。</summary>
    /// <param name="source">原文本。</param>
    /// <returns>词法单元对应的子串。</returns>
    public string TextOf(string source) => source.Substring(Start, Length);
}

/// <summary>
/// 手写词法：字符串、引号标识符、美元引用、行注释、块注释、数字、标识符。
/// 语法高亮、诊断、补全共用这一份切词结果，三处的“什么算一个词”必须一致。
/// </summary>
public static class SqlLexer
{
    /// <summary>把 SQL 文本切成语法高亮、诊断、补全共用的词法单元序列。</summary>
    /// <param name="text">待切词的 SQL 文本。</param>
    /// <returns>按原文顺序排列的词法单元清单。</returns>
    public static IReadOnlyList<SqlToken> Tokenize(string text)
    {
        var tokens = new List<SqlToken>();
        if (string.IsNullOrEmpty(text))
        {
            return tokens;
        }

        var index = 0;
        while (index < text.Length)
        {
            var current = text[index];

            if (char.IsWhiteSpace(current))
            {
                index++;
                continue;
            }

            if (current == '-' && index + 1 < text.Length && text[index + 1] == '-')
            {
                var start = index;
                index += 2;
                while (index < text.Length && text[index] is not ('\n' or '\r'))
                {
                    index++;
                }

                tokens.Add(new SqlToken(SqlTokenKind.Comment, start, index - start));
                continue;
            }

            if (current == '/' && index + 1 < text.Length && text[index + 1] == '*')
            {
                var start = index;
                index += 2;
                while (index + 1 < text.Length && !(text[index] == '*' && text[index + 1] == '/'))
                {
                    index++;
                }

                index = Math.Min(index + 2, text.Length);
                tokens.Add(new SqlToken(SqlTokenKind.Comment, start, index - start));
                continue;
            }

            if (current == '\'')
            {
                index = ReadQuoted(tokens, text, index, '\'', SqlTokenKind.String);
                continue;
            }

            if (current == '"')
            {
                index = ReadQuoted(tokens, text, index, '"', SqlTokenKind.QuotedIdentifier);
                continue;
            }

            if (current == '`')
            {
                index = ReadQuoted(tokens, text, index, '`', SqlTokenKind.QuotedIdentifier);
                continue;
            }

            if (current == '[')
            {
                index = ReadBracketed(tokens, text, index);
                continue;
            }

            if (current == '$')
            {
                if (TryReadDollarQuoted(text, index, out var afterDollar))
                {
                    tokens.Add(new SqlToken(SqlTokenKind.String, index, afterDollar - index));
                    index = afterDollar;
                    continue;
                }

                if (index + 1 < text.Length && char.IsDigit(text[index + 1]))
                {
                    var start = index;
                    index++;
                    while (index < text.Length && char.IsDigit(text[index]))
                    {
                        index++;
                    }

                    tokens.Add(new SqlToken(SqlTokenKind.Word, start, index - start));
                    continue;
                }

                tokens.Add(new SqlToken(SqlTokenKind.Punctuation, index, 1));
                index++;
                continue;
            }

            if (char.IsDigit(current))
            {
                var start = index;
                while (index < text.Length && (char.IsDigit(text[index]) || text[index] == '.'))
                {
                    index++;
                }

                if (index < text.Length && (text[index] is 'e' or 'E'))
                {
                    var probe = index + 1;
                    if (probe < text.Length && (text[probe] is '+' or '-'))
                    {
                        probe++;
                    }

                    if (probe < text.Length && char.IsDigit(text[probe]))
                    {
                        index = probe;
                        while (index < text.Length && char.IsDigit(text[index]))
                        {
                            index++;
                        }
                    }
                }

                tokens.Add(new SqlToken(SqlTokenKind.Number, start, index - start));
                continue;
            }

            if (IsWordStart(current))
            {
                var start = index;
                index++;
                while (index < text.Length && IsWordPart(text[index]))
                {
                    index++;
                }

                tokens.Add(new SqlToken(SqlTokenKind.Word, start, index - start));
                continue;
            }

            tokens.Add(new SqlToken(SqlTokenKind.Punctuation, index, 1));
            index++;
        }

        return tokens;
    }

    private static bool IsWordStart(char c) => char.IsLetter(c) || c is '_' or '@';

    private static bool IsWordPart(char c) => char.IsLetterOrDigit(c) || c is '_' or '$' or '@';

    private static int ReadQuoted(List<SqlToken> tokens, string text, int index, char quote, SqlTokenKind kind)
    {
        var start = index;
        var i = index + 1;
        while (i < text.Length)
        {
            if (text[i] == quote)
            {
                if (i + 1 < text.Length && text[i + 1] == quote)
                {
                    i += 2;
                    continue;
                }

                i++;
                break;
            }

            i++;
        }

        i = Math.Min(i, text.Length);
        tokens.Add(new SqlToken(kind, start, i - start));
        return i;
    }

    private static int ReadBracketed(List<SqlToken> tokens, string text, int index)
    {
        var start = index;
        var i = index + 1;
        while (i < text.Length)
        {
            if (text[i] == ']')
            {
                if (i + 1 < text.Length && text[i + 1] == ']')
                {
                    i += 2;
                    continue;
                }

                i++;
                break;
            }

            i++;
        }

        i = Math.Min(i, text.Length);
        tokens.Add(new SqlToken(SqlTokenKind.QuotedIdentifier, start, i - start));
        return i;
    }

    private static bool TryReadDollarQuoted(string text, int index, out int next)
    {
        next = index;
        var closing = index + 1;
        while (closing < text.Length && (char.IsLetterOrDigit(text[closing]) || text[closing] == '_'))
        {
            closing++;
        }

        if (closing >= text.Length || text[closing] != '$')
        {
            return false;
        }

        var tag = text.Substring(index, closing - index + 1);
        var end = text.IndexOf(tag, closing + 1, StringComparison.Ordinal);
        next = end < 0 ? text.Length : end + tag.Length;
        return true;
    }
}
