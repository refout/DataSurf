using DataSurf.Core.History;

namespace DataSurf.Core.Tests;

/// <summary>编辑器本地历史：快照留痕、回读、去重与落盘重启回读。</summary>
public sealed class EditorHistoryStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ds-editor-history-" + Guid.NewGuid().ToString("N"));

    public EditorHistoryStoreTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void SnapshotsListedNewestFirstAndContentRoundTrips()
    {
        var store = new EditorHistoryStore(Path.Combine(_folder, "history.json"));
        store.Snapshot("doc:query", "select 1;\n");
        store.Snapshot("doc:query", "select 1;\nselect 2;\n");

        var entries = store.List("doc:query");
        Assert.Equal(2, entries.Count);
        Assert.True(entries[0].At >= entries[1].At);
        Assert.Equal("select 1;\nselect 2;\n", store.Read("doc:query", entries[0].Id));
    }

    [Fact]
    public void IdenticalConsecutiveSnapshotIsSkipped()
    {
        var store = new EditorHistoryStore(Path.Combine(_folder, "history.json"));
        store.Snapshot("doc:query", "select 1;\n");
        store.Snapshot("doc:query", "select 1;\n");

        Assert.Single(store.List("doc:query"));
    }

    [Fact]
    public void PersistsAcrossRestart()
    {
        var path = Path.Combine(_folder, "history.json");
        var first = new EditorHistoryStore(path);
        first.Snapshot("doc:query", "select 1;\n");
        first.Snapshot("doc:query", "select 2;\n");

        var reloaded = new EditorHistoryStore(path);
        var entries = reloaded.List("doc:query");
        Assert.Equal(2, entries.Count);
        Assert.Equal("select 2;\n", reloaded.Read("doc:query", entries[0].Id));
    }

    [Fact]
    public void EmptySourceOrContentIsSkipped()
    {
        var store = new EditorHistoryStore(Path.Combine(_folder, "history.json"));
        store.Snapshot(string.Empty, "select 1;\n");
        store.Snapshot("doc:query", string.Empty);

        Assert.Empty(store.List("doc:query"));
    }
}
