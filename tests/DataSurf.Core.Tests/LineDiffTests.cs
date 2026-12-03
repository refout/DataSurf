using DataSurf.Core.History;
using Xunit;

namespace DataSurf.Core.Tests;

public sealed class LineDiffTests
{
    [Fact]
    public void IdenticalTextIsAllSame()
    {
        var rows = LineDiff.Compare("a\nb\n", "a\nb\n");
        Assert.All(rows, row => Assert.Equal(DiffKind.Same, row.Kind));
        Assert.Equal(3, rows.Count);
    }

    [Fact]
    public void AddedLineIsReported()
    {
        var rows = LineDiff.Compare("a\nb\n", "a\nx\nb\n");
        Assert.Single(rows, row => row.Kind == DiffKind.Added && row.Text == "x");
        Assert.Equal(3, rows.Count(row => row.Kind == DiffKind.Same));
    }

    [Fact]
    public void RemovedLineIsReported()
    {
        var rows = LineDiff.Compare("a\nx\nb\n", "a\nb\n");
        Assert.Single(rows, row => row.Kind == DiffKind.Removed && row.Text == "x");
    }

    [Fact]
    public void DifferentLineEndingsCompareEqual()
    {
        var rows = LineDiff.Compare("a\r\nb\r\n", "a\nb\n");
        Assert.DoesNotContain(rows, row => row.Kind != DiffKind.Same);
    }

    [Fact]
    public void TextFormCarriesSignsAndNumbers()
    {
        var text = LineDiff.ToText(LineDiff.Compare("a\nb\n", "a\nc\n"));
        Assert.Contains("-   2  b", text, StringComparison.Ordinal);
        Assert.Contains("+   2  c", text, StringComparison.Ordinal);
    }
}
