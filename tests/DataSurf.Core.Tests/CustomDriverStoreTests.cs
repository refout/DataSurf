using DataSurf.Core.Connections;

namespace DataSurf.Core.Tests;

public sealed class CustomDriverStoreTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "datasurf-drv-" + Guid.NewGuid().ToString("N")[..8], "drivers.json");

    [Fact]
    public void SaveReloadsAndRemovesById()
    {
        var store = new CustomDriverStore(_path);
        var saved = store.Save(new CustomDriver(string.Empty, "Oracle 19c", "oracle.jdbc.OracleDriver", "jdbc:oracle:thin:@//{host}:{port}/{database}", "sqlserver"));

        Assert.NotNull(store.Find("Oracle 19c"));
        Assert.Equal("drv-", saved.Id[..4]);

        var reloaded = new CustomDriverStore(_path);
        var found = reloaded.Find("Oracle 19c");
        Assert.NotNull(found);
        Assert.Equal("oracle.jdbc.OracleDriver", found!.DriverClass);
        Assert.Equal("sqlserver", found.ProviderId);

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
