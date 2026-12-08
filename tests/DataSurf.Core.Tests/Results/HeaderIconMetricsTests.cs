using DataSurf.Core.Results;

namespace DataSurf.Core.Tests.Results;

/// <summary>
/// 表头排序标记 / 筛选漏斗几何口径的离线回归：图标方框不得高于列名文字，
/// 未排序双三角、漏斗描边 / 竖柄、级别号间距与字号都按 <see cref="HeaderIconMetrics"/> 常量落位。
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
    public void 未排序双三角尺寸间距与居中布局落在方框内()
    {
        Assert.Equal(5d, HeaderIconMetrics.IdleTriangleWidth, 6);
        Assert.Equal(4.5d, HeaderIconMetrics.IdleTriangleHeight, 6);
        Assert.Equal(1d, HeaderIconMetrics.IdleTriangleGap, 6);

        var (up, down) = HeaderIconMetrics.IdleTriangleLayout();

        Assert.Equal(HeaderIconMetrics.IdleTriangleWidth, up.Width, 6);
        Assert.Equal(HeaderIconMetrics.IdleTriangleHeight, up.Height, 6);
        Assert.Equal(HeaderIconMetrics.IdleTriangleWidth, down.Width, 6);
        Assert.Equal(HeaderIconMetrics.IdleTriangleHeight, down.Height, 6);

        // 上下三角间距 1px，两枚整体垂直居中于 12×12 方框。
        Assert.Equal(HeaderIconMetrics.IdleTriangleGap, down.Y - (up.Y + up.Height), 6);
        Assert.Equal((HeaderIconMetrics.IconBoxSize - (up.Height * 2 + HeaderIconMetrics.IdleTriangleGap)) / 2d, up.Y, 6);
        Assert.True(up.X >= 0 && down.X >= 0);
        Assert.True(up.X + up.Width <= HeaderIconMetrics.IconBoxSize);
        Assert.True(down.Y + down.Height <= HeaderIconMetrics.IconBoxSize);
    }

    [Fact]
    public void 漏斗源视框间距与填充透明度口径固定()
    {
        Assert.Equal(16d, HeaderIconMetrics.FunnelSourceViewBoxSize, 6);
        Assert.Equal(6d, HeaderIconMetrics.FunnelLabelGap, 6);
        Assert.Equal(0.5d, HeaderIconMetrics.FunnelIdleOpacity, 6);
        Assert.Equal(0.9d, HeaderIconMetrics.FunnelHoverOpacity, 6);
        Assert.Equal(1.0d, HeaderIconMetrics.FunnelActiveOpacity, 6);
        Assert.Equal(2d, HeaderIconMetrics.FunnelHoverCornerRadius, 6);
        Assert.InRange(HeaderIconMetrics.IdleOpacity, 0d, 1d);
    }

    [Fact]
    public void 级别号跟随列名字号且箭头间距固定()
    {
        Assert.Equal(HeaderIconMetrics.HeaderLabelFontSize, HeaderIconMetrics.LevelNumberFontSize, 6);
        Assert.Equal(2d, HeaderIconMetrics.LevelNumberGap, 6);
    }
}
