using DataSurf.Core.Actions;
using Xunit;

namespace DataSurf.Core.Tests;

public sealed class CustomActionStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ds-actions-" + Guid.NewGuid().ToString("N")[..8]);

    private CustomActionStore Store => new(Path.Combine(_folder, "actions.json"));

    [Fact]
    public void SaveThenListRoundTrips()
    {
        Store.Save(new CustomAction("act-1", "活跃用户", "查最近登录", "node", null, "public", "users", "select * from users"));
        var actions = Store.List();
        Assert.Single(actions);
        Assert.Equal("public", actions[0].Schema);
        Assert.Equal("查最近登录", actions[0].Description);
    }

    [Fact]
    public void ImportKeepsExistingIds()
    {
        var store = Store;
        store.Save(new CustomAction("act-1", "原名", null, "connection", null, null, null, "select 1"));
        var exportPath = Path.Combine(_folder, "export.json");
        store.Export(exportPath);
        store.Save(new CustomAction("act-1", "改过的名字", null, "connection", null, null, null, "select 2"));
        var added = store.Import(exportPath);
        Assert.Equal(0, added);
        Assert.Equal("改过的名字", store.List().Single().Name);
    }

    [Fact]
    public void RemoveDeletesOnlyThatAction()
    {
        var store = Store;
        store.Save(new CustomAction("a", "一", null, "connection", null, null, null, "select 1"));
        store.Save(new CustomAction("b", "二", null, "connection", null, null, null, "select 2"));
        Assert.True(store.Remove("a"));
        Assert.Single(store.List());
        Assert.Equal("二", store.List()[0].Name);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }
}
