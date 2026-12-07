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
}
