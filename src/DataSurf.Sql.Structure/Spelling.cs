namespace DataSurf.Sql.Structure;

/// <summary>拼写建议。只给建议，不定性；宁可不提示，也不误报。</summary>
public static class Spelling
{
    private static readonly HashSet<string> DefaultKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "select", "from", "where", "and", "or", "not", "null", "insert", "into", "values",
        "update", "set", "delete", "join", "left", "right", "inner", "outer", "on", "group",
        "by", "order", "having", "limit", "offset", "as", "distinct", "with", "case",
        "when", "then", "else", "end", "asc", "desc", "is", "in", "like", "between",
        "union", "all", "exists", "returning", "primary", "key", "references", "create",
        "table", "index", "view", "alter", "drop", "truncate", "begin", "commit", "rollback"
    };

    /// <summary>判断给定词是否为内置 SQL 关键字（大小写不敏感）。</summary>
    /// <param name="word">待判断的词。</param>
    /// <returns>命中关键字集合返回 <see langword="true"/>。</returns>
    public static bool IsKeyword(string word) => DefaultKeywords.Contains(word);

    /// <summary>内置 SQL 关键字的只读集合。</summary>
    public static IReadOnlyCollection<string> Keywords => DefaultKeywords;

    /// <summary>距离不超过阈值时返回最近的唯一候选，否则返回 null。</summary>
    public static string? Suggest(string word, IEnumerable<string> candidates, int maxDistance = 2)
    {
        string? best = null;
        var bestDistance = int.MaxValue;
        var ambiguous = false;

        foreach (var candidate in candidates)
        {
            var distance = Distance(word.ToLowerInvariant(), candidate.ToLowerInvariant());
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
                ambiguous = false;
            }
            else if (distance == bestDistance)
            {
                ambiguous = true;
            }
        }

        return bestDistance <= maxDistance && !ambiguous ? best : null;
    }

    /// <summary>
    /// 编辑距离，含相邻换位计 1（用户打反两个字母是最常见的拼写错误，
    /// 按纯插入删除算会变成 2，进而与别的候选撞车而放弃建议）。
    /// </summary>
    private static int Distance(string left, string right)
    {
        var dp = new int[left.Length + 1, right.Length + 1];
        for (var i = 0; i <= left.Length; i++)
        {
            dp[i, 0] = i;
        }

        for (var j = 0; j <= right.Length; j++)
        {
            dp[0, j] = j;
        }

        for (var i = 1; i <= left.Length; i++)
        {
            for (var j = 1; j <= right.Length; j++)
            {
                var cost = left[i - 1] == right[j - 1] ? 0 : 1;
                dp[i, j] = Math.Min(
                    Math.Min(dp[i - 1, j] + 1, dp[i, j - 1] + 1),
                    dp[i - 1, j - 1] + cost);

                if (i > 1 && j > 1 && left[i - 1] == right[j - 2] && left[i - 2] == right[j - 1])
                {
                    dp[i, j] = Math.Min(dp[i, j], dp[i - 2, j - 2] + 1);
                }
            }
        }

        return dp[left.Length, right.Length];
    }
}
