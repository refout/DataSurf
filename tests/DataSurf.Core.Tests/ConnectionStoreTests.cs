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

    [Fact]
    public void OptionsSlotsSurviveSaveAndReloadFieldByField()
    {
        var store = new ConnectionStore(_directory);
        store.Save(new SavedConnection(
            "c3",
            "选项往返",
            "postgres",
            "Host=localhost;Database=x",
            SchemaControl: "manual",
            KeepAliveEnabled: true,
            KeepAliveTimeoutSeconds: 120,
            AutoCloseEnabled: true,
            AutoCloseTimeoutSeconds: 900,
            SingleDatabaseMode: true,
            ConnectionMode: "multiple",
            AutoSync: true,
            IntrospectionLevel: "2",
            SourceLoading: "all",
            SessionTemplate: "none",
            WarnOutdated: true,
            TrackNamespaces: true,
            UseMiniCat: true,
            ExternalModelData: "C:/models/ext.xml",
            CodeStyle: "postgres"));

        var stored = Assert.Single(store.List());
        Assert.Equal("manual", stored.SchemaControl);
        Assert.True(stored.KeepAliveEnabled);
        Assert.Equal(120, stored.KeepAliveTimeoutSeconds);
        Assert.True(stored.AutoCloseEnabled);
        Assert.Equal(900, stored.AutoCloseTimeoutSeconds);
        Assert.True(stored.SingleDatabaseMode);
        Assert.Equal("multiple", stored.ConnectionMode);
        Assert.True(stored.AutoSync);
        Assert.Equal("2", stored.IntrospectionLevel);
        Assert.Equal("all", stored.SourceLoading);
        Assert.Equal("none", stored.SessionTemplate);
        Assert.True(stored.WarnOutdated);
        Assert.True(stored.TrackNamespaces);
        Assert.True(stored.UseMiniCat);
        Assert.Equal("C:/models/ext.xml", stored.ExternalModelData);
        Assert.Equal("postgres", stored.CodeStyle);

        var profile = store.ToProfile("选项往返");
        Assert.Equal("manual", profile.SchemaControl);
        Assert.True(profile.KeepAliveEnabled);
        Assert.Equal(120, profile.KeepAliveTimeoutSeconds);
        Assert.True(profile.AutoCloseEnabled);
        Assert.Equal(900, profile.AutoCloseTimeoutSeconds);
        Assert.True(profile.SingleDatabaseMode);
        Assert.Equal("multiple", profile.ConnectionMode);
        Assert.True(profile.AutoSync);
        Assert.Equal("2", profile.IntrospectionLevel);
        Assert.Equal("all", profile.SourceLoading);
        Assert.Equal("none", profile.SessionTemplate);
        Assert.True(profile.WarnOutdated);
        Assert.True(profile.TrackNamespaces);
        Assert.True(profile.UseMiniCat);
        Assert.Equal("C:/models/ext.xml", profile.ExternalModelData);
        Assert.Equal("postgres", profile.CodeStyle);
    }

    [Fact]
    public void OptionsSlotsAreWrittenIntoJson()
    {
        var store = new ConnectionStore(_directory);
        store.Save(new SavedConnection(
            "c4",
            "落盘键名",
            "postgres",
            "Host=localhost;Database=x",
            SchemaControl: "disabled",
            KeepAliveEnabled: false,
            KeepAliveTimeoutSeconds: 60,
            AutoCloseEnabled: false,
            AutoCloseTimeoutSeconds: 300,
            SingleDatabaseMode: false,
            ConnectionMode: "separate",
            AutoSync: false,
            IntrospectionLevel: "3",
            SourceLoading: "none",
            SessionTemplate: "none",
            WarnOutdated: false,
            TrackNamespaces: false,
            UseMiniCat: false,
            ExternalModelData: "C:/models/ext2.xml",
            CodeStyle: "mysql"));

        var json = File.ReadAllText(Path.Combine(_directory, "connections.json"));
        foreach (var key in new[]
        {
            "schemaControl",
            "keepAliveEnabled",
            "keepAliveTimeoutSeconds",
            "autoCloseEnabled",
            "autoCloseTimeoutSeconds",
            "singleDatabaseMode",
            "connectionMode",
            "autoSync",
            "introspectionLevel",
            "sourceLoading",
            "sessionTemplate",
            "warnOutdated",
            "trackNamespaces",
            "useMiniCat",
            "externalModelData",
            "codeStyle",
        })
        {
            Assert.Contains("\"" + key + "\"", json);
        }
    }

    [Fact]
    public void LegacyEntryWithoutOptionsSlotsDefaultsToNullWithoutThrowing()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(
            Path.Combine(_directory, "connections.json"),
            """
            {"connections":[{"id":"c5","name":"老配置","provider":"postgres","connectionString":"Host=localhost","readOnly":false}]}
            """);

        var stored = Assert.Single(new ConnectionStore(_directory).List());
        Assert.Null(stored.SchemaControl);
        Assert.Null(stored.KeepAliveEnabled);
        Assert.Null(stored.KeepAliveTimeoutSeconds);
        Assert.Null(stored.AutoCloseEnabled);
        Assert.Null(stored.AutoCloseTimeoutSeconds);
        Assert.Null(stored.SingleDatabaseMode);
        Assert.Null(stored.ConnectionMode);
        Assert.Null(stored.AutoSync);
        Assert.Null(stored.IntrospectionLevel);
        Assert.Null(stored.SourceLoading);
        Assert.Null(stored.SessionTemplate);
        Assert.Null(stored.WarnOutdated);
        Assert.Null(stored.TrackNamespaces);
        Assert.Null(stored.UseMiniCat);
        Assert.Null(stored.ExternalModelData);
        Assert.Null(stored.CodeStyle);

        var profile = new ConnectionStore(_directory).ToProfile("老配置");
        Assert.Null(profile.SchemaControl);
        Assert.Null(profile.KeepAliveEnabled);
        Assert.Null(profile.KeepAliveTimeoutSeconds);
        Assert.Null(profile.AutoCloseEnabled);
        Assert.Null(profile.AutoCloseTimeoutSeconds);
        Assert.Null(profile.SingleDatabaseMode);
        Assert.Null(profile.ConnectionMode);
        Assert.Null(profile.AutoSync);
        Assert.Null(profile.IntrospectionLevel);
        Assert.Null(profile.SourceLoading);
        Assert.Null(profile.SessionTemplate);
        Assert.Null(profile.WarnOutdated);
        Assert.Null(profile.TrackNamespaces);
        Assert.Null(profile.UseMiniCat);
        Assert.Null(profile.ExternalModelData);
        Assert.Null(profile.CodeStyle);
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
