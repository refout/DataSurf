using DataSurf.Core.Results.GridParity;

namespace DataSurf.Core.Tests.Results;

/// <summary>结果集筛选表达式共享历史：会话内存、去重、上限 20、最新在前；不落盘。</summary>
public class FilterExpressionHistoryTests
{
    public FilterExpressionHistoryTests()
    {
        FilterHistoryStore.FilterExpression.Clear();
    }

    [Fact]
    public void RepeatedExpression_IsDeduplicated_KeptOnce()
    {
        FilterHistoryStore.FilterExpression.Add("name = 'a'", FilterHistoryStore.FilterExpressionHistoryLimit);
        FilterHistoryStore.FilterExpression.Add("id > 10", FilterHistoryStore.FilterExpressionHistoryLimit);
        FilterHistoryStore.FilterExpression.Add("name = 'a'", FilterHistoryStore.FilterExpressionHistoryLimit);

        var entries = FilterHistoryStore.FilterExpression.Entries;
        Assert.Equal(2, entries.Count);
        Assert.Equal("name = 'a'", entries[0]);
        Assert.Equal("id > 10", entries[1]);
    }

    [Fact]
    public void TwentyFiveSubmissions_KeepLatestTwenty_OrderNewestFirst()
    {
        for (var i = 1; i <= 25; i++)
        {
            FilterHistoryStore.FilterExpression.Add($"expr {i}", FilterHistoryStore.FilterExpressionHistoryLimit);
        }

        var entries = FilterHistoryStore.FilterExpression.Entries;
        Assert.Equal(20, entries.Count);
        Assert.Equal("expr 25", entries[0]);
        Assert.Equal("expr 6", entries[19]);
        Assert.DoesNotContain(entries, static e => e == "expr 5");
    }

    [Fact]
    public void EmptyString_IsNotRecorded()
    {
        FilterHistoryStore.FilterExpression.Add("   ", FilterHistoryStore.FilterExpressionHistoryLimit);

        Assert.Empty(FilterHistoryStore.FilterExpression.Entries);
    }
}
