using DataSurf.Abstractions;
using DataSurf.Core.Connections;

namespace DataSurf.Core.Tests;

/// <summary>
/// 架构模式 / 对象筛选器表达式随连接档落盘往返：与数据源对话框共享同一份 ConnectionProfile 状态，
/// 保存后重载不能丢字段。
/// </summary>
public sealed class ConnectionProfileFilterRoundTripTests
{
    [Fact]
    public void SchemasPatternAndObjectFilter_SurviveSaveAndReload()
    {
        var directory = Path.Combine(Path.GetTempPath(), "datasurf-filter-" + Guid.NewGuid().ToString("N")[..8]);
        var store = new ConnectionStore(directory);

        store.Save(new SavedConnection(
            "filter-db",
            "筛选库",
            "postgres",
            "Host=localhost;Database=x",
            SchemasPattern: "datasurf_cmp,datasurf_probe",
            ObjectFilter: "active"));

        var stored = Assert.Single(store.List());
        Assert.Equal("datasurf_cmp,datasurf_probe", stored.SchemasPattern);
        Assert.Equal("active", stored.ObjectFilter);

        var profile = store.ToProfile("筛选库");
        Assert.Equal("datasurf_cmp,datasurf_probe", profile.SchemasPattern);
        Assert.Equal("active", profile.ObjectFilter);
    }

    [Fact]
    public void LegacyEntryWithoutFilterFields_DefaultsToNull()
    {
        var directory = Path.Combine(Path.GetTempPath(), "datasurf-filter-legacy-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(directory);
        File.WriteAllText(
            Path.Combine(directory, "connections.json"),
            """
            {"connections":[{"id":"c1","name":"旧库","provider":"postgres","connectionString":"Host=localhost"}]}
            """);

        var stored = Assert.Single(new ConnectionStore(directory).List());
        Assert.Null(stored.SchemasPattern);
        Assert.Null(stored.ObjectFilter);
    }
}
