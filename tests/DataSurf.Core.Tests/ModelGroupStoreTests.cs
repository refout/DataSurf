using DataSurf.Core.Connections;

namespace DataSurf.Core.Tests;

public sealed class ModelGroupStoreTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "datasurf-model-" + Guid.NewGuid().ToString("N")[..8], "model-groups.json");

    [Fact]
    public void SaveReloadsObjectsAndRemovesById()
    {
        var store = new ModelGroupStore(_path);
        var objects = new[]
        {
            new ModelObject("table", "public", "orders"),
            new ModelObject("view", "public", "order_summary"),
        };
        var saved = store.Save(new ModelGroup(
            string.Empty,
            "模型-public",
            "dsrc2-probe",
            "public",
            objects,
            DateTimeOffset.UtcNow));

        Assert.NotNull(store.Find("模型-public"));
        Assert.Equal("mdl-", saved.Id[..4]);

        var reloaded = new ModelGroupStore(_path);
        var found = reloaded.Find("模型-public");
        Assert.NotNull(found);
        Assert.Equal(2, found!.Objects.Count);
        Assert.Equal("orders", found.Objects[0].Name);
        Assert.Equal("view", found.Objects[1].Kind);

        Assert.True(reloaded.Remove(saved.Id));
        Assert.Empty(reloaded.List());
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path.GetDirectoryName(_path)!, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
