namespace DataSurf.Core.Schema.Ddl;

/// <summary>
/// 注入面板里的表达式文本变换：包成子查询、翻转比较表达式的左右侧与方向。
/// 纯字符串处理，不接编辑器与高亮；识别不了比较符时原样返回，不猜。
/// </summary>
public static class ExpressionTransforms
{
    /// <summary>可标记的内容语言取值：sql / json / xml / text。</summary>
    public static IReadOnlyList<string> InjectionLanguages { get; } = ["sql", "json", "xml", "text"];

    /// <summary>把裸表达式包成子查询形式：<c>(select &lt;expr&gt;)</c>；已是括号包裹则不重复包。</summary>
    public static string ToSubquery(string? expression)
    {
        var source = (expression ?? string.Empty).Trim();
        if (source.Length == 0)
        {
            return string.Empty;
        }

        if (source.StartsWith('(') && source.EndsWith(')'))
        {
            return source;
        }

        return "(select " + source + ")";
    }

    /// <summary>
    /// 翻转比较表达式：交换左右操作数，并把方向运算符对调（&lt; ↔ &gt;、&lt;= ↔ &gt;=）；
    /// 等号与不等号方向不变。识别不到比较符时原样返回。
    /// </summary>
    public static string Flip(string? expression)
    {
        var source = (expression ?? string.Empty).Trim();
        if (source.Length == 0)
        {
            return string.Empty;
        }

        var operators = new[] { "<=", ">=", "<>", "!=", "<", ">", "=" };
        foreach (var op in operators)
        {
            var index = source.IndexOf(op, StringComparison.Ordinal);
            if (index <= 0 || index + op.Length >= source.Length)
            {
                continue;
            }

            var left = source[..index].Trim();
            var right = source[(index + op.Length)..].Trim();
            if (left.Length == 0 || right.Length == 0)
            {
                continue;
            }

            var flipped = FlipOperator(op);
            return right + " " + flipped + " " + left;
        }

        return source;
    }

    private static string FlipOperator(string op) => op switch
    {
        "<" => ">",
        ">" => "<",
        "<=" => ">=",
        ">=" => "<=",
        _ => op,
    };
}
