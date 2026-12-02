using DataSurf.Grid;

namespace DataSurf.Ui.Tests;

public sealed class GridViewportTests
{
    [Fact]
    public void ComputesVisibleRange()
    {
        var (first, last) = GridViewport.Compute(totalRows: 100_000, viewportHeight: 400, rowHeight: 20, verticalOffset: 2000);

        Assert.Equal(100, first);
        Assert.Equal(121, last);
    }

    [Fact]
    public void ClampsAtEnd()
    {
        var (first, last) = GridViewport.Compute(totalRows: 10, viewportHeight: 400, rowHeight: 20, verticalOffset: 0);

        Assert.Equal(0, first);
        Assert.Equal(9, last);
    }

    [Fact]
    public void EmptyResultYieldsEmptyRange()
    {
        var (first, last) = GridViewport.Compute(totalRows: 0, viewportHeight: 400, rowHeight: 20, verticalOffset: 0);

        Assert.Equal(0, first);
        Assert.Equal(-1, last);
    }
}
