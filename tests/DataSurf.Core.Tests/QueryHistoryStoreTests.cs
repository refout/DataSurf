using DataSurf.Core.History;

namespace DataSurf.Core.Tests;

public sealed class QueryHistoryStoreTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "datasurf-history-" + Guid.NewGuid().ToString("n"));

    private string Path_ => Path.Combine(_directory, "history.json");

    [Fact]
    public void ListsNewestFirstWithDurationAndRows()
    {
        var store = new QueryHistoryStore(Path_);

        store.Add(HistoryEntry.Success("默认连接", "postgres", "select 1", TimeSpan.FromMilliseconds(12), 1));
        store.Add(HistoryEntry.Success("默认连接", "postgres", "select 2", TimeSpan.FromMilliseconds(34), 2));
        store.Add(HistoryEntry.Success("默认连接", "postgres", "select 3", TimeSpan.FromMilliseconds(56), 3));

        var entries = store.Snapshot();

        Assert.Equal(3, entries.Count);
        Assert.Equal("select 3", entries[0].Sql);
        Assert.Equal(56, entries[0].DurationMs);
        Assert.Equal(3, entries[0].Rows);
    }

    [Fact]
    public void FiltersByConnectionAndText()
    {
        var store = new QueryHistoryStore(Path_);
        store.Add(HistoryEntry.Success("默认连接", "postgres", "select * from users", TimeSpan.Zero, 2));
        store.Add(HistoryEntry.Success("生产库", "postgres", "select * from orders", TimeSpan.Zero, 5));
        store.Add(HistoryEntry.Failure("生产库", "postgres", "delete from orders", TimeSpan.Zero, "permission denied"));

        Assert.Equal(2, store.Query(connection: "生产库").Count);
        Assert.Equal(2, store.Query(text: "orders").Count);
        Assert.Single(store.Query(connection: "生产库", text: "delete"));
        Assert.Single(store.Query(succeeded: false));
    }

    [Fact]
    public void KeepsRecordsWhenDisabledButStopsAdding()
    {
        var store = new QueryHistoryStore(Path_);
        store.Add(HistoryEntry.Success("默认连接", "postgres", "select 1", TimeSpan.Zero, 1));
        store.Enabled = false;

        store.Add(HistoryEntry.Success("默认连接", "postgres", "select 2", TimeSpan.Zero, 1));

        Assert.Single(store.Snapshot());
        Assert.Equal("select 1", store.Snapshot()[0].Sql);
    }

    [Fact]
    public void EvictsOldestAtLimit()
    {
        var store = new QueryHistoryStore(Path_, limit: 3);

        for (var i = 0; i < 5; i++)
        {
            store.Add(HistoryEntry.Success("默认连接", "postgres", "select " + i, TimeSpan.Zero, i));
        }

        var entries = store.Snapshot();

        Assert.Equal(3, entries.Count);
        Assert.Equal("select 4", entries[0].Sql);
        Assert.DoesNotContain(entries, e => e.Sql is "select 0" or "select 1");
    }

    [Fact]
    public void PersistsAcrossReload()
    {
        var store = new QueryHistoryStore(Path_);
        store.Add(HistoryEntry.Success("默认连接", "postgres", "select 42", TimeSpan.FromMilliseconds(7), 1));

        var reloaded = new QueryHistoryStore(Path_);

        Assert.Single(reloaded.Snapshot());
        Assert.Equal("select 42", reloaded.Snapshot()[0].Sql);
        Assert.Null(reloaded.LastWriteError);
    }

    [Fact]
    public void RemovesAndClears()
    {
        var store = new QueryHistoryStore(Path_);
        var first = HistoryEntry.Success("默认连接", "postgres", "select 1", TimeSpan.Zero, 1);
        store.Add(first);
        store.Add(HistoryEntry.Success("默认连接", "postgres", "select 2", TimeSpan.Zero, 1));

        Assert.True(store.Remove(first.Id));
        Assert.False(store.Remove(first.Id));
        Assert.Equal(1, store.Clear());
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
