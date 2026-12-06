using DataSurf.Abstractions;
using DataSurf.Core.Sql;

namespace DataSurf.Core.Tests;

public class CopyAsSqlDialectTests
{
    private static QueryResult Sample() => new(
        new[]
        {
            new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true),
            new ColumnInfo("name", "text", true, 1),
            new ColumnInfo("flag", "bit", false, 2),
        },
        new List<object?[]> { new object?[] { 1L, "a'b", true } },
        1,
        TimeSpan.Zero,
        null);

    [Fact]
    public void MySqlQuotesIdentifiersWithBackticks()
    {
        var sql = CopyAsSql.InsertMany(null, "users", Sample(), new[] { 0 }, null, SqlDialect.MySql)[0];
        Assert.Contains("`users`", sql);
        Assert.Contains("`id`", sql);
    }

    [Fact]
    public void SqlServerQuotesIdentifiersWithBrackets()
    {
        var sql = CopyAsSql.InsertMany(null, "users", Sample(), new[] { 0 }, null, SqlDialect.SqlServer)[0];
        Assert.Contains("[users]", sql);
        Assert.Contains("[id]", sql);
    }

    [Fact]
    public void SqlServerBoolIsOneZero()
    {
        var sql = CopyAsSql.InsertMany(null, "t", Sample(), new[] { 0 }, null, SqlDialect.SqlServer)[0];
        Assert.Contains(", 1)", sql);
    }

    [Fact]
    public void MySqlBlobUsesHexLiteral()
    {
        var result = new QueryResult(
            new[] { new ColumnInfo("img", "bytea", true, 0) },
            new List<object?[]> { new object?[] { new byte[] { 0xDE, 0xAD } } },
            1,
            TimeSpan.Zero,
            null);
        var sql = CopyAsSql.InsertMany(null, "t", result, new[] { 0 }, null, SqlDialect.MySql)[0];
        Assert.Contains("X'DEAD'", sql);
    }

    [Fact]
    public void PostgresBlobUsesHexEscapeLiteral()
    {
        var result = new QueryResult(
            new[] { new ColumnInfo("img", "bytea", true, 0) },
            new List<object?[]> { new object?[] { new byte[] { 0xDE, 0xAD } } },
            1,
            TimeSpan.Zero,
            null);
        var sql = CopyAsSql.InsertMany(null, "t", result, new[] { 0 }, null, SqlDialect.Postgres)[0];
        Assert.Contains("\\xdead", sql);
    }

    [Fact]
    public void SqlServerBlobUses0xPrefix()
    {
        var result = new QueryResult(
            new[] { new ColumnInfo("img", "bytea", true, 0) },
            new List<object?[]> { new object?[] { new byte[] { 0xDE, 0xAD } } },
            1,
            TimeSpan.Zero,
            null);
        var sql = CopyAsSql.InsertMany(null, "t", result, new[] { 0 }, null, SqlDialect.SqlServer)[0];
        Assert.Contains("0xDEAD", sql);
    }

    [Fact]
    public void FromProviderIdMapsKnownProviders()
    {
        Assert.Equal(SqlDialect.MySql, CopyAsSql.FromProviderId("mysql"));
        Assert.Equal(SqlDialect.SqlServer, CopyAsSql.FromProviderId("mssql"));
        Assert.Equal(SqlDialect.Sqlite, CopyAsSql.FromProviderId("sqlite"));
        Assert.Equal(SqlDialect.Postgres, CopyAsSql.FromProviderId("bogus"));
    }
}
