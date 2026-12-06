namespace DataSurf.Sql.Structure;

/// <summary>一个可折叠区域：<see cref="Start"/> 起、<see cref="End"/> 止（含），Kind 标注折叠依据。</summary>
public sealed record SqlFoldRegion(int Start, int End, string Kind);

/// <summary>
/// 折叠区计算：括号块、<c>BEGIN/END</c>、<c>CASE/END</c>、CTE <c>WITH</c> 语句块。
/// 只做词法配对，不理解 PL/pgSQL 语义；算不准的嵌套块宁可少报。
/// </summary>
public static class SqlFoldRegions
{
    private static readonly HashSet<string> BlockOpeners = new(StringComparer.OrdinalIgnoreCase)
    {
        "begin", "case",
    };

    /// <summary>计算全文折叠区；偏移按原文计，界面侧换算成行号。</summary>
    public static IReadOnlyList<SqlFoldRegion> Build(string text)
    {
        var regions = new List<SqlFoldRegion>();
        if (string.IsNullOrEmpty(text))
        {
            return regions;
        }

        AddParenRegions(text, regions);
        AddWordBlockRegions(text, regions);
        AddWithRegions(text, regions);

        return regions
            .OrderBy(static region => region.Start)
            .ThenBy(static region => region.End)
            .ToArray();
    }

    private static void AddParenRegions(string text, List<SqlFoldRegion> regions)
    {
        foreach (var pair in SqlBrackets.Scan(text))
        {
            if (pair.Open >= 0 && pair.Close >= 0)
            {
                regions.Add(new SqlFoldRegion(pair.Open, pair.Close, "()"));
            }
        }
    }

    private static void AddWordBlockRegions(string text, List<SqlFoldRegion> regions)
    {
        var tokens = SqlLexer.Tokenize(text);
        var blockStack = new Stack<(int Offset, string Kind)>();
        var parenDepth = 0;

        foreach (var token in tokens)
        {
            if (token.Kind == SqlTokenKind.Punctuation)
            {
                var symbol = text[token.Start];
                if (symbol == '(')
                {
                    parenDepth++;
                }
                else if (symbol == ')')
                {
                    parenDepth--;
                }

                continue;
            }

            if (token.Kind != SqlTokenKind.Word || parenDepth > 0)
            {
                continue;
            }

            var word = token.TextOf(text);
            if (BlockOpeners.Contains(word))
            {
                blockStack.Push((token.Start, word.Equals("case", StringComparison.OrdinalIgnoreCase) ? "case" : "begin"));
                continue;
            }

            if (word.Equals("end", StringComparison.OrdinalIgnoreCase) && blockStack.Count > 0)
            {
                var open = blockStack.Pop();
                regions.Add(new SqlFoldRegion(open.Offset, token.Start + token.Length - 1, open.Kind));
            }
        }
    }

    private static void AddWithRegions(string text, List<SqlFoldRegion> regions)
    {
        foreach (var statement in StatementSplitter.Split(text))
        {
            var slice = statement.Slice(text);
            if (!StartsWithWith(slice))
            {
                continue;
            }

            regions.Add(new SqlFoldRegion(statement.Start, statement.End - 1, "with"));
        }
    }

    private static bool StartsWithWith(string statement)
    {
        foreach (var token in SqlLexer.Tokenize(statement))
        {
            if (token.Kind == SqlTokenKind.Comment)
            {
                continue;
            }

            return token.Kind == SqlTokenKind.Word
                && token.TextOf(statement).Equals("with", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }
}
