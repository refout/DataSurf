using DataSurf.Abstractions;
using DataSurf.Core.Sql;

namespace DataSurf.Core.Tests;

public sealed class CopyAsSqlManyTests
{
    private static QueryResult Sample() => new(
        new[]
        {
            new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true),
            new ColumnInfo("name", "text", true, 1),
            new ColumnInfo("blob", "bytea", true, 2),
        },
        new List<object?[]>
        {
            new object?[] { 1L, "a'b", new byte[] { 0xDE, 0xAD } },
            new object?[] { 2L, null, null },
        },
        2,
        TimeSpan.Zero,
        null);

    [Fact]
    public void InsertManyQuotesAndEscapes()
    {
        var statements = CopyAsSql.InsertMany(null, "t", Sample(), new[] { 0, 1 }, null);
        Assert.Equal(2, statements.Count);
        Assert.Contains("'a''b'", statements[0], StringComparison.Ordinal);
        Assert.Contains("values (2, NULL, NULL)", statements[1], StringComparison.Ordinal);
        Assert.Contains("::bytea", statements[0], StringComparison.Ordinal);
    }

    [Fact]
    public void SqliteUsesHexBlob()
    {
        var statements = CopyAsSql.InsertMany(null, "t", Sample(), new[] { 0 }, new[] { 2 }, SqlDialect.Sqlite);
        Assert.Contains("X'DEAD'", statements[0], StringComparison.Ordinal);
    }

    [Fact]
    public void UpdateRequiresKey()
    {
        Assert.Null(CopyAsSql.UpdateMany(null, "t", Sample(), new[] { 0 }, Array.Empty<string>()));

        var statements = CopyAsSql.UpdateMany(null, "t", Sample(), new[] { 0 }, new[] { "id" });
        Assert.NotNull(statements);
        Assert.Contains("where \"id\" = 1", statements![0], StringComparison.Ordinal);
        Assert.DoesNotContain("set \"id\"", statements[0], StringComparison.Ordinal);
    }

    [Fact]
    public void DeleteRequiresKey()
    {
        Assert.Null(CopyAsSql.DeleteMany(null, "t", Sample(), new[] { 0 }, Array.Empty<string>()));
    }

    [Fact]
    public void DeleteUsesPrimaryKeyInWhere()
    {
        var statements = CopyAsSql.DeleteMany(null, "t", Sample(), new[] { 0, 1 }, new[] { "id" });
        Assert.NotNull(statements);
        Assert.Equal(2, statements!.Count);
        Assert.Equal("delete from \"t\" where \"id\" = 1;", statements[0]);
        Assert.Contains("where \"id\" = 2", statements[1], StringComparison.Ordinal);
    }

    [Fact]
    public void SelectedColumnsOnly()
    {
        var statements = CopyAsSql.InsertMany(null, "t", Sample(), new[] { 0 }, new[] { 1 });
        Assert.Contains("(\"name\")", statements[0], StringComparison.Ordinal);
    }
}


