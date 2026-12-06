using DataSurf.Sql.Structure;

namespace DataSurf.Core.Sql;

/// <summary>FROM / JOIN 子句里解析出的一张表：可选 schema、表名、别名与词法区间。</summary>
public sealed record TableReference(
    string? Schema,
    string Table,
    string? Alias,
    int Start,
    int Length);

/// <summary>
/// 轻量词法抽取：只认 FROM / JOIN 后面的表名（可带 schema 限定与别名），
/// 供「定位到结构树」和「引入别名」复用。不做完整语法解析，子查询括号内的表跳过。
/// </summary>
public static class TableReferenceExtractor
{
    private static readonly HashSet<string> FromJoin = new(StringComparer.OrdinalIgnoreCase)
    {
        "from", "join",
    };

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "where", "on", "group", "order", "having", "limit", "set", "left", "right", "inner",
        "outer", "full", "cross", "as", "and", "or", "union", "by", "offset", "fetch",
        "next", "rows", "only", "join", "from", "using", "natural", "lateral", "for",
    };

    /// <summary>抽取语句里全部 FROM/JOIN 表；空语句或无表时返回空列表。</summary>
    public static IReadOnlyList<TableReference> Extract(string sql)
    {
        var references = new List<TableReference>();
        if (string.IsNullOrWhiteSpace(sql))
        {
            return references;
        }

        var tokens = SqlLexer.Tokenize(sql);
        for (var i = 0; i < tokens.Count; i++)
        {
            if (tokens[i].Kind != SqlTokenKind.Word || !FromJoin.Contains(tokens[i].TextOf(sql)))
            {
                continue;
            }

            var table = ReadTable(sql, tokens, i + 1, out var afterTable);
            if (table is null)
            {
                continue;
            }

            var alias = ReadAlias(sql, tokens, afterTable, out var afterAlias);
            references.Add(table with { Alias = alias });
            i = afterAlias - 1;
        }

        return references;
    }

    private static TableReference? ReadTable(string sql, IReadOnlyList<SqlToken> tokens, int index, out int after)
    {
        after = index;
        if (index >= tokens.Count)
        {
            return null;
        }

        var first = tokens[index];
        if (first.Kind is not (SqlTokenKind.Word or SqlTokenKind.QuotedIdentifier))
        {
            return null;
        }

        // 括号是子查询，跳过。
        if (first.Kind == SqlTokenKind.Punctuation && sql[first.Start] == '(')
        {
            return null;
        }

        var firstText = Unquote(first.TextOf(sql));
        after = index + 1;

        // 限定名 schema.table：中间是点号。
        if (after < tokens.Count
            && tokens[after].Kind == SqlTokenKind.Punctuation
            && sql[tokens[after].Start] == '.'
            && after + 1 < tokens.Count
            && tokens[after + 1].Kind is SqlTokenKind.Word or SqlTokenKind.QuotedIdentifier)
        {
            var second = tokens[after + 1];
            var secondText = Unquote(second.TextOf(sql));
            after = after + 2;
            return new TableReference(firstText, secondText, null, first.Start, second.Start + second.Length - first.Start);
        }

        return new TableReference(null, firstText, null, first.Start, first.Length);
    }

    private static string? ReadAlias(string sql, IReadOnlyList<SqlToken> tokens, int index, out int after)
    {
        after = index;
        if (index >= tokens.Count)
        {
            return null;
        }

        var token = tokens[index];
        if (token.Kind != SqlTokenKind.Word)
        {
            return null;
        }

        var text = token.TextOf(sql);
        if (text.Equals("as", StringComparison.OrdinalIgnoreCase))
        {
            after = index + 1;
            if (after < tokens.Count && tokens[after].Kind == SqlTokenKind.Word)
            {
                var alias = tokens[after].TextOf(sql);
                after++;
                return Unquote(alias);
            }

            return null;
        }

        if (Reserved.Contains(text))
        {
            return null;
        }

        after = index + 1;
        return Unquote(text);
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
