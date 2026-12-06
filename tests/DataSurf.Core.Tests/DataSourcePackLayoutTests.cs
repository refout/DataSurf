using DataSurf.Abstractions;
using DataSurf.Core.Connections;

namespace DataSurf.Core.Tests;

public class DataSourcePackLayoutTests
{
    [Fact]
    public void LayoutRoundTrip_PreservesConnectionOrderGroupsAndColumns()
    {
        var connections = new[]
        {
            new SavedConnection("c1", "alpha", "postgres", "Host=host;Database=a"),
            new SavedConnection("c2", "beta", "mysql", "Server=host;Database=b"),
            new SavedConnection("c3", "gamma", "sqlite", "Data Source=:memory:"),
        };
        var layout = new DataSourcePack.PackLayout(
            ["alpha", "beta", "gamma"],
            ["schema", "public"],
            ["id", "name"]);

        var json = DataSourcePack.Serialize(connections, layout);
        var restoredLayout = DataSourcePack.ReadLayout(json);

        Assert.NotNull(restoredLayout);
        Assert.Equal(new[] { "alpha", "beta", "gamma" }, restoredLayout!.ConnectionOrder);
        Assert.Equal(new[] { "schema", "public" }, restoredLayout.Groups);
        Assert.Equal(new[] { "id", "name" }, restoredLayout.Columns);

        var restoredConnections = DataSourcePack.Deserialize(json);
        Assert.Equal(3, restoredConnections.Count);
        Assert.Equal("alpha", restoredConnections[0].Name);
    }

    [Fact]
    public void MissingLayout_ReturnsNull()
    {
        Assert.Null(DataSourcePack.ReadLayout("{}"));
        Assert.Null(DataSourcePack.ReadLayout("{\"connections\": []}"));
    }
}
