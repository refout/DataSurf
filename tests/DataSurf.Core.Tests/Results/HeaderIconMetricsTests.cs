using DataSurf.Core.Results;

namespace DataSurf.Core.Tests.Results;

/// <summary>
/// 表头排序标记 / 筛选漏斗口径的离线回归：图标方框不得高于列名文字，
/// 未排序占位弱化不透明度、漏斗三档不透明度、级别号间距与字号都按 <see cref="HeaderIconMetrics"/> 常量落位。
/// 字形统一走 FluentIcons，Core 层不保留手绘三角几何常量；图标控件识别由桌面层无头测试覆盖。
/// </summary>
public sealed class HeaderIconMetricsTests
{
    [Fact]
    public void 图标方框不高于列名文字且边界判定成立()
    {
        Assert.True(HeaderIconMetrics.IconBoxSize <= HeaderIconMetrics.HeaderLabelFontSize);
        Assert.True(HeaderIconMetrics.FitsIconBox(HeaderIconMetrics.IconBoxSize, HeaderIconMetrics.IconBoxSize));
        Assert.False(HeaderIconMetrics.FitsIconBox(HeaderIconMetrics.IconBoxSize + 1, HeaderIconMetrics.IconBoxSize));
        Assert.False(HeaderIconMetrics.FitsIconBox(-1, HeaderIconMetrics.IconBoxSize));
    }

    [Fact]
    public void 未排序占位弱化不透明度保持常显低对比区间()
    {
        Assert.InRange(HeaderIconMetrics.IdleOpacity, 0d, 1d);
        Assert.True(HeaderIconMetrics.IdleOpacity < 0.5);
    }

    [Fact]
    public void 漏斗间距与填充透明度口径固定()
    {
        Assert.Equal(6d, HeaderIconMetrics.FunnelLabelGap, 6);
        Assert.Equal(0.5d, HeaderIconMetrics.FunnelIdleOpacity, 6);
        Assert.Equal(0.9d, HeaderIconMetrics.FunnelHoverOpacity, 6);
        Assert.Equal(1.0d, HeaderIconMetrics.FunnelActiveOpacity, 6);
        Assert.Equal(2d, HeaderIconMetrics.FunnelHoverCornerRadius, 6);
    }

    [Fact]
    public void 级别号跟随列名字号且箭头间距固定()
    {
        Assert.Equal(HeaderIconMetrics.HeaderLabelFontSize, HeaderIconMetrics.LevelNumberFontSize, 6);
        Assert.Equal(2d, HeaderIconMetrics.LevelNumberGap, 6);
    }
}
