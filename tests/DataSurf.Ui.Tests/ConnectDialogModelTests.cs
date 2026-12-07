using DataSurf.Abstractions;
using DataSurf.Desktop.Connections.Dialog;

namespace DataSurf.Ui.Tests;

public class ConnectDialogModelTests
{
    [Fact]
    public void Badges_MarkReadOnlyAndProduction()
    {
        var profile = new ConnectionProfile("postgres", "prod", "Host=x", ReadOnly: true, Environment: "生产");

        Assert.True(DataSourceBadges.IsReadOnly(profile));
        Assert.True(DataSourceBadges.IsProduction(profile));
    }

    [Fact]
    public void Badges_IgnoreOtherEnvironmentValues()
    {
        var profile = new ConnectionProfile("mysql", "dev", "Server=x");

        Assert.False(DataSourceBadges.IsProduction(profile));
        Assert.False(DataSourceBadges.IsReadOnly(profile));
    }

    [Fact]
    public void Group_ByProviderLabel_PreservesFirstAppearanceOrder()
    {
        var drafts = new List<DataSourceDraft>
        {
            new() { Id = "1", Profile = new ConnectionProfile("mysql", "a", "Server=x") },
            new() { Id = "2", Profile = new ConnectionProfile("postgres", "b", "Host=x") },
            new() { Id = "3", Profile = new ConnectionProfile("postgres", "c", "Host=x") },
            new() { Id = "4", Profile = new ConnectionProfile("mysql", "d", "Server=y") },
        };

        var groups = DataSourceGrouping.Group(drafts);

        Assert.Equal(2, groups.Count);
        Assert.Equal("MySQL", groups[0].Key);
        Assert.Equal("PostgreSQL", groups[1].Key);
        Assert.Equal(2, groups[0].Count());
        Assert.Equal(2, groups[1].Count());
    }

    [Theory]
    [InlineData("postgres", "select version()")]
    [InlineData("mysql", "select version()")]
    [InlineData("sqlserver", "select @@version")]
    [InlineData("sqlite", "select sqlite_version()")]
    public void Probe_VersionSql_KnownProviders(string provider, string expected)
    {
        Assert.Equal(expected, ConnectionProbe.VersionSql(provider));
    }

    [Fact]
    public void Probe_UnknownProvider_ReturnsNull()
    {
        Assert.Null(ConnectionProbe.VersionSql("redis"));
        Assert.Null(ConnectionProbe.UserSql("redis"));
    }

    [Theory]
    [InlineData("postgres", "select current_user")]
    [InlineData("mysql", "select current_user()")]
    [InlineData("sqlserver", "select SUSER_SNAME()")]
    public void Probe_UserSql_KnownProviders(string provider, string expected)
    {
        Assert.Equal(expected, ConnectionProbe.UserSql(provider));
    }
}
