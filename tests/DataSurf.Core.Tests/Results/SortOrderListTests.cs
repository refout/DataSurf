using DataSurf.Core.Results.GridParity;

namespace DataSurf.Core.Tests.Results;

/// <summary>ORDER BY 列序落盘规则：叠加保留既有列，图标裸点整体替换。</summary>
public sealed class SortOrderListTests
{
    private const bool Ascending = false;
    private const bool Descending = true;

    [Fact]
    public void 图标裸点替换掉其它列的排序()
    {
        var current = new List<(string Column, bool Descending)> { ("amount", Descending), ("id", Ascending) };

        var next = SortOrderList.Apply(current, "user_name", Ascending, SortTriggerKind.ReplaceClick);

        Assert.Equal(new[] { ("user_name", Ascending) }, next);
    }

    [Fact]
    public void 图标裸点同列再点翻成降序()
    {
        var current = new List<(string Column, bool Descending)> { ("amount", Ascending) };

        var next = SortOrderList.Apply(current, "amount", Ascending, SortTriggerKind.ReplaceClick);

        Assert.Equal(new[] { ("amount", Descending) }, next);
    }

    [Fact]
    public void Alt叠加保留其它列并追加新列()
    {
        var current = new List<(string Column, bool Descending)> { ("amount", Descending) };

        var next = SortOrderList.Apply(current, "id", Ascending, SortTriggerKind.ToggleClick);

        Assert.Equal(new[] { ("amount", Descending), ("id", Ascending) }, next);
    }

    [Fact]
    public void 显式触发不改既有列的方向()
    {
        var current = new List<(string Column, bool Descending)> { ("amount", Descending) };

        var next = SortOrderList.Apply(current, "amount", Descending, SortTriggerKind.Explicit);

        Assert.Equal(new[] { ("amount", Descending) }, next);
    }
}
