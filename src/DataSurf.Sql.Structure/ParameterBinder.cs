using System.Globalization;
using System.Text;
using DataSurf.Abstractions;

namespace DataSurf.Sql.Structure;

/// <summary>参数面板填好的一项：值或显式 NULL。</summary>
public sealed record ParameterInput(string Name, string? Value, bool IsNull);

/// <summary>绑定结果：改写后的语句、按序的值、驱动接受的参数风格。</summary>
public sealed record ParameterPlan(
    string Sql,
    IReadOnlyList<object?> Values,
    SqlParameterStyle Style,
    IReadOnlyList<string> Names);

/// <summary>
/// 把语句里的占位符（?、$n、@name、:name）改写成驱动认识的形状，再按序绑定值。
/// 只在协议层绑定，不把值拼回 SQL 文本。
/// </summary>
public static class ParameterBinder
{
    /// <summary>语句里有哪些待填参数，界面照这个顺序出输入框。</summary>
    public static IReadOnlyList<string> Describe(string sql)
    {
        var keys = new List<string>();
        foreach (var parameter in SqlParameters.Scan(sql))
        {
            var key = Key(parameter);
            if (!keys.Contains(key, StringComparer.Ordinal))
            {
                keys.Add(key);
            }
        }

        return keys;
    }

    /// <summary>按界面输入生成绑定方案；缺一个就不执行。</summary>
    public static ParameterPlan Plan(string sql, string providerId, IReadOnlyList<ParameterInput> inputs)
    {
        var scanned = SqlParameters.Scan(sql);
        if (scanned.Count == 0)
        {
            return new ParameterPlan(sql, Array.Empty<object?>(), SqlParameterStyle.Positional, Array.Empty<string>());
        }

        var keys = describe(scanned);
        var byKey = new Dictionary<string, ParameterInput>(StringComparer.Ordinal);
        foreach (var input in inputs)
        {
            byKey[input.Name] = input;
        }

        var missing = keys.Where(key => !byKey.ContainsKey(key)).ToArray();
        if (missing.Length > 0)
        {
            throw new ProviderException(
                ProviderErrorKind.Syntax,
                "缺少参数：" + string.Join("、", missing) + "；未执行任何语句");
        }

        var values = new List<object?>();
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var key in keys)
        {
            index[key] = values.Count + 1;
            var input = byKey[key];
            values.Add(input.IsNull ? null : Convert(input.Value));
        }

        var builder = new StringBuilder(sql);
        for (var i = scanned.Count - 1; i >= 0; i--)
        {
            var parameter = scanned[i];
            var token = Placeholder(providerId, index[Key(parameter)]);
            builder.Remove(parameter.Start, parameter.Length).Insert(parameter.Start, token);
        }

        // Npgsql 与 Sqlite 都认 @pN 具名绑定；数字名（"1"）Npgsql 不认，所以统一用具名
        var style = SqlParameterStyle.Named;

        return new ParameterPlan(builder.ToString(), values, style, keys);

        static List<string> describe(IReadOnlyList<SqlParameter> parameters)
        {
            var list = new List<string>();
            foreach (var parameter in parameters)
            {
                var key = Key(parameter);
                if (!list.Contains(key, StringComparer.Ordinal))
                {
                    list.Add(key);
                }
            }

            return list;
        }
    }

    /// <summary>参数在面板上的名字：问号与 $n 显示序号，具名参数去掉前缀。</summary>
    public static string Key(SqlParameter parameter) => parameter.Style switch
    {
        SqlParameterStyle.Positional => parameter.Name.StartsWith('$') ? parameter.Name[1..] : parameter.Name,
        _ => parameter.Name.TrimStart('@', ':'),
    };

    private static string Placeholder(string providerId, int index) =>
        "@p" + index.ToString(CultureInfo.InvariantCulture);

    private static bool IsPostgres(string providerId) =>
        providerId.Contains("postgres", StringComparison.OrdinalIgnoreCase);

    /// <summary>能认成数字/布尔就用对应类型，其余按文本传，类型不对由数据库裁决。</summary>
    private static object? Convert(string? value)
    {
        var text = value ?? string.Empty;
        if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer))
        {
            return integer;
        }

        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var number)
            && text.Contains('.', StringComparison.Ordinal))
        {
            return number;
        }

        if (bool.TryParse(text, out var boolean))
        {
            return boolean;
        }

        return text;
    }
}
