using DataSurf.Core.History;
using Xunit;

namespace DataSurf.Core.Tests;

public sealed class FileHistoryStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ds-history-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly string _file = Path.Combine(Path.GetTempPath(), "probe.sql");

    public FileHistoryStoreTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void SnapshotsAreListedNewestFirst()
    {
        var store = new FileHistoryStore(_root);
        var start = DateTimeOffset.Parse("2026-12-03T10:00:00+08:00");

        Assert.True(store.Snapshot(_file, "select 1;\n", start));
        Assert.True(store.Snapshot(_file, "select 1;\nselect 2;\n", start.AddMinutes(1)));
        Assert.True(store.Snapshot(_file, "select 1;\nselect 2;\nselect 3;\n", start.AddMinutes(2)));

        var versions = store.List(_file);
        Assert.Equal(3, versions.Count);
        Assert.True(versions[0].SavedAt > versions[1].SavedAt);
        Assert.Equal(3, versions[0].LineCount);
        Assert.Equal(1, versions[0].Added);
        Assert.Equal(0, versions[0].Removed);
    }

    [Fact]
    public void ReadReturnsExactContent()
    {
        var store = new FileHistoryStore(_root);
        const string content = "-- 中文与 'quotes'\r\nselect 'x';\n";
        store.Snapshot(_file, content, DateTimeOffset.Now);

        var version = store.List(_file).Single();
        Assert.Equal(content, store.Read(_file, version.Id));
    }

    [Fact]
    public void RetentionKeepsNewestFifty()
    {
        var store = new FileHistoryStore(_root);
        var start = DateTimeOffset.Parse("2026-12-03T09:00:00+08:00");
        for (var i = 0; i < 55; i++)
        {
            store.Snapshot(_file, "line " + i + "\n", start.AddMinutes(i));
        }

        var versions = store.List(_file);
        Assert.Equal(FileHistoryStore.Limit, versions.Count);
        Assert.Equal("line 54\n", store.Read(_file, versions[0].Id));
    }

    [Fact]
    public void PruneDropsVersionsOlderThanThirtyDays()
    {
        var store = new FileHistoryStore(_root);
        var now = DateTimeOffset.Parse("2026-12-03T10:00:00+08:00");
        store.Snapshot(_file, "old\n", now.AddDays(-40));
        store.Snapshot(_file, "new\n", now);

        store.Prune(_file, now);

        var versions = store.List(_file);
        Assert.Single(versions);
        Assert.Equal("new\n", store.Read(_file, versions[0].Id));
    }

    [Fact]
    public void EmptyContentIsSkipped()
    {
        var store = new FileHistoryStore(_root);
        Assert.False(store.Snapshot(_file, string.Empty, DateTimeOffset.Now));
        Assert.Empty(store.List(_file));
    }
}
