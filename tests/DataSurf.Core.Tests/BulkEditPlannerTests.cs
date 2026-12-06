using DataSurf.Core.Editing;

namespace DataSurf.Core.Tests;

public sealed class BulkEditPlannerTests
{
    private static object?[][] Rows() =>
    [
        [10, "a"],
        [20, "b"],
        [30, "c"],
    ];

    [Fact]
    public void SetNullWritesNullToEverySelectedRow()
    {
        var changes = BulkEditPlanner.Plan(Rows(), 1, BulkEditMode.SetNull);

        Assert.Equal(3, changes.Count);
        Assert.All(changes, static change => Assert.Null(change.Value));
        Assert.Equal([0, 1, 2], changes.Select(static change => change.RowIndex));
    }

    [Fact]
    public void SetValueWritesSameValueToEveryRow()
    {
        var changes = BulkEditPlanner.Plan(Rows(), 1, BulkEditMode.SetValue, "pending");

        Assert.Equal(3, changes.Count);
        Assert.All(changes, static change => Assert.Equal("pending", change.Value));
    }

    [Fact]
    public void IncrementFillStepsFromFirstValue()
    {
        var changes = BulkEditPlanner.Plan(Rows(), 0, BulkEditMode.IncrementFill, 5m);

        Assert.Equal([10m, 15m, 20m], changes.Select(static change => (decimal)change.Value!));
    }

    [Fact]
    public void CopyToColumnTakesSourceColumnValue()
    {
        var changes = BulkEditPlanner.Plan(Rows(), 1, BulkEditMode.CopyToColumn, 0);

        Assert.Equal([10, 20, 30], changes.Select(static change => change.Value));
    }

    [Fact]
    public void InvalidTargetColumnYieldsNoChanges()
    {
        var changes = BulkEditPlanner.Plan(Rows(), -1, BulkEditMode.SetNull);

        Assert.Empty(changes);
    }
}
