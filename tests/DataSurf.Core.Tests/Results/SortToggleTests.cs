using DataSurf.Core.Results.GridParity;

namespace DataSurf.Core.Tests.Results;

/// <summary>同列再次排序的方向裁决规则回归：Alt+单击翻转，显式指定方向不翻转。</summary>
public sealed class SortToggleTests
{
    private const bool Ascending = false;
    private const bool Descending = true;

    [Fact]
    public void ToggleClick首次排序落到请求方向()
    {
        Assert.Equal(Ascending, SortToggle.Resolve(null, Ascending, SortTriggerKind.ToggleClick));
    }

    [Fact]
    public void ToggleClick同列连续两次翻转回到原方向()
    {
        bool? current = null;
        var sequence = new List<bool>();

        current = SortToggle.Resolve(current, Ascending, SortTriggerKind.ToggleClick);
        sequence.Add(current.Value);

        current = SortToggle.Resolve(current, Ascending, SortTriggerKind.ToggleClick);
        sequence.Add(current.Value);

        current = SortToggle.Resolve(current, Ascending, SortTriggerKind.ToggleClick);
        sequence.Add(current.Value);

        Assert.Equal(new[] { Ascending, Descending, Ascending }, sequence);
    }

    [Fact]
    public void ToggleClick请求方向与当前不同时按请求落()
    {
        Assert.Equal(Ascending, SortToggle.Resolve(Descending, Ascending, SortTriggerKind.ToggleClick));
    }

    [Fact]
    public void 显式触发同方向不翻转()
    {
        Assert.Equal(Descending, SortToggle.Resolve(Descending, Descending, SortTriggerKind.Explicit));
        Assert.Equal(Ascending, SortToggle.Resolve(Ascending, Ascending, SortTriggerKind.Explicit));
    }

    [Fact]
    public void 显式降序菜单在已有降序上保持降序()
    {
        Assert.Equal(Descending, SortToggle.Resolve(Descending, Descending, SortTriggerKind.Explicit));
    }

    [Fact]
    public void 清除排序后重新点击回到升序()
    {
        // 模拟清除：当前方向清空为 null，再次 Alt+单击请求升序。
        Assert.Equal(Ascending, SortToggle.Resolve(null, Ascending, SortTriggerKind.ToggleClick));
    }

    [Fact]
    public void 追加非同列保留既有排序只按请求加入新列()
    {
        var orders = new List<(string Column, bool Descending)> { ("amount", Descending) };

        var existing = orders.FindIndex(order =>
            order.Column.Equals("id", StringComparison.OrdinalIgnoreCase));
        bool? current = existing >= 0 ? orders[existing].Descending : null;
        var resolved = SortToggle.Resolve(current, Ascending, SortTriggerKind.ToggleClick);
        orders.Add(("id", resolved));

        Assert.Equal(new[] { ("amount", Descending), ("id", Ascending) }, orders);
    }
}
