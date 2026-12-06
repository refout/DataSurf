using System.Globalization;
using System.Text;
using DataSurf.Abstractions;
using DataSurf.Sql.Structure;

namespace DataSurf.Core.Actions;

/// <summary>占位符形状：按方言走，执行绑定层另有名单。</summary>
internal enum PlaceholderStyle
{
    /// <summary>PostgreSQL：$1、$2（1 起始位置序号）。</summary>
    PositionalDollar,

    /// <summary>MySQL/MariaDB：?，不编号。</summary>
    Question,

    /// <summary>SQL Server：@p0、@p1（0 起始）。</summary>
    NamedAtZero,

    /// <summary>ANSI/SQLite 及其余：@p1、@p2（1 起始具名）。</summary>
    NamedAtOne,
}

/// <summary>一次参数化改写的产物：改写后文本、按序抽出的字面量、占位符个数。</summary>
public sealed record RewrittenSql(string Sql, IReadOnlyList<string> Literals, int PlaceholderCount);

/// <summary>
/// SQL 编辑器侧的参数化 / 去参数化改写：只动词法上独立的数字与字符串字面量，
/// 字符串、引号标识符、注释原样保留（字符串里的 ? 不会被当成参数）。
/// 改写文本可直接回填编辑器；值不拼回 SQL，绑定仍走参数面板。
/// </summary>
public static class SqlParameterRewrite
{
    /// <summary>按 provider 方言生成第 <paramref name="index"/> 个占位符（1 起始入参）。</summary>
    public static string Placeholder(string providerId, int index) => Style(providerId) switch
    {
        PlaceholderStyle.PositionalDollar => "$" + index.ToString(CultureInfo.InvariantCulture),
        PlaceholderStyle.Question => "?",
        PlaceholderStyle.NamedAtZero => "@p" + (index - 1).ToString(CultureInfo.InvariantCulture),
        _ => "@p" + index.ToString(CultureInfo.InvariantCulture),
    };

    /// <summary>把语句里的数字 / 字符串字面量提成占位符；返回改写文本与按序抽出的原始字面量。</summary>
    public static RewrittenSql Parameterize(string sql, string providerId)
    {
        if (string.IsNullOrEmpty(sql))
        {
            return new RewrittenSql(sql ?? string.Empty, Array.Empty<string>(), 0);
        }

        var tokens = SqlLexer.Tokenize(sql);
        var literals = new List<string>();
        var replacements = new List<(int Start, int Length, string Replacement)>();
        var index = 1;
        foreach (var token in tokens)
        {
            if (token.Kind is not (SqlTokenKind.Number or SqlTokenKind.String))
            {
                continue;
            }

            literals.Add(token.TextOf(sql));
            replacements.Add((token.Start, token.Length, Placeholder(providerId, index)));
            index++;
        }

        return Apply(sql, replacements, literals);
    }

    /// <summary>
    /// 把占位符还原回字面量；<paramref name="literals"/> 给了就按序用原值，
    /// 没给就出样例字面量（位置型用 0，具名用 '&lt;value&gt;'），仅用于阅读理解。
    /// </summary>
    public static RewrittenSql Unparameterize(string sql, IReadOnlyList<string>? literals = null)
    {
        if (string.IsNullOrEmpty(sql))
        {
            return new RewrittenSql(sql ?? string.Empty, Array.Empty<string>(), 0);
        }

        var scanned = SqlParameters.Scan(sql);
        var values = literals ?? Array.Empty<string>();
        var replacements = new List<(int Start, int Length, string Replacement)>();
        for (var i = 0; i < scanned.Count; i++)
        {
            var literal = i < values.Count ? values[i] : SampleLiteral(scanned[i]);
            replacements.Add((scanned[i].Start, scanned[i].Length, literal));
        }

        return Apply(sql, replacements, values);
    }

    private static PlaceholderStyle Style(string providerId) =>
        SqlDialects.For(providerId).Id switch
        {
            "postgres" => PlaceholderStyle.PositionalDollar,
            "mysql" => PlaceholderStyle.Question,
            "sqlserver" => PlaceholderStyle.NamedAtZero,
            _ => PlaceholderStyle.NamedAtOne,
        };

    private static string SampleLiteral(SqlParameter parameter) =>
        parameter.Style == DataSurf.Sql.Structure.SqlParameterStyle.Named ? "'<value>'" : "0";

    private static RewrittenSql Apply(
        string sql,
        IReadOnlyList<(int Start, int Length, string Replacement)> replacements,
        IReadOnlyList<string> literals)
    {
        var builder = new StringBuilder(sql);
        for (var i = replacements.Count - 1; i >= 0; i--)
        {
            var (start, length, replacement) = replacements[i];
            builder.Remove(start, length).Insert(start, replacement);
        }

        return new RewrittenSql(builder.ToString(), literals, replacements.Count);
    }
}
