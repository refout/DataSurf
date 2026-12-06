using DataSurf.Core.Connections;

namespace DataSurf.Core.Tests;

public sealed class LinkedMappingStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ds-linked-" + Guid.NewGuid().ToString("N")[..8]);

    private LinkedMappingStore Store => new(Path.Combine(_folder, "linked-mappings.json"));

    [Fact]
    public void SaveThenListRoundTrips()
    {
        var store = Store;
        var mapping = new LinkedTableMapping(
            string.Empty, "src-conn", "public", "users", "tgt-conn", "public", "users", "id=id", "同构", DateTimeOffset.UtcNow);
        var saved = store.Save(mapping);
        var loaded = store.List();

        Assert.Single(loaded);
        Assert.Equal(saved.Id, loaded[0].Id);
        Assert.Equal("users", loaded[0].TargetTable);
    }

    [Fact]
    public void RemoveDeletesOnlyThatMapping()
    {
        var store = Store;
        store.Save(new LinkedTableMapping("m1", "a", string.Empty, "t1", "b", string.Empty, "u1", string.Empty, string.Empty, DateTimeOffset.UtcNow));
        store.Save(new LinkedTableMapping("m2", "a", string.Empty, "t2", "b", string.Empty, "u2", string.Empty, string.Empty, DateTimeOffset.UtcNow));

        Assert.True(store.Remove("m1"));
        Assert.Single(store.List());
    }

    [Fact]
    public void ClearForConnectionCascadesBothEnds()
    {
        var store = Store;
        store.Save(new LinkedTableMapping("m1", "src", string.Empty, "t1", "tgt", string.Empty, "u1", string.Empty, string.Empty, DateTimeOffset.UtcNow));
        store.Save(new LinkedTableMapping("m2", "other", string.Empty, "t2", "src", string.Empty, "u2", string.Empty, string.Empty, DateTimeOffset.UtcNow));

        Assert.Equal(2, store.ClearForConnection("src"));
        Assert.Empty(store.List());
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }
}
