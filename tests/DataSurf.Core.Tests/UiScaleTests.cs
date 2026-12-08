using DataSurf.Core.Settings;

namespace DataSurf.Core.Tests;

/// <summary>IDE 缩放纯口径：系数换算、夹档边界与三档步进。</summary>
public sealed class UiScaleTests
{
    [Theory]
    [InlineData(100, 1.0)]
    [InlineData(150, 1.5)]
    [InlineData(200, 2.0)]
    public void FactorMapsKnownLevels(int percent, double expected)
    {
        Assert.Equal(expected, UiScale.Factor(percent), 6);
    }

    [Fact]
    public void ApplyMultipliesBaseByFactor()
    {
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
        Assert.Equal(150, UiScale.Increase(100));
        Assert.Equal(200, UiScale.Increase(150));
        Assert.Equal(200, UiScale.Increase(200));
    }

    [Fact]
    public void DecreaseStepsDownAndFloorAtBottom()
    {
        Assert.Equal(150, UiScale.Decrease(200));
        Assert.Equal(100, UiScale.Decrease(150));
        Assert.Equal(100, UiScale.Decrease(100));
    }
}
