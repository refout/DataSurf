using DataSurf.Core.Connections;

namespace DataSurf.Core.Tests;

public sealed class DemoDatabaseDefinitionTests
{
    [Fact]
    public void TablesDefineColumnsAndRows()
    {
        Assert.True(DemoDatabaseDefinition.Tables.Count >= 4);
        foreach (var table in DemoDatabaseDefinition.Tables)
        {
            Assert.NotEmpty(table.Columns);
            Assert.NotEmpty(table.Rows);
            Assert.Equal(table.Columns.Count, table.Rows[0].Length);
        }
    }

    [Fact]
    public void InsertStatementsMatchRowCount()
    {
        foreach (var table in DemoDatabaseDefinition.Tables)
        {
            var statements = DemoDatabaseDefinition.InsertStatements(table);
            Assert.Equal(table.Rows.Count, statements.Count);
            Assert.All(statements, sql => Assert.Contains("insert into", sql, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void ResolvePathIsUnderDemoFolder()
    {
        var path = DemoDatabaseDefinition.ResolveDatabasePath();
        Assert.Contains("demo", path, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith(DemoDatabaseDefinition.DemoFileName, path, StringComparison.Ordinal);
    }
}
