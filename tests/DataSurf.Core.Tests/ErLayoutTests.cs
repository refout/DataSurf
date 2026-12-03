using DataSurf.Abstractions;
using DataSurf.Core.Diagram;
using Xunit;

namespace DataSurf.Core.Tests;

public sealed class ErLayoutTests
{
    private static ColumnInfo Column(string name, bool pk = false) => new(name, "text", true, 0, pk);

    private static ErLayout.TableSource Table(string name, IReadOnlyList<ColumnInfo> columns, params ForeignKeyInfo[] keys) =>
        new("public", name, columns, keys);

    [Fact]
    public void TablesArePlacedOnGridWithoutOverlap()
    {
        var tables = new[]
        {
            Table("users", new[] { Column("id", true), Column("name") }),
            Table("orders", new[] { Column("id", true), Column("user_id") }),
        };

        var diagram = ErLayout.Build(tables, showColumns: true);

        Assert.Equal(2, diagram.Tables.Count);
        Assert.True(diagram.Tables[0].X < diagram.Tables[1].X);
        Assert.Equal(diagram.Tables[0].Y, diagram.Tables[1].Y);
        Assert.True(diagram.Width > diagram.Tables[1].X);
    }

    [Fact]
    public void TableHeightFollowsVisibleColumns()
    {
        var columns = Enumerable.Range(0, 20).Select(i => Column("c" + i)).ToArray();
        var diagram = ErLayout.Build(new[] { Table("wide", columns) }, showColumns: true);
        var table = diagram.Tables[0];

        var expected = ErLayout.HeaderHeight + ErLayout.MaxVisibleColumns * ErLayout.RowHeight + ErLayout.RowHeight;
        Assert.Equal(expected, table.Height);
    }

    [Fact]
    public void HiddenColumnsShrinkTable()
    {
        var diagram = ErLayout.Build(new[] { Table("t", new[] { Column("a"), Column("b") }) }, showColumns: false);
        Assert.Equal(ErLayout.HeaderHeight, diagram.Tables[0].Height);
    }

    [Fact]
    public void ForeignKeysBecomeEdgesOnlyWhenTargetIsPresent()
    {
        var users = Table("users", new[] { Column("id", true) });
        var orders = Table(
            "orders",
            new[] { Column("id", true), Column("user_id") },
            new ForeignKeyInfo("fk_orders_user", "user_id", "public", "users", "id"));
        var audit = Table(
            "audit",
            new[] { Column("id", true), Column("actor") },
            new ForeignKeyInfo("fk_audit_actor", "actor", "public", "staff", "id"));

        var diagram = ErLayout.Build(new[] { users, orders, audit }, showColumns: true);

        var edge = Assert.Single(diagram.Edges);
        Assert.Equal("orders", edge.FromTable);
        Assert.Equal("users", edge.ToTable);
        Assert.Equal("user_id", edge.FromColumn);
        Assert.Equal("id", edge.ToColumn);
    }

    [Fact]
    public void EmptySchemaStillHasCanvas()
    {
        var diagram = ErLayout.Build(Array.Empty<ErLayout.TableSource>(), showColumns: true);
        Assert.Empty(diagram.Tables);
        Assert.True(diagram.Width > 0);
        Assert.True(diagram.Height > 0);
    }
}
