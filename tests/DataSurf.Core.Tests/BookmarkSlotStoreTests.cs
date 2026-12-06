using DataSurf.Core.Bookmarks;

namespace DataSurf.Core.Tests;

public sealed class BookmarkSlotStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "datasurf-bookmarks-" + Guid.NewGuid().ToString("N")[..8]);

    private string StorePath => Path.Combine(_directory, "bookmarks.json");

    [Fact]
    public void SetAndReloadRoundTripPersistsLineColumnAndDescription()
    {
        var store = new BookmarkSlotStore(StorePath);
        store.Set("doc-a", "0", 3, 4, "探针描述");
        store.Set("doc-a", "C", 5, 2, string.Empty);

        var reloaded = new BookmarkSlotStore(StorePath);
        Assert.True(reloaded.TryGet("doc-a", "0", out var zero));
        Assert.Equal(3, zero.Line);
        Assert.Equal(4, zero.Column);
        Assert.Equal("探针描述", zero.DescriptionOrEmpty);
        Assert.True(reloaded.TryGet("doc-a", "C", out var letter));
        Assert.Equal(5, letter.Line);
        Assert.Equal(2, letter.Column);
    }

    [Fact]
    public void RemoveSlotDropsEntryOnReload()
    {
        var store = new BookmarkSlotStore(StorePath);
        store.Set("doc-a", "0", 2, 1, "甲");
        store.Remove("doc-a", "0");

        var reloaded = new BookmarkSlotStore(StorePath);
        Assert.False(reloaded.TryGet("doc-a", "0", out _));
    }

    [Fact]
    public void DocumentsAreIsolated()
    {
        var store = new BookmarkSlotStore(StorePath);
        store.Set("doc-a", "0", 2, 1, "甲");

        Assert.False(store.TryGet("doc-b", "0", out _));
        Assert.Empty(store.ForDocument("doc-b"));
    }

    [Fact]
    public void RemoveLineClearsOnlySlotsOnThatLine()
    {
        var store = new BookmarkSlotStore(StorePath);
        store.Set("doc-a", "0", 3, 1, "甲");
        store.Set("doc-a", "C", 3, 2, "乙");
        store.Set("doc-a", "D", 5, 1, "丙");

        store.RemoveLine("doc-a", 3);

        Assert.False(store.TryGet("doc-a", "0", out _));
        Assert.False(store.TryGet("doc-a", "C", out _));
        Assert.True(store.TryGet("doc-a", "D", out var d));
        Assert.Equal(5, d.Line);
    }

    [Fact]
    public void CorruptFileLoadsAsEmptyWithoutThrowing()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(StorePath, "{ not json");

        var store = new BookmarkSlotStore(StorePath);
        Assert.Empty(store.ForDocument("doc-a"));
        Assert.False(store.TryGet("doc-a", "0", out _));
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
