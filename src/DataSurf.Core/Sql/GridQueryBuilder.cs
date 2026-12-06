using System.Globalization;

namespace DataSurf.Core.Sql;

/// <summary>结果网格条件 / 排序往 SQL 下推时的纯文本构造；不碰会话与控件，便于离线单测断言。</summary>
public static class GridQueryBuilder
{
    /// <summary>条件运算符；<see cref="Like"/> 由调用方把通配符包进值字面量。</summary>
    public enum FilterOperator
    {
        Equal,
        NotEqual,
        Like,
        GreaterThan,
        LessThan,
        GreaterOrEqual,
        LessOrEqual,
    }

    private static string OperatorText(FilterOperator op) => op switch
    {
        FilterOperator.NotEqual => "<>",
        FilterOperator.Like => "like",
        FilterOperator.GreaterThan => ">",
        FilterOperator.LessThan => "<",
        FilterOperator.GreaterOrEqual => ">=",
        FilterOperator.LessOrEqual => "<=",
        _ => "=",
    };

    /// <summary>把单列条件拼成 WHERE 谓词；标识符按方言引用，值走 <see cref="CopyAsSql.Literal"/>。</summary>
    public static string BuildWhere(string column, FilterOperator op, object? value, SqlDialect dialect)
    {
        var quoted = CopyAsSql.Quote(column, dialect);
        var literal = CopyAsSql.Literal(value, dialect);
        return quoted + " " + OperatorText(op) + " " + literal;
    }

    /// <summary>多列排序按生效顺序拼 ORDER BY 子句（不含前导 order by）。</summary>
    public static string BuildOrderBy(IReadOnlyList<(string Column, bool Descending)> orders, SqlDialect dialect)
    {
        ArgumentNullException.ThrowIfNull(orders);
        var parts = orders
            .Where(static order => !string.IsNullOrWhiteSpace(order.Column))
            .Select(order => CopyAsSql.Quote(order.Column, dialect) + (order.Descending ? " desc" : " asc"));
        return string.Join(", ", parts);
    }

    /// <summary>把值按 like 口径包成含 % 的模式串；空值退回原样。</summary>
    public static string LikePattern(object? value)
    {
        var text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        return text.Length > 0 && text.StartsWith('%') && text.EndsWith('%') ? text : "%" + text + "%";
    }
}
