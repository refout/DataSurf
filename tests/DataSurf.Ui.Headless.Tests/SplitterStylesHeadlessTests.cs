using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;
using DataSurf.Desktop.Workspace.Search;
using DataSurf.Desktop.Workspace.Switcher;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// #32 分割条 hover 与浮层圆角阴影回归：常态 <see cref="Palette.Border"/>、悬停
/// <see cref="Palette.RowHover"/>，拖动热区 4px；浮层圆角 4，阴影偏移 4 / 模糊 12 / 黑 90alpha。
/// 几何来自真实 Measure/Arrange 后的 Bounds，不只读声明值；既有断言只收紧，不放宽。
/// </summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class SplitterStylesHeadlessTests
{
    private const double Tolerance = 0.5;

    [Fact]
    public void Tokens_HotZoneAndOverlayRadius_MatchScaleTokens()
    {
        Assert.Equal(Tokens.Space2, SplitterStyles.HotZone, Tolerance);
        Assert.True(SplitterStyles.HotZone >= 4, "拖动热区不小于 4px");
        Assert.Equal(Tokens.RadiusBrand, SplitterStyles.OverlayRadius, Tolerance);
        Assert.Equal(Tokens.Space2, SplitterStyles.ShadowOffsetY, Tolerance);
        Assert.Equal(Tokens.Space5, SplitterStyles.ShadowBlur, Tolerance);
        Assert.Equal(90, SplitterStyles.ShadowColor.A);
    }

    [Fact]
    public async Task DetachedResultSplitter_HotZoneHeight4_NormalBorderBrush()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var splitter = SplitterStyles.ApplyResultSplitter(new GridSplitter
                {
                    ResizeDirection = GridResizeDirection.Rows,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                });
                var window = new Window { Content = splitter };
                window.Show();
                window.Measure(new Size(400, 40));
                window.Arrange(new Rect(0, 0, 400, 40));
                Dispatcher.UIThread.RunJobs();
                return new { splitter.Height, splitter.MinHeight, splitter.MinWidth, BoundsHeight = splitter.Bounds.Height, Background = splitter.Background };
            },
            CancellationToken.None);

        Assert.Equal(SplitterStyles.HotZone, report.Height, Tolerance);
        Assert.Equal(SplitterStyles.HotZone, report.MinHeight, Tolerance);
        Assert.Equal(SplitterStyles.HotZone, report.BoundsHeight, Tolerance);
        Assert.True(ReferenceEquals(Palette.Border, report.Background), "常态底色未应用 Border 画刷");
    }

    [Fact]
    public async Task DetachedSplitter_PointerOver_AppliesRowHoverBrush()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var splitter = SplitterStyles.ApplyResultSplitter(new GridSplitter
                {
                    ResizeDirection = GridResizeDirection.Rows,
                });
                var window = new Window { Content = splitter };
                window.Show();
                window.Measure(new Size(400, 40));
                window.Arrange(new Rect(0, 0, 400, 40));
                ForcePseudo(splitter, ":pointerover");
                Dispatcher.UIThread.RunJobs();
                return new { Background = splitter.Background };
            },
            CancellationToken.None);

        Assert.True(ReferenceEquals(Palette.RowHover, report.Background), "悬停底色未应用 RowHover 画刷");
    }

    [Fact]
    public async Task NormalBorder_AndHoverRowHover_AreDistinctBrushes()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var normal = SplitterStyles.ApplyResultSplitter(new GridSplitter
                {
                    ResizeDirection = GridResizeDirection.Rows,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                });
                var normalWindow = new Window { Content = normal };
                normalWindow.Show();
                normalWindow.Measure(new Size(400, 40));
                normalWindow.Arrange(new Rect(0, 0, 400, 40));

                var hover = SplitterStyles.ApplyResultSplitter(new GridSplitter
                {
                    ResizeDirection = GridResizeDirection.Rows,
                });
                var hoverWindow = new Window { Content = hover };
                hoverWindow.Show();
                hoverWindow.Measure(new Size(400, 40));
                hoverWindow.Arrange(new Rect(0, 0, 400, 40));
                ForcePseudo(hover, ":pointerover");
                Dispatcher.UIThread.RunJobs();
                return new { Normal = normal.Background, Hover = hover.Background, NormalWindow = normalWindow, HoverWindow = hoverWindow };
            },
            CancellationToken.None);

        Assert.True(ReferenceEquals(Palette.Border, report.Normal), "常态底色未应用 Border 画刷");
        Assert.True(ReferenceEquals(Palette.RowHover, report.Hover), "悬停底色未应用 RowHover 画刷");
        Assert.NotEqual(report.Normal, report.Hover);
    }

    [Fact]
    public async Task ApplyOverlay_SetsRadius4_AndShadowOffset4Blur12()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var border = new Border { Width = 200, Height = 80, Background = Palette.SurfaceAlt };
                SplitterStyles.ApplyOverlay(border);
                var window = new Window { Content = border };
                window.Show();
                window.Measure(new Size(240, 120));
                window.Arrange(new Rect(0, 0, 240, 120));
                Dispatcher.UIThread.RunJobs();
                var shadow = border.BoxShadow.Count > 0 ? border.BoxShadow[0] : default;
                return new
                {
                    border.CornerRadius,
                    ShadowCount = border.BoxShadow.Count,
                    shadow.OffsetY,
                    shadow.Blur,
                    shadow.Color,
                };
            },
            CancellationToken.None);

        Assert.Equal(SplitterStyles.OverlayRadius, report.CornerRadius.TopLeft, Tolerance);
        Assert.Equal(1, report.ShadowCount);
        Assert.Equal(SplitterStyles.ShadowOffsetY, report.OffsetY, Tolerance);
        Assert.Equal(SplitterStyles.ShadowBlur, report.Blur, Tolerance);
        Assert.Equal(SplitterStyles.ShadowColor, report.Color);
    }

    [Fact]
    public async Task ShellWindow_ResultSplitter_HotZone4_NormalBorder()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = UiSettings.CreateDefault();
                var host = new SessionHost(Array.Empty<IProviderFactory>());
                var window = new ShellWindow(host, settings);
                try
                {
                    window.Show();
                    window.Measure(new Size(1280, 800));
                    window.Arrange(new Rect(0, 0, 1280, 800));
                    Dispatcher.UIThread.RunJobs();
                    var splitter = window.ResultSplitterForTest;
                    return new
                    {
                        Found = splitter is not null,
                        Height = splitter?.Height ?? 0,
                        BoundsHeight = splitter?.Bounds.Height ?? 0,
                        Background = splitter?.Background,
                    };
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.True(report.Found, "主窗未装配结果分割条");
        Assert.Equal(SplitterStyles.HotZone, report.Height, Tolerance);
        Assert.Equal(SplitterStyles.HotZone, report.BoundsHeight, Tolerance);
        Assert.True(ReferenceEquals(Palette.Border, report.Background), "主窗分割条常态底色未应用 Border 画刷");
    }

    [Fact]
    public async Task SearchAndSwitcherOverlays_RadiusAndShadowApplied()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var search = new SearchPalette();
                var switcher = new SwitcherOverlay();
                return new
                {
                    SearchRadius = search.CornerRadius.TopLeft,
                    SearchShadowCount = search.BoxShadow.Count,
                    SwitcherRadius = switcher.CornerRadius.TopLeft,
                    SwitcherShadowCount = switcher.BoxShadow.Count,
                };
            },
            CancellationToken.None);

        Assert.Equal(SplitterStyles.OverlayRadius, report.SearchRadius, Tolerance);
        Assert.Equal(1, report.SearchShadowCount);
        Assert.Equal(SplitterStyles.OverlayRadius, report.SwitcherRadius, Tolerance);
        Assert.Equal(1, report.SwitcherShadowCount);
    }

    private static void EnsureTheme()
    {
        var application = Application.Current!;
        if (application.Styles.Count == 0)
        {
            application.Styles.Add(new FluentTheme());
        }

        SplitterStyles.Register(application);
    }

    /// <summary>经反射把伪类写到控件的 PseudoClasses 集合，强制渲染悬停视觉态（同自检钩子链路）。</summary>
    private static void ForcePseudo(Control control, string pseudoClass)
    {
        var property = typeof(StyledElement).GetProperty(
            "PseudoClasses", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        var pseudoClasses = property!.GetValue(control);
        var add = typeof(IPseudoClasses).GetMethod("Add")!;
        add.Invoke(pseudoClasses, new object[] { pseudoClass });
    }
}
