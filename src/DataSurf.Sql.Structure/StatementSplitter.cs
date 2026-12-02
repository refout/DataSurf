namespace DataSurf.Sql.Structure;

/// <summary>
/// 语句切分。只回答“语句从哪到哪”，不理解语义。
/// 字符串、引号标识符、美元引用、行注释与块注释里的分号不算分隔符。
/// </summary>
public static class StatementSplitter
{
    public static IReadOnlyList<TextRange> Split(string text)
    {
        var result = new List<TextRange>();
        if (string.IsNullOrEmpty(text))
        {
            return result;
        }

        var start = -1;
        var index = 0;

        while (index < text.Length)
        {
            var current = text[index];

            if (current is '\'' or '"')
            {
                index = SkipQuoted(text, index, current);
                continue;
            }

            if (current == '$' && TrySkipDollarQuoted(text, index, out var afterDollar))
            {
                index = afterDollar;
                continue;
            }

            if (current == '-' && index + 1 < text.Length && text[index + 1] == '-')
            {
                while (index < text.Length && text[index] is not ('\n' or '\r'))
                {
                    index++;
                }

                continue;
            }

            if (current == '/' && index + 1 < text.Length && text[index + 1] == '*')
            {
                index += 2;
                while (index + 1 < text.Length && !(text[index] == '*' && text[index + 1] == '/'))
                {
                    index++;
                }

                index = Math.Min(index + 2, text.Length);
                continue;
            }

            if (current == ';')
            {
                Append(result, text, start, index);
                start = -1;
                index++;
                continue;
            }

            if (start < 0 && !char.IsWhiteSpace(current))
            {
                start = index;
            }

            index++;
        }

        Append(result, text, start, text.Length);
        return result;
    }

    private static void Append(List<TextRange> result, string text, int start, int end)
    {
        if (start < 0)
        {
            return;
        }

        while (end > start && char.IsWhiteSpace(text[end - 1]))
        {
            end--;
        }

        while (start < end && char.IsWhiteSpace(text[start]))
        {
            start++;
        }

        if (end > start)
        {
            result.Add(new TextRange(start, end - start));
        }
    }

    private static int SkipQuoted(string text, int index, char quote)
    {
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

                return i + 1;
            }

            i++;
        }

        return text.Length;
    }

    private static bool TrySkipDollarQuoted(string text, int index, out int next)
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
