using System.Text;
using System.Text.RegularExpressions;

namespace DataSurf.Sql.Structure;

/// <summary>语句里挂出的 CTE：名字与定义处位置。</summary>
public sealed record SqlCteItem(string Name, int Start, int Length);

/// <summary>一条语句的大纲项。Kind 取首个关键字，认不出就是 STATEMENT。</summary>
public sealed record SqlOutlineItem(
    int Start,
    int Length,
    string Kind,
    string Preview,
    IReadOnlyList<SqlCteItem>? Ctes = null);

/// <summary>
/// 语句大纲：文档里有几条语句、各自是什么、开头长什么样。
/// 只做切分、首词识别与 WITH 里的 CTE 名字，不做语法分析。
/// </summary>
public static class SqlOutline
{
    private static readonly Regex CtePattern = new(
        @"(?:\bwith|,)\s+(?:recursive\s+)?([a-zA-Z_][\w$]*)\s+as\s*(?:not\s+materialized\s*)?\(",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>把文本切成语句大纲，识别每条语句的首词类型、预览文本与 WITH 子句里的 CTE。</summary>
    /// <param name="text">待生成大纲的 SQL 文本。</param>
    /// <returns>按原文顺序排列的大纲项清单。</returns>
    public static IReadOnlyList<SqlOutlineItem> Build(string text)
    {
        var items = new List<SqlOutlineItem>();
        if (string.IsNullOrEmpty(text))
        {
            return items;
        }

        foreach (var range in StatementSplitter.Split(text))
        {
            var slice = range.Slice(text);
            var kind = DetectKind(slice);
            items.Add(new SqlOutlineItem(
                range.Start,
                range.Length,
                kind,
                Preview(slice),
                kind == "WITH" ? ParseCtes(slice, range.Start) : null));
        }

        return items;
    }

    /// <summary>只认 WITH 开头的语句；拿不准的片段宁可少列，也不硬猜。</summary>
    private static IReadOnlyList<SqlCteItem>? ParseCtes(string statement, int offset)
    {
        var ctes = new List<SqlCteItem>();
        foreach (Match match in CtePattern.Matches(statement))
        {
            var name = match.Groups[1];
            if (!name.Success || ctes.Count >= 20)
            {
                break;
            }

            ctes.Add(new SqlCteItem(name.Value, offset + name.Index, name.Length));
        }

        return ctes.Count == 0 ? null : ctes;
    }

    private static string DetectKind(string statement)
    {
        foreach (var token in SqlLexer.Tokenize(statement))
        {
            if (token.Kind == SqlTokenKind.Comment)
            {
                continue;
            }

            if (token.Kind != SqlTokenKind.Word)
            {
                return "STATEMENT";
            }

            var word = token.TextOf(statement).ToUpperInvariant();
            return Spelling.IsKeyword(word) ? word : "STATEMENT";
        }

        return "STATEMENT";
    }

    private static string Preview(string statement)
    {
        var builder = new StringBuilder(64);
        var lastWasSpace = true;

        foreach (var ch in statement)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!lastWasSpace)
                {
                    builder.Append(' ');
                    lastWasSpace = true;
                }

                continue;
            }

            builder.Append(ch);
            lastWasSpace = false;
            if (builder.Length >= 60)
            {
                builder.Append('…');
                break;
            }
        }

        return builder.ToString().Trim();
    }
}
