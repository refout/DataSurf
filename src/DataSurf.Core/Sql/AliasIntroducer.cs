using System.Text;
using DataSurf.Sql.Structure;

namespace DataSurf.Core.Sql;

/// <summary>一条别名引入结果：原表引用与分配到的别名。</summary>
public sealed record AliasEntry(TableReference Reference, string Alias);

/// <summary>引入别名后的产物：别名清单与改写后的 SQL 原文。</summary>
public sealed record AliasPlan(IReadOnlyList<AliasEntry> Entries, string RewrittenSql);

/// <summary>
/// 给 FROM / JOIN 里还没有别名的表引入别名，并把语句里的
/// <c>表.列</c> / <c>schema.表.列</c> 引用改写成 <c>别名.列</c>。
/// 只做词法级改写，不校验列是否存在；三种方言的标识符引用由调用方按方言处理。
/// </summary>
public static class AliasIntroducer
{
    /// <summary>为无别名的表分配别名并改写原文；已有别名的表保持不动。</summary>
    public static AliasPlan Introduce(string sql)
    {
        var references = TableReferenceExtractor.Extract(sql);
        var entries = new List<AliasEntry>();
        var aliasByTable = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var reference in references)
        {
            if (!string.IsNullOrWhiteSpace(reference.Alias))
            {
                used.Add(reference.Alias!);
                aliasByTable[reference.Table] = reference.Alias!;
                continue;
            }

            var alias = NextAlias(reference.Table, used);
            used.Add(alias);
            aliasByTable[reference.Table] = alias;
            entries.Add(new AliasEntry(reference, alias));
        }

        if (entries.Count == 0)
        {
            return new AliasPlan(entries, sql ?? string.Empty);
        }

        var replacements = new List<(int Start, int Length, string Replacement)>();

        // 1) 在 FROM/JOIN 表名后补别名。
        foreach (var entry in entries)
        {
            replacements.Add((entry.Reference.Start + entry.Reference.Length, 0, " " + entry.Alias));
        }

        // 2) 改写引用：schema.table.col 与 table.col → alias.col。
        RewriteReferences(sql, aliasByTable, replacements);

        var builder = new StringBuilder(sql);
        foreach (var (start, length, replacement) in replacements.OrderByDescending(item => item.Start))
        {
            builder.Remove(start, length).Insert(start, replacement);
        }

        return new AliasPlan(entries, builder.ToString());
    }

    private static void RewriteReferences(
        string sql,
        IReadOnlyDictionary<string, string> aliasByTable,
        List<(int Start, int Length, string Replacement)> replacements)
    {
        var tokens = SqlLexer.Tokenize(sql);
        for (var i = 0; i < tokens.Count; i++)
        {
            if (tokens[i].Kind is not (SqlTokenKind.Word or SqlTokenKind.QuotedIdentifier))
            {
                continue;
            }

            // 三段式 schema.table.col
            if (i + 4 < tokens.Count
                && tokens[i + 1].Kind == SqlTokenKind.Punctuation && sql[tokens[i + 1].Start] == '.'
                && tokens[i + 2].Kind is SqlTokenKind.Word or SqlTokenKind.QuotedIdentifier
                && tokens[i + 3].Kind == SqlTokenKind.Punctuation && sql[tokens[i + 3].Start] == '.'
                && tokens[i + 4].Kind is SqlTokenKind.Word or SqlTokenKind.QuotedIdentifier)
            {
                var middle = Unquote(tokens[i + 2].TextOf(sql));
                if (aliasByTable.TryGetValue(middle, out var alias))
                {
                    replacements.Add((tokens[i].Start, tokens[i + 2].Start + tokens[i + 2].Length - tokens[i].Start, alias));
                }

                i += 4;
                continue;
            }

            // 两段式 table.col
            if (i + 2 < tokens.Count
                && tokens[i + 1].Kind == SqlTokenKind.Punctuation && sql[tokens[i + 1].Start] == '.'
                && tokens[i + 2].Kind is SqlTokenKind.Word or SqlTokenKind.QuotedIdentifier)
            {
                var left = Unquote(tokens[i].TextOf(sql));
                if (aliasByTable.TryGetValue(left, out var alias))
                {
                    replacements.Add((tokens[i].Start, tokens[i].Length, alias));
                }
            }
        }
    }

    private static string NextAlias(string table, HashSet<string> used)
    {
        var baseAlias = string.IsNullOrWhiteSpace(table) ? "t" : table;
        var first = baseAlias.FirstOrDefault(char.IsLetter);
        var candidate = first == default ? "t" : char.ToLowerInvariant(first).ToString();
        if (!used.Contains(candidate))
        {
            return candidate;
        }

        for (var i = 2; ; i++)
        {
            var numbered = candidate + i;
            if (!used.Contains(numbered))
            {
                return numbered;
            }
        }
    }

    private static string Unquote(string identifier)
    {
        if (identifier.Length >= 2 && identifier[0] == '"' && identifier[^1] == '"')
        {
            return identifier[1..^1].Replace("\"\"", "\"");
        }

        if (identifier.Length >= 2 && identifier[0] == '`' && identifier[^1] == '`')
        {
            return identifier[1..^1].Replace("``", "`");
        }

        if (identifier.Length >= 2 && identifier[0] == '[' && identifier[^1] == ']')
        {
            return identifier[1..^1].Replace("]]", "]");
        }

        return identifier;
    }
}
