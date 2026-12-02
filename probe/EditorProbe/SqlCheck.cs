using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace EditorProbe;

public sealed record Diagnostic(int Start, int Length, string Word, string Message, string? Suggestion);

public static class SqlCheck
{
    public static readonly IReadOnlyDictionary<string, string[]> DefaultSchema =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["users"] = new[] { "id", "name", "email", "status", "is_active", "created_at" }
        };

    private static readonly HashSet<string> Keywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "select", "from", "where", "and", "or", "not", "null", "insert", "into", "values",
        "update", "set", "delete", "join", "left", "right", "inner", "outer", "on", "group",
        "by", "order", "having", "limit", "offset", "as", "distinct", "count", "sum", "avg",
        "min", "max", "true", "false", "create", "table", "drop", "alter", "with", "case",
        "when", "then", "else", "end", "asc", "desc", "is", "in", "like", "between"
    };

    public static IReadOnlyList<Diagnostic> Run(string text, IReadOnlyDictionary<string, string[]> schema)
    {
        var result = new List<Diagnostic>();
        var quoted = QuotedRanges(text);

        var scope = new List<string[]>();
        var tableNames = new List<string>();
        var aliases = new List<string>();

        foreach (Match m in Regex.Matches(text, @"\bfrom\s+([A-Za-z_]\w*)(?:\s+(?:as\s+)?([A-Za-z_]\w*))?", RegexOptions.IgnoreCase))
        {
            var table = m.Groups[1].Value;
            tableNames.Add(table);

            if (schema.TryGetValue(table, out var cols))
            {
                scope.Add(cols);
            }
            else
            {
                result.Add(new Diagnostic(m.Groups[1].Index, table.Length, table, "未在当前连接中找到该对象", null));
            }

            var alias = m.Groups[2].Value;
            if (!string.IsNullOrEmpty(alias) && !Keywords.Contains(alias))
            {
                aliases.Add(alias);
            }
        }

        var columns = scope.SelectMany(x => x).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (Match m in Regex.Matches(text, @"[A-Za-z_]\w*"))
        {
            var word = m.Value;
            if (Keywords.Contains(word)) continue;
            if (tableNames.Contains(word, StringComparer.OrdinalIgnoreCase)) continue;
            if (aliases.Contains(word, StringComparer.OrdinalIgnoreCase)) continue;
            if (IsInside(quoted, m.Index)) continue;
            if (columns.Count == 0) continue;
            if (columns.Contains(word)) continue;

            var suggestion = Nearest(word, columns);
            result.Add(new Diagnostic(
                m.Index,
                word.Length,
                word,
                suggestion is null ? "列名不存在" : $"列名不存在，是否想写 {suggestion}",
                suggestion));
        }

        return result;
    }

    private static List<(int Start, int End)> QuotedRanges(string text)
    {
        var result = new List<(int, int)>();
        var open = -1;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '\'') continue;
            if (open < 0) open = i;
            else { result.Add((open, i)); open = -1; }
        }

        if (open >= 0) result.Add((open, text.Length - 1));
        return result;
    }

    private static bool IsInside(List<(int Start, int End)> ranges, int index) =>
        ranges.Any(r => index >= r.Start && index <= r.End);

    private static string? Nearest(string word, HashSet<string> candidates)
    {
        string? best = null;
        var bestDistance = 3;
        foreach (var c in candidates)
        {
            var d = Distance(word.ToLowerInvariant(), c.ToLowerInvariant());
            if (d < bestDistance) { bestDistance = d; best = c; }
        }

        return best;
    }

    private static int Distance(string a, string b)
    {
        var dp = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) dp[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) dp[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
        for (var j = 1; j <= b.Length; j++)
        {
            var cost = a[i - 1] == b[j - 1] ? 0 : 1;
            dp[i, j] = Math.Min(Math.Min(dp[i - 1, j] + 1, dp[i, j - 1] + 1), dp[i - 1, j - 1] + cost);
        }

        return dp[a.Length, b.Length];
    }
}
