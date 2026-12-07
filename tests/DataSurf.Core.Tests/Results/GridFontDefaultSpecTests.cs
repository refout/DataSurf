using DataSurf.Core.Results.GridParity;

namespace DataSurf.Core.Tests.Results;

/// <summary>DataGrip 未勾选自定义字体时的灰显默认字体参考值回归（台账 D28 #10）。</summary>
public sealed class GridFontDefaultSpecTests
{
    [Fact]
    public void 默认字体族字号行高对齐实拍参考值()
    {
        Assert.Equal("JetBrains Mono", GridFontDefaultSpec.Family);
        Assert.Equal(13.0, GridFontDefaultSpec.Size);
        Assert.Equal(1.2, GridFontDefaultSpec.LineHeight);
    }

    [Fact]
    public void 灰显展示文本按族加字号与行高渲染()
    {
        Assert.Equal("JetBrains Mono 13", GridFontDefaultSpec.FamilyDisplay);
        Assert.Equal("1.2", GridFontDefaultSpec.LineHeightDisplay);
    }
}
