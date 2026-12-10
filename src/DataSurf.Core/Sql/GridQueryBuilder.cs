using System.Globalization;

namespace DataSurf.Core.Sql;

/// <summary>结果网格条件 / 排序往 SQL 下推时的纯文本构造；不碰会话与控件，便于离线单测断言。</summary>
public static class GridQueryBuilder
{
    /// <summary>条件运算符；<see cref="Like"/> 由调用方把通配符包进值字面量。</summary>
    public enum FilterOperator
    {
        /// <summary>等于。</summary>
        Equal,

        /// <summary>不等于。</summary>
        NotEqual,

        /// <summary>模式匹配，值需自行包裹通配符。</summary>
        Like,

        /// <summary>大于。</summary>
        GreaterThan,

        /// <summary>小于。</summary>
        LessThan,

        /// <summary>大于等于。</summary>
        GreaterOrEqual,

        /// <summary>小于等于。</summary>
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

    /// <summary>把单列条件拼成 WHERE 谓词；标识符按方言引用，值走 CopyAsSql.Literal。</summary>
    public static string BuildWhere(string column, FilterOperator op, object? value, SqlDialect dialect)
    {
        var quoted = CopyAsSql.Quote(column, dialect);
        var literal = CopyAsSql.Literal(value, dialect);
        return quoted + " " + OperatorText(op) + " " + literal;
    }

    /// <summary>多列排序按生效顺序拼 ORDER BY 子句（不含前导 order by）；不处理 NULL 位置。</summary>
    public static string BuildOrderBy(IReadOnlyList<(string Column, bool Descending)> orders, SqlDialect dialect)
    {
        ArgumentNullException.ThrowIfNull(orders);
        var parts = orders
            .Where(static order => !string.IsNullOrWhiteSpace(order.Column))
            .Select(order => CopyAsSql.Quote(order.Column, dialect) + (order.Descending ? " desc" : " asc"));
        return string.Join(", ", parts);
    }

    /// <summary>
    /// 多列排序按生效顺序拼 ORDER BY 子句（不含前导 order by），NULL 位置按方言处理：
    /// PG 用 <c>NULLS LAST/FIRST</c>；MySQL/SQLite 用 <c>IS NULL</c> 前置表达式；
    /// SQL Server 用 <c>CASE WHEN col IS NULL</c> 前置表达式。
    /// 口径：升序 NULL 排最后，降序 NULL 排最前。
    /// </summary>
    public static string BuildOrderByNulls(IReadOnlyList<(string Column, bool Descending)> orders, SqlDialect dialect)
    {
        ArgumentNullException.ThrowIfNull(orders);
        var parts = orders
            .Where(static order => !string.IsNullOrWhiteSpace(order.Column))
            .Select(order => NullAwareColumn(order.Column, order.Descending, dialect));
        return string.Join(", ", parts);
    }

    /// <summary>单列排序片段，含方言对应的 NULL 位置处理。</summary>
    private static string NullAwareColumn(string column, bool descending, SqlDialect dialect)
    {
        var quoted = CopyAsSql.Quote(column, dialect);
        var direction = descending ? " desc" : " asc";
        return dialect switch
        {
            // PostgreSQL 原生支持 NULLS FIRST/LAST。
            SqlDialect.Postgres => quoted + direction + (descending ? " nulls first" : " nulls last"),
            // MySQL / SQLite：IS NULL 结果 0/1，升序把非空排前，降序把 NULL 排前。
            SqlDialect.MySql or SqlDialect.Sqlite =>
                "(" + quoted + " is null)" + (descending ? " desc" : " asc") + ", " + quoted + direction,
            // SQL Server 没有 IS NULL 排序修饰，用 CASE 表达式把 NULL 顶到首尾。
            SqlDialect.SqlServer =>
                "(case when " + quoted + " is null then " + (descending ? "0" : "1") + " else " + (descending ? "1" : "0")
                + " end) asc, " + quoted + direction,
            _ => quoted + direction,
        };
    }

    /// <summary>
    /// 表头三态循环：升序 → 降序 → 不排序。单击只留当前列；Shift 单击在现有排序里追加/循环。
    /// 返回新的排序列表（按点击先后排序）；降序再点一次即把该列移出。
    /// </summary>
    public static IReadOnlyList<(string Column, bool Descending)> NextOrder(
        IReadOnlyList<(string Column, bool Descending)> current, string column, bool append)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentException.ThrowIfNullOrWhiteSpace(column);

        var result = new List<(string Column, bool Descending)>();
        var matchIndex = -1;
        for (var i = 0; i < current.Count; i++)
        {
            if (current[i].Column.Equals(column, StringComparison.OrdinalIgnoreCase))
            {
                matchIndex = i;
            }
            else if (append)
            {
                result.Add(current[i]);
            }
        }

        if (matchIndex >= 0)
        {
            // 升序 → 降序；降序 → 不排序（不加回结果）。
            if (!current[matchIndex].Descending)
            {
                result.Add((column, true));
            }
        }
        else
        {
            result.Add((column, false));
        }

        return result;
    }

    /// <summary>把值按 like 口径包成含 % 的模式串；空值退回原样。</summary>
    public static string LikePattern(object? value)
    {
        var text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        return text.Length > 0 && text.StartsWith('%') && text.EndsWith('%') ? text : "%" + text + "%";
    }

    /// <summary>
    /// 打开表时按主键拼默认排序片段（不含 ORDER BY 关键字）。
    /// DataGrip 口径：数字主键按设置的升 / 降序排；非数字主键保持升序，只作分页稳定用，不套方向。
    /// <paramref name="numericEligible"/> 告知是否存在可套方向的数字主键；调用方据此给「无数字主键」确定提示。
    /// </summary>
    public static string BuildDefaultKeyOrder(
        IReadOnlyList<(string Column, bool Numeric)> keys,
        bool descending,
        SqlDialect dialect,
        out bool numericEligible)
    {
        ArgumentNullException.ThrowIfNull(keys);
        numericEligible = keys.Any(static key => key.Numeric);
        if (keys.Count == 0)
        {
            return string.Empty;
        }

        var suffix = descending ? " desc" : " asc";
        var parts = keys.Select(key =>
            CopyAsSql.Quote(key.Column, dialect) + (key.Numeric ? suffix : " asc"));
        return string.Join(", ", parts);
    }
}
