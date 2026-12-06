using System.Globalization;

namespace DataSurf.Core.Results;

/// <summary>
/// 单列聚合结果。<see cref="Average"/> 的分母只计非空可解析数值，NULL 不计入。
/// </summary>
public sealed record AggregateStats(
    int Count,
    int NonNull,
    int Distinct,
    decimal? Sum,
    double? Average,
    object? Minimum,
    object? Maximum)
{
    /// <summary>没有可统计的值时的空结果。</summary>
    public static AggregateStats Empty { get; } = new(0, 0, 0, null, null, null, null);
}

/// <summary>
/// 聚合纯计算：计数 / 非空 / 去重 / 求和 / 均值 / 最小 / 最大。
/// 不接触界面与数据库，便于离线单测覆盖 NULL 与非数值口径。
/// </summary>
public static class ValueAggregates
{
    /// <summary>
    /// 计算一组单元格值的聚合。<paramref name="format"/> 用于去重口径；数值解析失败的非空值不计入求和/均值。
    /// </summary>
    public static AggregateStats Compute(IReadOnlyList<object?> values, Func<object?, string> format)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(format);

        if (values.Count == 0)
        {
            return AggregateStats.Empty;
        }

        var present = values.Where(static value => value is not null and not DBNull).ToArray();
        var distinct = present.Select(format).Distinct(StringComparer.Ordinal).Count();

        var numbers = new List<decimal>();
        foreach (var value in present)
        {
            if (decimal.TryParse(format(value), NumberStyles.Any, CultureInfo.InvariantCulture, out var number))
            {
                numbers.Add(number);
            }
        }

        decimal? sum = numbers.Count > 0 ? numbers.Sum() : null;
        double? average = numbers.Count > 0 ? (double)numbers.Sum() / numbers.Count : null;

        object? minimum = null;
        object? maximum = null;
        foreach (var value in present)
        {
            if (minimum is null || CompareValue(value, minimum) < 0)
            {
                minimum = value;
            }

            if (maximum is null || CompareValue(value, maximum) > 0)
            {
                maximum = value;
            }
        }

        return new AggregateStats(
            Count: values.Count,
            NonNull: present.Length,
            Distinct: distinct,
            Sum: sum,
            Average: average,
            Minimum: minimum,
            Maximum: maximum);
    }

    private static int CompareValue(object? left, object? right)
    {
        if (left is null)
        {
            return right is null ? 0 : 1;
        }

        if (right is null)
        {
            return -1;
        }

        return left is IComparable comparable && left.GetType() == right.GetType()
            ? comparable.CompareTo(right)
            : string.Compare(left.ToString(), right.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
