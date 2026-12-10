using System.Text;

namespace DataSurf.Core;

/// <summary>
/// 一个不做语义分析的排版器：只按词法定型关键字、按子句断行。
/// 目标是把一行糊在一起的 SQL 拆回可读的多行，不追求 DataGrip 那种列对齐；
/// 拿不准的输入（字符串、引号标识符、注释）整段原样保留，绝不改里面的字符。
/// </summary>
public static class SqlFormatter
{
    private static readonly HashSet<string> Keywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "select", "from", "where", "group", "by", "order", "having", "limit", "offset",
        "insert", "into", "values", "update", "set", "delete", "returning",
        "join", "left", "right", "inner", "outer", "full", "cross", "on", "using",
        "union", "all", "except", "intersect", "distinct", "as", "and", "or", "not",
        "null", "is", "in", "like", "ilike", "between", "exists", "case", "when", "then",
        "else", "end", "asc", "desc", "with", "create", "table", "view", "index",
        "alter", "drop", "asc", "desc", "true", "false", "default", "primary", "key",
        "references", "begin", "commit", "rollback", "transaction", "explain", "analyze",
        "truncate", "grant", "revoke", "if", "cast", "count", "sum", "avg", "min", "max",
    };

    /// <summary>这些词出现在行首，前面的内容换行。</summary>
    private static readonly HashSet<string> ClauseStart = new(StringComparer.OrdinalIgnoreCase)
    {
        "select", "from", "where", "group", "order", "having", "limit", "offset",
        "insert", "into", "values", "update", "set", "delete", "returning",
        "union", "except", "intersect", "with", "create", "alter", "drop", "truncate",
        "begin", "commit", "rollback", "explain",
    };

    /// <summary>这些词前面只留空格，跟在同一子句里。</summary>
    private static readonly HashSet<string> Joins = new(StringComparer.OrdinalIgnoreCase)
    {
        "join", "left", "right", "inner", "outer", "full", "cross",
    };

    /// <summary>把挤成一行的 SQL 按子句断行、关键字转大写；字符串、引号标识符与注释整段原样保留。</summary>
    /// <param name="sql">待排版的 SQL 文本。</param>
    /// <returns>排版后的多行 SQL；空白输入原样返回。</returns>
    public static string Format(string sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            return sql;
        }

        var tokens = Tokenize(sql);
        if (tokens.Count == 0)
        {
            return sql;
        }

        var output = new StringBuilder();
        var lineStart = true;
        var pendingSpace = false;

        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            var isWord = IsWord(token);
            var keyword = isWord ? token.ToLowerInvariant() : token;

            if (IsWord(token) && ClauseStart.Contains(keyword) && !lineStart && !StartsWithParen(token, tokens, i))
            {
                NewLine(output);
                lineStart = true;
                pendingSpace = false;
            }
            else if (IsWord(token) && Joins.Contains(keyword) && !lineStart)
            {
                NewLine(output);
                lineStart = true;
                pendingSpace = false;
            }

            // 逗号、右括号、分号前面不留空格；左括号、点、双冒号后面不留空格
            var noSpaceBefore = token is "," or ")" or ";" or ".";
            var noSpaceAfter = token is "(" or "." or "::";

            if (noSpaceBefore)
            {
                TrimSpace(output);
            }
            else if (pendingSpace && !lineStart && output.Length > 0 && output[^1] != ' ')
            {
                output.Append(' ');
            }

            pendingSpace = false;

            if (isWord && Keywords.Contains(keyword))
            {
                output.Append(keyword.ToUpperInvariant());
            }
            else
            {
                output.Append(token);
            }

            lineStart = false;
            pendingSpace = !noSpaceAfter && token != ";";

            if (token == ";")
            {
                NewLine(output);
                lineStart = true;
                pendingSpace = false;
            }
        }

        return output.ToString().TrimEnd();
    }

    private static bool StartsWithParen(string token, IReadOnlyList<string> tokens, int index) =>
        index > 0 && tokens[index - 1] == "(";

    private static void NewLine(StringBuilder output)
    {
        TrimSpace(output);
        if (output.Length > 0 && output[^1] != '\n')
        {
            output.Append('\n');
        }
    }

    private static void TrimSpace(StringBuilder output)
    {
        while (output.Length > 0 && (output[^1] == ' ' || output[^1] == '\t'))
        {
            output.Length--;
        }
    }

    private static bool IsWord(string token) =>
        token.Length > 0 && (char.IsLetter(token[0]) || token[0] == '_');

    private static List<string> Tokenize(string sql)
    {
        var tokens = new List<string>();
        var i = 0;
        while (i < sql.Length)
        {
            var c = sql[i];

            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            if (c == '-' && i + 1 < sql.Length && sql[i + 1] == '-')
            {
                var end = sql.IndexOf('\n', i);
                end = end < 0 ? sql.Length : end;
                tokens.Add(sql[i..end]);
                i = end;
                continue;
            }

            if (c == '/' && i + 1 < sql.Length && sql[i + 1] == '*')
            {
                var end = sql.IndexOf("*/", i + 2, StringComparison.Ordinal);
                end = end < 0 ? sql.Length : end + 2;
                tokens.Add(sql[i..end]);
                i = end;
                continue;
            }

            if (c is '\'' or '"')
            {
                var end = i + 1;
                while (end < sql.Length)
                {
                    if (sql[end] == c)
                    {
                        if (end + 1 < sql.Length && sql[end + 1] == c)
                        {
                            end += 2;
                            continue;
                        }

                        end++;
                        break;
                    }

                    end++;
                }

                tokens.Add(sql[i..Math.Min(end, sql.Length)]);
                i = end;
                continue;
            }

            if (char.IsLetter(c) || c == '_')
            {
                var end = i;
                while (end < sql.Length && (char.IsLetterOrDigit(sql[end]) || sql[end] is '_' or '$'))
                {
                    end++;
                }

                tokens.Add(sql[i..end]);
                i = end;
                continue;
            }

            if (char.IsDigit(c))
            {
                var end = i;
                while (end < sql.Length && (char.IsDigit(sql[end]) || sql[end] is '.' or 'e' or 'E'))
                {
                    end++;
                }

                tokens.Add(sql[i..end]);
                i = end;
                continue;
            }

            if (c == ':' && i + 1 < sql.Length && sql[i + 1] == ':')
            {
                tokens.Add("::");
                i += 2;
                continue;
            }

            tokens.Add(c.ToString());
            i++;
        }

        return tokens;
    }
}
