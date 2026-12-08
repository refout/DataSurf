using DataSurf.Desktop.Grid.View;

namespace DataSurf.Ui.Tests;

/// <summary>D23 分页位置：偏好串与落点枚举双向映射，非法串回落右下角浮动。</summary>
public sealed class GridPagingDockTests
{
    [Theory]
    [InlineData("gridCenter", FloatingPagingDock.GridCenter)]
    [InlineData("gridLeft", FloatingPagingDock.GridLeft)]
    [InlineData("gridRight", FloatingPagingDock.GridRight)]
    [InlineData("editorToolbar", FloatingPagingDock.EditorToolbar)]
    public void DockFromSettingMapsKnownPositions(string setting, FloatingPagingDock expected)
    {
        Assert.Equal(expected, ResultGridView.DockFromSetting(setting));
    }

    /// <summary>旧版的贴底居中串 gridBottom 归到右下角：DataGrip 的浮层默认贴右下，旧值不再代表当前落点。</summary>
    [Fact]
    public void LegacyGridBottomMapsToGridRight()
    {
        Assert.Equal(FloatingPagingDock.GridRight, ResultGridView.DockFromSetting("gridBottom"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nowhere")]
    public void UnknownPositionFallsBackToGridRight(string? setting)
    {
        Assert.Equal(FloatingPagingDock.GridRight, ResultGridView.DockFromSetting(setting));
    }

    [Fact]
    public void SettingFromDockRoundTripsAllKnownDocks()
    {
        Assert.Equal("gridCenter", ResultGridView.SettingFromDock(FloatingPagingDock.GridCenter));
        Assert.Equal("gridLeft", ResultGridView.SettingFromDock(FloatingPagingDock.GridLeft));
        Assert.Equal("gridRight", ResultGridView.SettingFromDock(FloatingPagingDock.GridRight));
        Assert.Equal("editorToolbar", ResultGridView.SettingFromDock(FloatingPagingDock.EditorToolbar));
    }

    /// <summary>显式居中写出的 gridCenter 读回仍是居中，不被旧值兼容规则改成右下角。</summary>
    [Fact]
    public void ExplicitCenterSurvivesRoundTrip()
    {
        var setting = ResultGridView.SettingFromDock(FloatingPagingDock.GridCenter);

        Assert.Equal(FloatingPagingDock.GridCenter, ResultGridView.DockFromSetting(setting));
    }
}
