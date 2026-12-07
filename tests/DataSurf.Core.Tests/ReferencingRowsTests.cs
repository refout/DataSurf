using DataSurf.Abstractions;
using DataSurf.Core.Schema.Dependency;

namespace DataSurf.Core.Tests;

public sealed class ReferencingRowsTests
{
    private static QueryResult Rows(params object?[][] rows) =>
        new(
            new[]
            {
                new ColumnInfo("conname", "name", false, 0),
                new ColumnInfo("nspname", "name", false, 1),
                new ColumnInfo("relname", "name", false, 2),
                new ColumnInfo("attname", "name", false, 3),
                new ColumnInfo("refattname", "name", false, 4),
                new ColumnInfo("ord", "int4", false, 5),
            },
            rows,
            0,
            TimeSpan.Zero,
            null);

    [Fact]
    public void GroupsCompositeForeignKeyInColumnOrder()
    {
        var keys = ReferencingRows.Parse(Rows(
            new object?[] { "fk_a", "public", "order_items", "order_id", "id", 1 },
            new object?[] { "fk_a", "public", "order_items", "line_no", "code", 2 },
            new object?[] { "fk_b", "public", "orders", "user_id", "id", 1 }));

        Assert.Equal(2, keys.Count);
        Assert.Equal("order_items", keys[0].Table);
        Assert.Equal(new[] { "order_id", "line_no" }, keys[0].Columns);
        Assert.Equal(new[] { "id", "code" }, keys[0].ReferencedColumns);
    }

    [Fact]
    public void BuildsSelectWithQuotedColumnsAndLiterals()
    {
        var key = new ReferencingForeignKey(
            "fk_orders_user",
            "public",
            "orders",
            new[] { "user_id", "tenant" },
            new[] { "id", "tenant" });

        var sql = ReferencingRows.SelectFor(key, new Dictionary<string, object?>
        {
            ["id"] = 7,
            ["tenant"] = "a'b",
        });

        Assert.NotNull(sql);
        Assert.Contains("\"public\".\"orders\"", sql, StringComparison.Ordinal);
        Assert.Contains("\"user_id\" = 7", sql, StringComparison.Ordinal);
        Assert.Contains("\"tenant\" = 'a''b'", sql, StringComparison.Ordinal);
        Assert.Contains("limit 200;", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void ReturnsNullWhenParentValueMissing()
    {
        var key = new ReferencingForeignKey(
            "fk_orders_user",
            "public",
            "orders",
            new[] { "user_id" },
            new[] { "id" });

        Assert.Null(ReferencingRows.SelectFor(key, new Dictionary<string, object?>()));
    }

    [Fact]
    public void CatalogSqlQuotesSchemaAndTable()
    {
        var sql = ReferencingRows.SqlFor("my schema", "a'b");

        Assert.Contains("fn.nspname = 'my schema'", sql, StringComparison.Ordinal);
        Assert.Contains("fc.relname = 'a''b'", sql, StringComparison.Ordinal);
        Assert.Contains("pg_constraint", sql, StringComparison.Ordinal);
    }
}
