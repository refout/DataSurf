using DataSurf.Core.Results;

namespace DataSurf.Core.Tests;

public sealed class TextDifferenceTests
{
    [Fact]
    public void IdenticalTextHasNoDifference()
    {
        var diff = TextDifference.Compare("a\nb", "a\r\nb");

        Assert.True(diff.Same);
        Assert.Equal(-1, diff.FirstDifference);
        Assert.Equal(0, diff.DifferentCharacters);
        Assert.Equal(2, diff.LeftLines);
    }

    [Fact]
    public void ReportsFirstDifferenceAndCount()
    {
        var diff = TextDifference.Compare("select 1", "select 2");

        Assert.False(diff.Same);
        Assert.Equal(7, diff.FirstDifference);
        Assert.Equal(1, diff.DifferentCharacters);
    }

    [Fact]
    public void LengthDifferenceCountsAsDifferent()
    {
        var diff = TextDifference.Compare("abc", "abcdef");

        Assert.False(diff.Same);
        Assert.Equal(3, diff.FirstDifference);
        Assert.Equal(3, diff.DifferentCharacters);
    }
}
