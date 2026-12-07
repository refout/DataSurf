using DataSurf.Core.Results;

namespace DataSurf.Core.Tests.Results;

/// <summary>每页行数预设与自定义输入解析：All 走不分页哨兵；非法值一律拒绝且不改当前值。</summary>
public sealed class GridPageSizeTests
{
    [Fact]
    public void PresetsMatchDataGripPageSizeList()
    {
        Assert.Equal(new[] { 1, 4, 10, 100, 500, 1000 }, GridPageSize.Presets);
    }

    [Theory]
    [InlineData("All")]
    [InlineData("all")]
    [InlineData(" ALL ")]
    public void AllParsesToUnpagedSentinel(string raw)
    {
        Assert.True(GridPageSize.TryParse(raw, out var size));
        Assert.Equal(GridPageSize.All, size);
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("4", 4)]
    [InlineData("10", 10)]
    [InlineData("100", 100)]
    [InlineData("500", 500)]
    [InlineData("1000", 1000)]
    [InlineData("250", 250)]
    public void PositiveIntegerParsesAsIs(string raw, int expected)
    {
        Assert.True(GridPageSize.TryParse(raw, out var size));
        Assert.Equal(expected, size);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("1.5")]
    [InlineData("1,000")]
    [InlineData("1000001")]
    public void InvalidInputIsRejected(string? raw)
    {
        Assert.False(GridPageSize.TryParse(raw, out var size));
        Assert.Equal(GridPageSize.All, size);
    }

    [Fact]
    public void IsPresetRecognizesAllAndPresetsButNotCustom()
    {
        Assert.True(GridPageSize.IsPreset(GridPageSize.All));
        Assert.True(GridPageSize.IsPreset(500));
        Assert.False(GridPageSize.IsPreset(250));
    }
}
