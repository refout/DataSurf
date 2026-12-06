using DataSurf.Abstractions;
using DataSurf.Core.Connections;

namespace DataSurf.Core.Tests;

public class DataSourceBlueprintParserTests
{
    [Fact]
    public void FromUrl_ParsesPostgresJdbcAuthorityAndDatabase()
    {
        var ok = DataSourceBlueprintParser.TryFromUrl(
            "jdbc:postgresql://dbuser:secret@10.0.0.10:54321/datasurf_probe?ssl=disable",
            out var blueprint);

        Assert.True(ok);
        Assert.Equal("postgres", blueprint.ProviderId);
        Assert.Equal("10.0.0.10", blueprint.Host);
        Assert.Equal(54321, blueprint.Port);
        Assert.Equal("datasurf_probe", blueprint.Database);
        Assert.Equal("dbuser", blueprint.Username);
        Assert.Contains("Host=10.0.0.10", blueprint.ConnectionString);
        Assert.Contains("Port=54321", blueprint.ConnectionString);
        Assert.Contains("Username=dbuser", blueprint.ConnectionString);
        Assert.Contains("Database=datasurf_probe", blueprint.ConnectionString);
    }

    [Fact]
    public void FromUrl_ParsesMysqlJdbc()
    {
        var ok = DataSourceBlueprintParser.TryFromUrl(
            "jdbc:mysql://root@10.0.0.10:33306/datasurf_probe",
            out var blueprint);

        Assert.True(ok);
        Assert.Equal("mysql", blueprint.ProviderId);
        Assert.Equal("10.0.0.10", blueprint.Host);
        Assert.Equal(33306, blueprint.Port);
        Assert.Equal("datasurf_probe", blueprint.Database);
        Assert.Contains("Server=10.0.0.10", blueprint.ConnectionString);
        Assert.Contains("User ID=root", blueprint.ConnectionString);
    }

    [Fact]
    public void FromUrl_ParsesSqliteJdbcPath()
    {
        var ok = DataSourceBlueprintParser.TryFromUrl("jdbc:sqlite:D:/data/app.db", out var blueprint);

        Assert.True(ok);
        Assert.Equal("sqlite", blueprint.ProviderId);
        Assert.Equal("Data Source=D:/data/app.db", blueprint.ConnectionString);
    }

    [Fact]
    public void FromPath_TreatsSqliteExtensionsAsFileDataSource()
    {
        var ok = DataSourceBlueprintParser.TryFromPath(@"C:\data\app.sqlite", out var blueprint);

        Assert.True(ok);
        Assert.Equal("sqlite", blueprint.ProviderId);
        Assert.Equal("Data Source=C:\\data\\app.sqlite", blueprint.ConnectionString);
        Assert.Equal("app", blueprint.Name);
    }

    [Theory]
    [InlineData("crm", new[] { "crm" }, "crm 2")]
    [InlineData("crm", new[] { "crm", "crm 2" }, "crm 3")]
    [InlineData("warehouse", new string[0], "warehouse")]
    public void UniqueName_AppendsSuffixOnDuplicate(string baseName, string[] existing, string expected)
    {
        Assert.Equal(expected, DataSourceBlueprintParser.UniqueName(baseName, existing));
    }

    [Fact]
    public void ExtractFromSql_FindsUrlInComment()
    {
        var sql = "-- 探测库 jdbc:postgresql://10.0.0.10:54321/datasurf_probe\nselect 1";

        var drafts = DataSourceBlueprintParser.ExtractFromSql(sql);

        Assert.Single(drafts);
        Assert.Equal("postgres", drafts[0].ProviderId);
        Assert.Equal("datasurf_probe", drafts[0].Database);
    }

    [Fact]
    public void FromSelection_ParsesHostAndDatabaseTokens()
    {
        var ok = DataSourceBlueprintParser.TryFromSelection(
            "host=10.0.0.10 database=datasurf_probe",
            null,
            out var blueprint);

        Assert.True(ok);
        Assert.Equal("10.0.0.10", blueprint.Host);
        Assert.Equal("datasurf_probe", blueprint.Database);
    }

    [Fact]
    public void FromSelection_FallsBackToContextConnection()
    {
        var context = new SavedConnection("c1", "库存库", "postgres", "Host=10.0.0.10;Database=warehouse");

        var ok = DataSourceBlueprintParser.TryFromSelection(string.Empty, context, out var blueprint);

        Assert.True(ok);
        Assert.Equal("postgres", blueprint.ProviderId);
        Assert.Equal("库存库 副本", blueprint.Name);
        Assert.Equal("warehouse", blueprint.Database);
    }
}
