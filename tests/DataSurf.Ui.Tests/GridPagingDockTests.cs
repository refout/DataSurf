using DataSurf.Desktop.Grid.View;

namespace DataSurf.Ui.Tests;

/// <summary>D23 分页位置：偏好串与落点枚举双向映射，非法串回落底部居中浮动。</summary>
public sealed class GridPagingDockTests
{
    [Theory]
    [InlineData("gridBottom", FloatingPagingDock.GridCenter)]
    [InlineData("gridLeft", FloatingPagingDock.GridLeft)]
    [InlineData("gridRight", FloatingPagingDock.GridRight)]
    [InlineData("editorToolbar", FloatingPagingDock.EditorToolbar)]
    public void DockFromSettingMapsKnownPositions(string setting, FloatingPagingDock expected)
    {
        Assert.Equal(expected, ResultGridView.DockFromSetting(setting));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nowhere")]
    public void UnknownPositionFallsBackToGridCenter(string? setting)
    {
        Assert.Equal(FloatingPagingDock.GridCenter, ResultGridView.DockFromSetting(setting));
    }

    [Fact]
    public void SettingFromDockRoundTripsAllKnownDocks()
    {
        Assert.Equal("gridBottom", ResultGridView.SettingFromDock(FloatingPagingDock.GridCenter));
        Assert.Equal("gridLeft", ResultGridView.SettingFromDock(FloatingPagingDock.GridLeft));
        Assert.Equal("gridRight", ResultGridView.SettingFromDock(FloatingPagingDock.GridRight));
        Assert.Equal("editorToolbar", ResultGridView.SettingFromDock(FloatingPagingDock.EditorToolbar));
    }
}
