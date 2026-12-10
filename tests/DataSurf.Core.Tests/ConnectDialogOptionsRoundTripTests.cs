using DataSurf.Abstractions;
using DataSurf.Core.Connections;

namespace DataSurf.Core.Tests;

/// <summary>
/// Options 分页选项经连接档落盘往返：保存后重载不能丢字段。
/// 覆盖模式切换、保活/自动断开、单库模式、连接模式、自动同步、内省级别/源加载、
/// 过时告警、命名空间跟踪、预内省模型与外部模型数据等既有持久化键。
/// </summary>
public sealed class ConnectDialogOptionsRoundTripTests
{
    [Fact]
    public void OptionsFields_SurviveSaveAndReload()
    {
        var directory = Path.Combine(Path.GetTempPath(), "datasurf-options-" + Guid.NewGuid().ToString("N")[..8]);
        var store = new ConnectionStore(directory);

        store.Save(new SavedConnection(
            "options-db",
            "选项库",
            "postgres",
            "Host=localhost;Database=x",
            StartupScript: "set search_path to demo",
            IntrospectionScope: "schema",
            IdleDisconnectSeconds: 600,
            SchemaControl: "manual",
            KeepAliveEnabled: true,
            KeepAliveTimeoutSeconds: 120,
            AutoCloseEnabled: true,
            AutoCloseTimeoutSeconds: 300,
            SingleDatabaseMode: true,
            ConnectionMode: "multiple",
            AutoSync: true,
            IntrospectionLevel: "2",
            SourceLoading: "allExclSystem",
            SessionTemplate: "none",
            WarnOutdated: true,
            TrackNamespaces: true,
            UseMiniCat: true,
            ExternalModelData: "models/ext.xml"));

        var stored = Assert.Single(store.List());
        Assert.Equal("manual", stored.SchemaControl);
        Assert.True(stored.KeepAliveEnabled);
        Assert.Equal(120, stored.KeepAliveTimeoutSeconds);
        Assert.True(stored.AutoCloseEnabled);
        Assert.Equal(300, stored.AutoCloseTimeoutSeconds);
        Assert.True(stored.SingleDatabaseMode);
        Assert.Equal("multiple", stored.ConnectionMode);
        Assert.True(stored.AutoSync);
        Assert.Equal("2", stored.IntrospectionLevel);
        Assert.Equal("allExclSystem", stored.SourceLoading);
        Assert.Equal("none", stored.SessionTemplate);
        Assert.True(stored.WarnOutdated);
        Assert.True(stored.TrackNamespaces);
        Assert.True(stored.UseMiniCat);
        Assert.Equal("models/ext.xml", stored.ExternalModelData);

        var profile = store.ToProfile("选项库");
        Assert.Equal("set search_path to demo", profile.StartupScript);
        Assert.Equal("schema", profile.IntrospectionScope);
        Assert.Equal(600, profile.IdleDisconnectSeconds);
        Assert.Equal("manual", profile.SchemaControl);
        Assert.True(profile.KeepAliveEnabled);
        Assert.Equal(120, profile.KeepAliveTimeoutSeconds);
        Assert.True(profile.AutoCloseEnabled);
        Assert.Equal(300, profile.AutoCloseTimeoutSeconds);
        Assert.True(profile.SingleDatabaseMode);
        Assert.Equal("multiple", profile.ConnectionMode);
        Assert.True(profile.AutoSync);
        Assert.Equal("2", profile.IntrospectionLevel);
        Assert.Equal("allExclSystem", profile.SourceLoading);
        Assert.True(profile.WarnOutdated);
        Assert.True(profile.TrackNamespaces);
        Assert.True(profile.UseMiniCat);
        Assert.Equal("models/ext.xml", profile.ExternalModelData);
    }

    [Fact]
    public void LegacyEntryWithoutOptionsFields_DefaultsToNull()
    {
        var directory = Path.Combine(Path.GetTempPath(), "datasurf-options-legacy-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(directory);
        File.WriteAllText(
            Path.Combine(directory, "connections.json"),
            """
            {"connections":[{"id":"c1","name":"旧库","provider":"postgres","connectionString":"Host=localhost"}]}
            """);

        var stored = Assert.Single(new ConnectionStore(directory).List());
        Assert.Null(stored.SchemaControl);
        Assert.Null(stored.KeepAliveEnabled);
        Assert.Null(stored.AutoCloseEnabled);
        Assert.Null(stored.SingleDatabaseMode);
        Assert.Null(stored.ConnectionMode);
        Assert.Null(stored.AutoSync);
        Assert.Null(stored.IntrospectionLevel);
        Assert.Null(stored.SourceLoading);
        Assert.Null(stored.WarnOutdated);
        Assert.Null(stored.TrackNamespaces);
        Assert.Null(stored.UseMiniCat);
        Assert.Null(stored.ExternalModelData);
    }
}
