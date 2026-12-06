using DataSurf.Abstractions;
using DataSurf.Core.Results;

namespace DataSurf.Core.Tests;

public sealed class TransposeMatrixTests
{
    private static ColumnInfo[] Columns() =>
    [
        new("id", "bigint", false, 0),
        new("name", "text", false, 1),
    ];

    [Fact]
    public void HeadersKeepLabelColumnAndOnePerRow()
    {
        var headers = TransposeMatrix.Headers(Columns(), 3);

        Assert.Equal(["column", "row 1", "row 2", "row 3"], headers);
    }

    [Fact]
    public void TransposeSwapsRowsAndColumnsWithLabelFirst()
    {
        var rows = new object?[][]
        {
            [1, "alice"],
            [2, "bob"],
        };

        var matrix = TransposeMatrix.Transpose(Columns(), rows);

        Assert.Equal(2, matrix.Count);
        Assert.Equal(["id", 1, 2], matrix[0]);
        Assert.Equal(["name", "alice", "bob"], matrix[1]);
    }

    [Fact]
    public void EmptyResultYieldsEmptyMatrix()
    {
        var matrix = TransposeMatrix.Transpose(Columns(), Array.Empty<object?[]>());

        Assert.Empty(matrix);
    }

    [Fact]
    public void ShapeReportsTransposedDimensions()
    {
        var (rows, columns) = TransposeMatrix.Shape(Columns(), 4);

        Assert.Equal(2, rows);
        Assert.Equal(5, columns);
    }
}
