using DataSurf.Core.Results;

namespace DataSurf.Core.Tests.Results;

/// <summary>WCAG 对比度口径：黑底白字取最大比，同色取 1:1，正文配色在两套主题下都要 ≥ 4.5。</summary>
public sealed class ContrastTests
{
    [Fact]
    public void BlackOnWhiteIsMaximumRatio()
    {
        var ratio = Contrast.Ratio(0, 0, 0, 255, 255, 255);

        Assert.InRange(ratio, 20.5, 21.0);
    }

    [Fact]
    public void SameColorIsOneToOne()
    {
        var ratio = Contrast.Ratio(100, 100, 100, 100, 100, 100);

        Assert.Equal(1.0, ratio, 3);
    }

    [Fact]
    public void WhiteOnDarkBackgroundMeetsBodyTextThreshold()
    {
        var ratio = Contrast.Ratio(197, 200, 206, 25, 26, 28);

        Assert.True(ratio >= 4.5, "正文对深色背景对比度 " + ratio.ToString("0.00"));
    }
}
