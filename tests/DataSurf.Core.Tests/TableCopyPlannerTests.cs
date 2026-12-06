using DataSurf.Abstractions;
using DataSurf.Core.Editing;
using DataSurf.Core.Sql;

namespace DataSurf.Core.Tests;

public sealed class TableCopyPlannerTests
{
    private static ColumnInfo[] SourceColumns() =>
    [
        new("id", "bigint", false, 0, IsPrimaryKey: true),
        new("name", "text", false, 1),
        new("payload", "bytea", false, 2),
    ];

    private static ColumnInfo[] TargetColumns() =>
    [
        new("id", "integer", false, 0, IsPrimaryKey: true),
        new("name", "varchar(64)", false, 1),
    ];

    [Fact]
    public void MapMatchesByNameAndFlagsMissingTargetColumn()
    {
        var mappings = TableCopyPlanner.Map(SourceColumns(), TargetColumns());

        Assert.Equal(3, mappings.Count);
        Assert.Equal(ColumnCompatibility.Compatible, mappings[0].Status);
        Assert.Equal(ColumnCompatibility.Compatible, mappings[1].Status);
        Assert.Equal(ColumnCompatibility.Incompatible, mappings[2].Status);
        Assert.Contains("跳过", mappings[2].Warning);
    }

    [Fact]
    public void PlanInsertsBatchesRowsInGroupsOfFiveHundred()
    {
        var rows = Enumerable.Range(0, 1001)
            .Select(static i => new object?[] { i, "name" + i, new byte[] { 1, 2 } })
            .ToArray();

        var mappings = TableCopyPlanner.Map(SourceColumns(), TargetColumns());
        var batches = TableCopyPlanner.PlanInserts("public", "users", mappings, rows, SqlDialect.Postgres);

        Assert.Equal(3, batches.Count);
        Assert.Equal(500, batches[0].RowCount);
        Assert.Equal(500, batches[1].RowCount);
        Assert.Equal(1, batches[2].RowCount);
    }

    [Fact]
    public void InsertSqlUsesQualifiedTableAndParameters()
    {
        var rows = new object?[][] { [1, "alice"] };
        var mappings = TableCopyPlanner.Map(SourceColumns(), TargetColumns());

        var batches = TableCopyPlanner.PlanInserts("public", "users", mappings, rows, SqlDialect.Postgres);

        var batch = Assert.Single(batches);
        Assert.StartsWith("insert into \"public\".\"users\" (\"id\", \"name\") values", batch.Sql);
        Assert.Equal(1, batch.Parameters[0]);
        Assert.Equal("alice", batch.Parameters[1]);
    }

    [Fact]
    public void NoCompatibleColumnsYieldsNoBatches()
    {
        var source = new[] { new ColumnInfo("blob", "bytea", false, 0) };
        var target = new[] { new ColumnInfo("note", "text", false, 0) };
        var mappings = TableCopyPlanner.Map(source, target);

        var batches = TableCopyPlanner.PlanInserts("public", "t", mappings, [new object?[] { new byte[] { 9 } }], SqlDialect.Postgres);

        Assert.Empty(batches);
    }
}
