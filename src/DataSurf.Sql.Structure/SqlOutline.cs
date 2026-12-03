using System.Text;

namespace DataSurf.Sql.Structure;

/// <summary>一条语句的大纲项。Kind 取首个关键字，认不出就是 STATEMENT。</summary>
public sealed record SqlOutlineItem(int Start, int Length, string Kind, string Preview);

/// <summary>
/// 语句大纲：文档里有几条语句、各自是什么、开头长什么样。
/// 只做切分与首词识别，不做语法分析。
/// </summary>
public static class SqlOutline
{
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
            items.Add(new SqlOutlineItem(
                range.Start,
                range.Length,
                DetectKind(slice),
                Preview(slice)));
        }

        return items;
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
