using DataSurf.Abstractions;
using DataSurf.Core.Results;

namespace DataSurf.Core.Tests;

public sealed class ResultSetDiffTests
{
    private static QueryResult Build(IReadOnlyList<string> names, params object?[][] rows) =>
        new(
            names.Select((name, index) => new ColumnInfo(name, "text", true, index)).ToArray(),
            rows,
            rows.Length,
            TimeSpan.Zero,
            null);

    [Fact]
    public void KeyedComparisonClassifiesRows()
    {
        var left = Build(
            new[] { "id", "name" },
            new object?[] { 1L, "a" },
            new object?[] { 2L, "b" },
            new object?[] { 3L, "c" });
        var right = Build(
            new[] { "id", "name" },
            new object?[] { 1L, "a2" },
            new object?[] { 3L, "c" },
            new object?[] { 4L, "d" });

        var diff = ResultSetDiff.Compare(left, right, new[] { "id" });

        Assert.Single(diff.Rows, row => row.Kind == DiffKind.Changed);
        Assert.Single(diff.Rows, row => row.Kind == DiffKind.LeftOnly);
        Assert.Single(diff.Rows, row => row.Kind == DiffKind.RightOnly);
        Assert.Contains(diff.Rows, row => row.Cells.Any(cell => cell.Column == "name"));
    }

    [Fact]
    public void WithoutKeysUsesFullRowCounts()
    {
        var left = Build(new[] { "v" }, new object?[] { "x" }, new object?[] { "x" }, new object?[] { "y" });
        var right = Build(new[] { "v" }, new object?[] { "x" }, new object?[] { "z" });

        var diff = ResultSetDiff.Compare(left, right);

        Assert.Equal(2, diff.Rows.Count(row => row.Kind == DiffKind.LeftOnly));
        Assert.Single(diff.Rows, row => row.Kind == DiffKind.RightOnly);
        Assert.Contains("全列", diff.Strategy, StringComparison.Ordinal);
    }

    [Fact]
    public void MismatchedColumnsFallBackToIntersection()
    {
        var left = Build(new[] { "id", "a" }, new object?[] { 1L, "x" });
        var right = Build(new[] { "id", "b" }, new object?[] { 2L, "y" });

        var diff = ResultSetDiff.Compare(left, right, new[] { "id" });

        Assert.Contains("列结构不一致", diff.Strategy, StringComparison.Ordinal);
        Assert.Single(diff.Columns);
        Assert.Equal("id", diff.Columns[0]);
    }

    [Fact]
    public void CsvCarriesKindColumn()
    {
        var left = Build(new[] { "v" }, new object?[] { "x" });
        var right = Build(new[] { "v" }, new object?[] { "y" });
        var csv = ResultSetDiff.ToCsv(ResultSetDiff.Compare(left, right));

        Assert.StartsWith("差异类型", csv, StringComparison.Ordinal);
        Assert.Contains("仅左有", csv, StringComparison.Ordinal);
        Assert.Contains("仅右有", csv, StringComparison.Ordinal);
    }
}
