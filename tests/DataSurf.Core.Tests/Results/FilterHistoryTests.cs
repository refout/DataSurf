using DataSurf.Core.Results.GridParity;

namespace DataSurf.Core.Tests.Results;

/// <summary>筛选 / 排序会话历史：新条目置顶、重复去重、按容量截断、空串不入列。</summary>
public class FilterHistoryTests
{
    [Fact]
    public void NewEntriesArePrepended()
    {
        var history = new FilterHistory();

        history.Add("a", 10);
        history.Add("b", 10);

        Assert.Equal(new[] { "b", "a" }, history.Entries);
    }

    [Fact]
    public void DuplicateIgnoreCaseMovesToTop()
    {
        var history = new FilterHistory();

        history.Add("a", 10);
        history.Add("b", 10);
        history.Add("A", 10);

        Assert.Equal(new[] { "A", "b" }, history.Entries);
    }

    [Fact]
    public void CapacityTruncatesOldestEntries()
    {
        var history = new FilterHistory();

        foreach (var entry in new[] { "a", "b", "c", "d" })
        {
            history.Add(entry, 3);
        }

        Assert.Equal(new[] { "d", "c", "b" }, history.Entries);
    }

    [Fact]
    public void BlankEntryIsIgnored()
    {
        var history = new FilterHistory();

        history.Add("   ", 10);
        history.Add(null!, 10);

        Assert.Empty(history.Entries);
    }

    [Fact]
    public void CapacityFloorIsOne()
    {
        var history = new FilterHistory();

        history.Add("a", 0);
        history.Add("b", -5);

        Assert.Single(history.Entries);
        Assert.Equal("b", history.Entries[0]);
    }

    [Fact]
    public void CompleteConditionWithOperatorAndValueIsStoredWhole()
    {
        var history = new FilterHistory();

        // 只存列名视为缺陷：运算符与值必须随条件串一起回显，内部空格口径保持一致。
        history.Add("  amount > 10  ", 10);

        Assert.Single(history.Entries);
        Assert.Equal("amount > 10", history.Entries[0]);
    }

    [Fact]
    public void CapacityTenKeepsMostRecentTenInOrder()
    {
        var history = new FilterHistory();

        for (var i = 1; i <= 11; i++)
        {
            history.Add($"col_{i} = {i}", 10);
        }

        Assert.Equal(10, history.Entries.Count);
        // 保留最近 10 条（col_11 .. col_2），最旧的 col_1 被截掉；顺序仍为最新在前。
        Assert.Equal(
            new[]
            {
                "col_11 = 11", "col_10 = 10", "col_9 = 9", "col_8 = 8", "col_7 = 7",
                "col_6 = 6", "col_5 = 5", "col_4 = 4", "col_3 = 3", "col_2 = 2",
            },
            history.Entries);
    }

    [Fact]
    public void DuplicateConditionDoesNotCreateSecondEntry()
    {
        var history = new FilterHistory();

        history.Add("amount > 10", 10);
        history.Add("amount > 10", 10);

        Assert.Single(history.Entries);
        Assert.Equal("amount > 10", history.Entries[0]);
    }
}
