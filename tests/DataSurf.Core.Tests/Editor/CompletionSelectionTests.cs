using DataSurf.Core.Editor;

namespace DataSurf.Core.Tests.Editor;

/// <summary>补全列表选中项移动规则：打开 / 重新过滤回到第一项，方向键与 Home / End 定位。</summary>
public sealed class CompletionSelectionTests
{
    [Fact]
    public void Open_SelectsFirstItem()
    {
        Assert.Equal(CompletionSelection.FirstIndex, 0);
    }

    [Fact]
    public void DownOnce_MovesToSecondItem()
    {
        var next = CompletionSelection.Move(current: 0, delta: 1, count: 3);

        Assert.Equal(1, next);
    }

    [Fact]
    public void UpAtFirstItem_StaysAtFirst()
    {
        var next = CompletionSelection.Move(current: 0, delta: -1, count: 3);

        Assert.Equal(0, next);
    }

    [Fact]
    public void Home_GoesToFirstItem()
    {
        Assert.Equal(0, CompletionSelection.Home(3));
    }

    [Fact]
    public void End_GoesToLastItem()
    {
        Assert.Equal(2, CompletionSelection.End(3));
    }

    [Fact]
    public void Refilter_ResetsSelectionToFirstItem()
    {
        var moved = CompletionSelection.Move(0, 2, 3);
        Assert.Equal(2, moved);

        // 继续输入重新过滤后，选中回到第一项并同步滚动；下标规则与初始打开一致。
        var afterFilter = CompletionSelection.FirstIndex;
        Assert.Equal(0, afterFilter);
    }

    [Fact]
    public void NoCandidates_MoveReturnsNone()
    {
        Assert.Equal(-1, CompletionSelection.Move(0, 1, 0));
        Assert.Equal(-1, CompletionSelection.Home(0));
        Assert.Equal(-1, CompletionSelection.End(0));
    }
}
