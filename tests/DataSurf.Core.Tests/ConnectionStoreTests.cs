using DataSurf.Abstractions;
using DataSurf.Core.Connections;

namespace DataSurf.Core.Tests;

public sealed class ConnectionStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "datasurf-conn-" + Guid.NewGuid().ToString("N")[..8]);

    [Fact]
    public void AllowAgentSurvivesSaveAndReload()
    {
        var store = new ConnectionStore(_directory);
        store.Save(new SavedConnection("c1", "受限库", "postgres", "Host=localhost;Database=x", AllowAgent: false, ConnectTimeoutSeconds: 5, CommandTimeoutSeconds: 30, TimeZone: "Asia/Tokyo"));

        var stored = Assert.Single(store.List());
        Assert.False(stored.AllowAgent);
        Assert.Equal(5, stored.ConnectTimeoutSeconds);
        Assert.Equal(30, stored.CommandTimeoutSeconds);
        Assert.Equal("Asia/Tokyo", stored.TimeZone);
        Assert.False(store.ToProfile("受限库").AllowAgent);
        Assert.Equal(30, store.ToProfile("受限库").CommandTimeoutSeconds);
        Assert.Equal("Asia/Tokyo", store.ToProfile("受限库").TimeZone);
        Assert.Contains("\"allowAgent\": false", File.ReadAllText(Path.Combine(_directory, "connections.json")));
    }

    [Fact]
    public void LegacyEntryWithoutAllowAgentDefaultsToAllowed()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(
            Path.Combine(_directory, "connections.json"),
            """
            {"connections":[{"id":"c2","name":"旧库","provider":"postgres","connectionString":"Host=localhost","readOnly":false}]}
            """);

        var stored = Assert.Single(new ConnectionStore(_directory).List());
        Assert.True(stored.AllowAgent);
        Assert.Null(stored.TimeZone);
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
