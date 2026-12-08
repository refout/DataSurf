using DataSurf.Desktop.Connections.Dialog;

namespace DataSurf.Ui.Tests;

public class ConnectDialogDriverTests
{
    [Theory]
    [InlineData("postgres", "PostgreSQL")]
    [InlineData("mysql", "MySqlConnector")]
    [InlineData("sqlserver", "Microsoft.Data.SqlClient")]
    [InlineData("sqlite", "Microsoft.Data.Sqlite")]
    public void Describe_KnownProvider_UsesDriverCatalog(string provider, string expectedName)
    {
        var description = DriverInfo.Describe(provider);

        Assert.StartsWith(expectedName, description, StringComparison.Ordinal);
        Assert.DoesNotContain("未提供", description, StringComparison.Ordinal);
    }

    [Fact]
    public void Describe_UnknownProvider_FallsBackToLabel_WithoutUnknownMarker()
    {
        var description = DriverInfo.Describe("oracle");

        Assert.Contains("oracle", description, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("未知", description, StringComparison.Ordinal);
        Assert.DoesNotContain("未提供", description, StringComparison.Ordinal);
    }

    [Fact]
    public void DriverName_KnownProvider_MatchesCatalog()
    {
        Assert.Equal("MySqlConnector", DriverInfo.DriverName("mysql"));
    }
}
