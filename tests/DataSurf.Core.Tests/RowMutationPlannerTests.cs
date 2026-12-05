using DataSurf.Abstractions;
using DataSurf.Core.Editing;
using Xunit;

namespace DataSurf.Core.Tests;

public sealed class RowMutationPlannerTests
{
    private static ColumnInfo[] Columns() =>
    [
        new("id", "bigint", false, 0, IsPrimaryKey: true, IsIdentity: true),
        new("name", "text", false, 1),
        new("status", "text", true, 2),
    ];

    [Fact]
    public void InsertUsesEverySuppliedColumnAndCoercesValues()
    {
        var planned = InsertPlanner.Plan(
            "public",
            "users",
            Columns(),
            [new CellChange("name", "alice"), new CellChange("status", null)]);

        Assert.Equal("insert into \"public\".\"users\" (\"name\", \"status\") values (@p1, @p2)", planned.Sql);
        Assert.Equal("alice", planned.Parameters[0]);
        Assert.Null(planned.Parameters[1]);
    }

    [Fact]
    public void InsertWithoutValuesFallsBackToDefaults()
    {
        var planned = InsertPlanner.Plan("public", "users", Columns(), []);
        Assert.Equal("insert into \"public\".\"users\" default values", planned.Sql);
        Assert.Empty(planned.Parameters);
    }

    [Fact]
    public void InsertRejectsUnknownColumns()
    {
        Assert.Throws<ProviderException>(() => InsertPlanner.Plan(
            "public",
            "users",
            Columns(),
            [new CellChange("nope", "x")]));
    }

    [Fact]
    public void DeleteUsesFullPrimaryKey()
    {
        var planned = DeletePlanner.Plan(
            "public",
            "users",
            Columns(),
            new Dictionary<string, object?> { ["id"] = "7" });

        Assert.Equal("delete from \"public\".\"users\" where \"id\" = @p1", planned.Sql);
        Assert.Equal(7L, planned.Parameters[0]);
    }

    [Fact]
    public void DeleteRejectsTablesWithoutPrimaryKey()
    {
        ColumnInfo[] columns = [new("name", "text", true, 0)];
        var error = Assert.Throws<ProviderException>(() => DeletePlanner.Plan(
            "public",
            "logs",
            columns,
            new Dictionary<string, object?> { ["name"] = "x" }));
        Assert.Contains("没有主键", error.Message, StringComparison.Ordinal);
    }
}
