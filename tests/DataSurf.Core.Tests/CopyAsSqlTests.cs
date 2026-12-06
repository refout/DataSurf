using System.Globalization;
using DataSurf.Abstractions;
using DataSurf.Core.Sql;

namespace DataSurf.Core.Tests;

public class CopyAsSqlTests
{
    private static QueryResult Result(params object?[] values) =>
        new(
            new[]
            {
                new ColumnInfo("id", "bigint", false, 1, IsPrimaryKey: true),
                new ColumnInfo("name", "text", true, 2),
                new ColumnInfo("is_active", "boolean", false, 3),
            },
            new[] { values },
            0,
            TimeSpan.Zero,
            null);

    [Fact]
    public void Insert_QuotesIdentifiersAndLiterals()
    {
        var sql = CopyAsSql.Insert("public", "users", Result(1L, "alice", true), 0);
        Assert.Equal(
            "insert into \"public\".\"users\" (\"id\", \"name\", \"is_active\") values (1, 'alice', true);",
            sql);
    }

    [Fact]
    public void Insert_WritesNullAndEscapedQuote()
    {
        var sql = CopyAsSql.Insert(null, "t", Result(2L, "o'brien", false), 0);
        Assert.Contains("'o''brien'", sql);
        Assert.StartsWith("insert into \"t\" ", sql);
    }

    [Fact]
    public void Update_PutsKeyColumnsIntoWhere()
    {
        var sql = CopyAsSql.Update("public", "users", Result(7L, "bob", false), 0, new[] { "id" });
        Assert.Equal(
            "update \"public\".\"users\" set \"name\" = 'bob', \"is_active\" = false where \"id\" = 7;",
            sql);
    }

    [Fact]
    public void Update_WithoutKeyColumnsHasNoWhere()
    {
        var sql = CopyAsSql.Update(null, "t", Result(1L, "a", true), 0, Array.Empty<string>());
        Assert.DoesNotContain("where", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Literal_UsesInvariantNumbers()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            Assert.Equal("1.5", CopyAsSql.Literal(1.5d));
            Assert.Equal("1234.56", CopyAsSql.Literal(1234.56m));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Literal_FormatsTimeAndBytes()
    {
        Assert.Equal(
            "'2026-12-03 04:25:36.000000'::timestamp",
            CopyAsSql.Literal(new DateTime(2026, 12, 3, 4, 25, 36, DateTimeKind.Unspecified)));
        Assert.Equal("'\\x00ff'::bytea", CopyAsSql.Literal(new byte[] { 0x00, 0xff }));
        Assert.Equal("NULL", CopyAsSql.Literal(null));
    }

    [Fact]
    public void Row_OutOfRangeThrows()
    {
        var result = Result(1L, "a", true);
        Assert.Throws<ArgumentOutOfRangeException>(() => CopyAsSql.Insert(null, "t", result, 3));
    }
}
