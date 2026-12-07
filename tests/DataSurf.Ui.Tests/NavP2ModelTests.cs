using DataSurf.Desktop.Workspace.Bookmarks;
using DataSurf.Desktop.Workspace.Search;
using DataSurf.Desktop.Workspace.Switcher;

namespace DataSurf.Ui.Tests;

public sealed class NavP2ModelTests
{
    [Fact]
    public void BookmarkOptionsDefaultsToSourceAutoscrollOnly()
    {
        var options = new BookmarkViewOptions();

        Assert.True(options.AutoscrollToSource);
        Assert.False(options.AskBeforeDelete);
        Assert.False(options.AutoscrollFromSource);
        Assert.False(options.GroupByLine);
    }

    [Fact]
    public void FinderCollectsAllCaseInsensitiveOffsets()
    {
        var offsets = OccurrenceFinder.FindOffsets("Alpha alpha ALPHA", "alpha");

        Assert.Equal(3, offsets.Count);
        Assert.Equal(new[] { 0, 6, 12 }, offsets);
    }

    [Fact]
    public void FinderReturnsEmptyForEmptyNeedle()
    {
        Assert.Empty(OccurrenceFinder.FindOffsets("text", string.Empty));
    }

    [Fact]
    public void SwitcherItemTracksModifiedFlag()
    {
        var clean = new SwitcherItem("查询", "页签", () => { });
        var modified = new SwitcherItem("查询*", "页签", () => { }, Modified: true);

        Assert.False(clean.Modified);
        Assert.True(modified.Modified);
    }

    [Fact]
    public void BookmarkEntryCarriesOptionalTabTitle()
    {
        var entry = new BookmarkEntry("页签", "查询 1", 0, "查询 1");

        Assert.Null(entry.DocumentTitle);
        Assert.Equal("查询 1", entry.Label);
    }
}
