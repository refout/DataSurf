using System.Text.RegularExpressions;

namespace DataSurf.Editor;

/// <summary>查找替换选项：正则、区分大小写、全字匹配、仅当前选区。</summary>
public sealed record EditorSearchOptions(bool Regex, bool CaseSensitive, bool WholeWord, bool SelectionOnly);

/// <summary>一处命中：偏移与长度。</summary>
public sealed record EditorMatch(int Start, int Length);

/// <summary>
/// 查找替换纯逻辑：正则/字面量、大小写、全字、选区范围过滤与全部替换都在这一层算好，
/// 界面只负责把命中画到编辑器上。替换串支持正则分组引用（<c>$1</c>）。
/// </summary>
public static class EditorSearchEngine
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    /// <summary>按选项算全部命中；<paramref name="selection"/> 为空时整文检索。</summary>
    public static IReadOnlyList<EditorMatch> Matches(
        string text,
        string pattern,
        EditorSearchOptions options,
        (int Start, int Length)? selection = null)
    {
        var matches = new List<EditorMatch>();
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(pattern))
        {
            return matches;
        }

        var regex = BuildRegex(pattern, options);
        if (regex is null)
        {
            return matches;
        }

        try
        {
            foreach (Match match in regex.Matches(text))
            {
                if (selection is { } range && !InSelection(match.Index, match.Length, range))
                {
                    continue;
                }

                matches.Add(new EditorMatch(match.Index, match.Length));
            }
        }
        catch (RegexMatchTimeoutException)
        {
            return matches;
        }

        return matches;
    }

    /// <summary>全部替换；返回替换后的文本与命中数。选区模式下只替换选区内命中。</summary>
    public static string ReplaceAll(
        string text,
        string pattern,
        string replacement,
        EditorSearchOptions options,
        (int Start, int Length)? selection,
        out int count)
    {
        count = 0;
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(pattern))
        {
            return text;
        }

        var regex = BuildRegex(pattern, options);
        if (regex is null)
        {
            return text;
        }

        List<Match> matched;
        try
        {
            matched = regex.Matches(text)
                .Cast<Match>()
                .Where(match => selection is not { } range || InSelection(match.Index, match.Length, range))
                .ToList();
        }
        catch (RegexMatchTimeoutException)
        {
            return text;
        }

        if (matched.Count == 0)
        {
            return text;
        }

        var builder = new System.Text.StringBuilder(text);
        foreach (var match in matched.OrderByDescending(static match => match.Index))
        {
            builder.Remove(match.Index, match.Length);
            builder.Insert(match.Index, match.Result(replacement));
            count++;
        }

        return builder.ToString();
    }

    private static bool InSelection(int start, int length, (int Start, int Length) range) =>
        start >= range.Start && start + length <= range.Start + range.Length;

    private static Regex? BuildRegex(string pattern, EditorSearchOptions options)
    {

        var expression = options.Regex ? pattern : Regex.Escape(pattern);
        if (options.WholeWord)
        {
            expression = "(?<![\\w])" + expression + "(?![\\w])";
        }

        var regexOptions = RegexOptions.CultureInvariant | RegexOptions.Multiline;
        if (!options.CaseSensitive)
        {
            regexOptions |= RegexOptions.IgnoreCase;
        }

        try
        {
            return new Regex(expression, regexOptions, RegexTimeout);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

}
