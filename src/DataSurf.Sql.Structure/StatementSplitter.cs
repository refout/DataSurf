namespace DataSurf.Sql.Structure;

/// <summary>
/// 语句切分。只回答“语句从哪到哪”，不理解语义。
/// 字符串、引号标识符、美元引用、行注释与块注释里的分号不算分隔符。
/// </summary>
public static class StatementSplitter
{
    /// <summary>按语句边界切分文本；字符串、引号标识符、注释内的分号不计为分隔符，GO 独占一行视为批次分隔。</summary>
    /// <param name="text">待切分的 SQL 文本。</param>
    /// <returns>每条语句对应的文本区间清单。</returns>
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

            // MSSQL 批次分隔符 GO：独占一行（大小写不敏感）即结束当前批次，本身不成语句。
            if (IsGoBatchLine(text, index, out var goEnd))
            {
                Append(result, text, start, index);
                start = -1;
                index = goEnd;
                continue;
            }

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

    /// <summary>
    /// 判断 index 是否落在一行只含 GO 的批次分隔行上。返回行尾偏移（含换行），
    /// 供主循环直接跳过；GO 前后允许空白，不允许跟其它词元。
    /// </summary>
    private static bool IsGoBatchLine(string text, int index, out int lineEnd)
    {
        lineEnd = index;
        var lineStart = index;
        while (lineStart > 0 && text[lineStart - 1] is not ('\n' or '\r'))
        {
            lineStart--;
        }

        var end = lineStart;
        while (end < text.Length && text[end] is not ('\n' or '\r'))
        {
            end++;
        }

        var trimmed = text[lineStart..end].Trim();
        if (!trimmed.Equals("go", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        lineEnd = end;
        if (lineEnd < text.Length && text[lineEnd] == '\r')
        {
            lineEnd++;
        }

        if (lineEnd < text.Length && text[lineEnd] == '\n')
        {
            lineEnd++;
        }

        return true;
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
