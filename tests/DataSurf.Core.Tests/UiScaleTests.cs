using DataSurf.Core.Settings;

namespace DataSurf.Core.Tests;

/// <summary>IDE 缩放纯口径：系数换算、夹档边界与四档步进。</summary>
public sealed class UiScaleTests
{
    [Theory]
    [InlineData(100, 1.0)]
    [InlineData(125, 1.25)]
    [InlineData(150, 1.5)]
    [InlineData(200, 2.0)]
    public void FactorMapsKnownLevels(int percent, double expected)
    {
        Assert.Equal(expected, UiScale.Factor(percent), 6);
    }

    [Fact]
    public void ApplyMultipliesBaseByFactor()
    {
        Assert.Equal(35, UiScale.Apply(28, 125), 6);
        Assert.Equal(42, UiScale.Apply(28, 150), 6);
        Assert.Equal(52, UiScale.Apply(26, 200), 6);
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(-40, 100)]
    [InlineData(250, 200)]
    [InlineData(150, 150)]
    public void ClampFallsIntoRange(int input, int expected)
    {
        Assert.Equal(expected, UiScale.Clamp(input));
    }

    [Fact]
    public void IncreaseStepsUpAndCapsAtTop()
    {
        Assert.Equal(125, UiScale.Increase(100));
        Assert.Equal(150, UiScale.Increase(125));
        Assert.Equal(200, UiScale.Increase(150));
        Assert.Equal(200, UiScale.Increase(200));
    }

    [Fact]
    public void DecreaseStepsDownAndFloorAtBottom()
    {
        Assert.Equal(150, UiScale.Decrease(200));
        Assert.Equal(125, UiScale.Decrease(150));
        Assert.Equal(100, UiScale.Decrease(125));
        Assert.Equal(100, UiScale.Decrease(100));
    }

    [Fact]
    public void IncreaseFromNonLevelSnapsToNearestThenStepsUp()
    {
        // 非档位值先就近吸附，再走一格：120 贴近 125，上调后落到 150。
        Assert.Equal(150, UiScale.Increase(120));
    }

    [Fact]
    public void DecreaseFromNonLevelSnapsToNearestThenStepsDown()
    {
        // 非档位值先就近吸附，再走一格：130 贴近 125，下调后落到 100。
        Assert.Equal(100, UiScale.Decrease(130));
    }
}
