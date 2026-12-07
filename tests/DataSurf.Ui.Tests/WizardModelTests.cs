using DataSurf.Abstractions;
using DataSurf.Desktop.Connections.Wizard;

namespace DataSurf.Ui.Tests;

public class WizardModelTests
{
    private static ProviderDescriptor Provider(string id, string displayName) =>
        new(id, displayName, Capabilities.None);

    [Fact]
    public void OrderProviders_PutsCommonDriversFirst()
    {
        var providers = new[]
        {
            Provider("redis", "Redis"),
            Provider("mysql", "MySQL"),
            Provider("postgres", "PostgreSQL"),
            Provider("sqlserver", "SQL Server"),
            Provider("sqlite", "SQLite"),
        };

        var ordered = NewDataSourceWizardModel.OrderProviders(providers);

        Assert.Equal(["postgres", "mysql", "sqlserver", "sqlite", "redis"], ordered.Select(static p => p.Id));
    }

    [Fact]
    public void ValidateName_AcceptsFreshName()
    {
        var message = NewDataSourceWizardModel.ValidateName("crm-prod", ["warehouse"]);

        Assert.Null(message);
    }

    [Fact]
    public void ValidateName_RejectsEmptyName()
    {
        var message = NewDataSourceWizardModel.ValidateName("   ", ["warehouse"]);

        Assert.Equal("给数据源起个名字", message);
    }

    [Fact]
    public void ValidateName_RejectsDuplicateCaseInsensitive()
    {
        var message = NewDataSourceWizardModel.ValidateName("WareHouse", ["warehouse"]);

        Assert.Contains("已有同名连接", message);
    }

    [Theory]
    [InlineData("sqlite", false)]
    [InlineData("postgres", true)]
    [InlineData("mysql", true)]
    [InlineData("sqlserver", true)]
    [InlineData("redis", true)]
    public void RequiresHost_SqliteUsesFileOnly(string providerId, bool expected)
    {
        Assert.Equal(expected, NewDataSourceWizardModel.RequiresHost(providerId));
    }
}
