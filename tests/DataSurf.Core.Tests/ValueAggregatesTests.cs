using DataSurf.Core.Results;

namespace DataSurf.Core.Tests;

public sealed class ValueAggregatesTests
{
    private static string Format(object? value) => value?.ToString() ?? string.Empty;

    [Fact]
    public void CountAndNonNullDistinctAreTracked()
    {
        var stats = ValueAggregates.Compute([1, 1, 2, null, DBNull.Value], Format);

        Assert.Equal(5, stats.Count);
        Assert.Equal(3, stats.NonNull);
        Assert.Equal(2, stats.Distinct);
    }

    [Fact]
    public void AverageDenominatorExcludesNullsAndNonNumeric()
    {
        // 数值 10、20；NULL 与文本不计入分母，均值应为 15。
        var stats = ValueAggregates.Compute([10, 20, null, "abc"], Format);

        Assert.Equal(30m, stats.Sum);
        Assert.Equal(15.0, stats.Average);
    }

    [Fact]
    public void MinMaxPickComparableValues()
    {
        var stats = ValueAggregates.Compute([3, 1, 2, null], Format);

        Assert.Equal(1, stats.Minimum);
        Assert.Equal(3, stats.Maximum);
    }

    [Fact]
    public void EmptyInputReturnsEmptyStats()
    {
        var stats = ValueAggregates.Compute(Array.Empty<object?>(), Format);

        Assert.Equal(AggregateStats.Empty, stats);
        Assert.Null(stats.Average);
    }
}
