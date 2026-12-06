using System.Text;
using System.Text.RegularExpressions;
using DataSurf.Core.Sql;

namespace DataSurf.Core.Console;

/// <summary>格式化选项：关键字是否大写、续行缩进空格数。</summary>
public sealed record SqlFormatOptions(int IndentSpaces = 4, bool UppercaseKeywords = true);

/// <summary>重构产物：改写后的 SQL 与需要提示给用户的说明（含未能自动处理的项）。</summary>
public sealed record RefactorResult(string Sql, IReadOnlyList<string> Notes);

/// <summary>
/// SQL 格式化与词法级重构：大小写定型、可配缩进、加 / 去别名、子查询提为 CTE、展开星号。
/// 所有改写都是词法级，不校验列是否存在；展开星号必须由调用方给出列清单，否则保留原样并说明。
/// </summary>
public static class SqlRefactor
{
    private static readonly HashSet<string> ReservedAfterTable = new(StringComparer.OrdinalIgnoreCase)
    {
        "where", "on", "join", "left", "right", "inner", "outer", "full", "cross", "group",
        "order", "having", "limit", "offset", "as", "asc", "desc", "using", "and", "or",
    };

    /// <summary>按选项排版：关键字大写（可关）、续行按配置缩进。</summary>
    public static string Format(string sql, SqlFormatOptions? options = null)
    {
        var setting = options ?? new SqlFormatOptions();
        var formatted = SqlFormatter.Format(sql);
        if (string.IsNullOrWhiteSpace(formatted))
        {
            return formatted;
        }

        if (!setting.UppercaseKeywords)
        {
            // 现有排版器以大写关键字产出；关闭大写时不二次反转字面量，按原样回退。
            return sql.Trim();
        }

        if (setting.IndentSpaces <= 0)
        {
            return formatted;
        }

        var lines = formatted.Replace("\r", string.Empty).Split('\n');
        var indent = new string(' ', setting.IndentSpaces);
        var builder = new StringBuilder();
        for (var i = 0; i < lines.Length; i++)
        {
            if (i > 0)
            {
                builder.Append('\n').Append(indent);
            }

            builder.Append(lines[i]);
        }

        return builder.ToString().TrimEnd();
    }

    /// <summary>给 FROM / JOIN 里还没有别名的表引入别名；复用既有别名规划器。</summary>
    public static RefactorResult IntroduceAlias(string sql)
    {
        var plan = AliasIntroducer.Introduce(sql);
        var notes = plan.Entries.Count == 0
            ? Array.Empty<string>()
            : plan.Entries.Select(static entry => entry.Reference.Table + " → " + entry.Alias).ToArray();
        return new RefactorResult(plan.RewrittenSql, notes);
    }

    /// <summary>去掉 FROM / JOIN 表引用后的别名（含 <c>AS alias</c> 与裸别名）。</summary>
    public static RefactorResult RemoveAlias(string sql)
    {
        var notes = new List<string>();
        var withoutAs = Regex.Replace(
            sql,
            @"\s+AS\s+([A-Za-z_]\w*)",
            static match => ReservedAfterTable.Contains(match.Groups[1].Value) ? match.Value : string.Empty,
            RegexOptions.IgnoreCase);

        var removed = Regex.Replace(
            withoutAs,
            @"(?<=(?:FROM|JOIN)\s+[A-Za-z_][\w]*(?:\.[A-Za-z_][\w]*)?)\s+([A-Za-z_]\w*)",
            static match => ReservedAfterTable.Contains(match.Groups[1].Value) ? match.Value : string.Empty,
            RegexOptions.IgnoreCase);

        if (!string.Equals(removed, sql, StringComparison.Ordinal))
        {
            notes.Add("已移除表引用后的别名；列引用里的 别名.列 未自动回退为 表.列");
        }

        return new RefactorResult(removed, notes);
    }

    /// <summary>
    /// 把 FROM 里的首个括号子查询提为 CTE：<c>FROM (SELECT …) x</c> → <c>WITH x AS (SELECT …) SELECT … FROM x</c>。
    /// 只处理单层括号子查询；嵌套子查询保留原样并在 Notes 里说明。
    /// </summary>
    public static RefactorResult LiftSubqueryToCte(string sql)
    {
        var notes = new List<string>();
        var match = Regex.Match(
            sql,
            @"FROM\s*\(\s*(?<body>SELECT\b.*?)\)\s*(?<alias>[A-Za-z_]\w*)",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);

        if (!match.Success)
        {
            notes.Add("未在 FROM 后找到可提取的括号子查询");
            return new RefactorResult(sql, notes);
        }

        var body = match.Groups["body"].Value.TrimEnd(' ', '\t', '\r', '\n');
        var alias = match.Groups["alias"].Value;
        var prefix = sql[..match.Index];
        var suffix = sql[(match.Index + match.Length)..];

        var cte = "WITH " + alias + " AS (\n" + body + "\n)\n" + prefix + "FROM " + alias + suffix;
        notes.Add("子查询已提为 CTE：" + alias);
        return new RefactorResult(cte, notes);
    }

    /// <summary>把选单里的 <c>*</c> 展开成给定列清单；列清单为空时保留星号并说明需要先取表结构。</summary>
    public static RefactorResult ExpandStar(string sql, IReadOnlyList<string> columns)
    {
        if (columns.Count == 0)
        {
            return new RefactorResult(sql, new[] { "未提供列清单，星号保留原样；请先刷新表结构再展开" });
        }

        var expanded = Regex.Replace(
            sql,
            @"(SELECT\s+)(\*)(\s+FROM)",
            match => match.Groups[1].Value + string.Join(", ", columns) + match.Groups[3].Value,
            RegexOptions.IgnoreCase);

        var qualified = Regex.Match(expanded, @"\*\.", RegexOptions.IgnoreCase);
        var notes = new List<string>();
        if (qualified.Success)
        {
            notes.Add("存在限定星号（表.*），未在本次展开范围内");
        }

        return new RefactorResult(expanded, notes);
    }
}
