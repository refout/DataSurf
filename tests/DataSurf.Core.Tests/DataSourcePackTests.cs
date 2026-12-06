using DataSurf.Abstractions;
using DataSurf.Core.Connections;

namespace DataSurf.Core.Tests;

public sealed class DataSourcePackTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "datasurf-pack-" + Guid.NewGuid().ToString("N")[..8]);

    [Fact]
    public void RoundTrip_PreservesCoreFields()
    {
        var connections = new[]
        {
            new SavedConnection("c1", "探测库", "postgres", "Host=10.0.0.10;Database=datasurf_probe", Environment: "生产"),
        };

        var restored = DataSourcePack.Deserialize(DataSourcePack.Serialize(connections));

        var restoredConnection = Assert.Single(restored);
        Assert.Equal("探测库", restoredConnection.Name);
        Assert.Equal("postgres", restoredConnection.ProviderId);
        Assert.Contains("Host=10.0.0.10", restoredConnection.ConnectionString);
        Assert.Equal("生产", restoredConnection.Environment);
    }

    [Fact]
    public void ImportNew_SkipsExistingAndAddsMissing()
    {
        var store = new ConnectionStore(_directory);
        store.Save(new SavedConnection(string.Empty, "已有库", "postgres", "Host=localhost;Database=existing"));

        var incoming = new[]
        {
            new SavedConnection(string.Empty, "已有库", "mysql", "Server=localhost;Database=existing"),
            new SavedConnection(string.Empty, "新库", "mysql", "Server=localhost;Database=new"),
        };

        var (added, skipped) = DataSourcePack.ImportNew(store, incoming);

        Assert.Equal(1, added);
        Assert.Equal("已有库", Assert.Single(skipped));
        Assert.Equal(2, store.List().Count);
        Assert.NotNull(store.Find("新库"));
    }

    [Fact]
    public void Deserialize_MalformedJsonReturnsEmpty()
    {
        Assert.Empty(DataSourcePack.Deserialize("not a json"));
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
