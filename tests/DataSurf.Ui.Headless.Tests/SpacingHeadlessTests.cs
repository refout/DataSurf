using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// #33 间距体系收口回归：五档刻度 4/8/12/16/24 落到 <see cref="Tokens"/> 语义常量——
/// 图标-文字 4、组内元素 8、面板内边距 12、区块之间 16、大区块 24。
/// 间隙几何来自无头会话真实 Measure/Arrange 后的子元素 Bounds，不只读控件声明值；
/// 既有菜单 / 按钮 / 页签 / 分割条规格断言不在本套件内放宽。
/// </summary>
public sealed class SpacingHeadlessTests
{
    private const double Tolerance = 0.5;

    private static readonly double[] Scale = { 4, 8, 12, 16, 24 };

    [Fact]
    public void SpacingTokens_MapToFiveScaleSteps()
    {
        Assert.Equal(4, Tokens.IconTextGap, Tolerance);
        Assert.Equal(8, Tokens.GroupGap, Tolerance);
        Assert.Equal(12, Tokens.PanelInset, Tolerance);
        Assert.Equal(16, Tokens.SectionGap, Tolerance);
        Assert.Equal(24, Tokens.BlockGap, Tolerance);

        Assert.Contains(Tokens.IconTextGap, Scale);
        Assert.Contains(Tokens.GroupGap, Scale);
        Assert.Contains(Tokens.PanelInset, Scale);
        Assert.Contains(Tokens.SectionGap, Scale);
        Assert.Contains(Tokens.BlockGap, Scale);
    }

    [Fact]
    public async Task IconTextRow_RealLayout_HorizontalGapIsFour()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var icon = Icons.View("database", Tokens.IconSize, Palette.Muted);
                var text = new TextBlock { Text = "schema", FontSize = Tokens.FontBase, VerticalAlignment = VerticalAlignment.Center };
                var row = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = Tokens.IconTextGap,
                    Children = { icon, text },
                };
                var window = new Window { Content = row };
                window.Show();
                window.Measure(new Size(240, 40));
                window.Arrange(new Rect(0, 0, 240, 40));
                Dispatcher.UIThread.RunJobs();

                return new { IconRight = icon.Bounds.Right, TextLeft = text.Bounds.Left, RowSpacing = row.Spacing };
            },
            CancellationToken.None);

        Assert.Equal(Tokens.IconTextGap, report.RowSpacing, Tolerance);
        Assert.Equal(Tokens.IconTextGap, report.TextLeft - report.IconRight, Tolerance);
    }

    [Fact]
    public async Task GroupRow_RealLayout_HorizontalGapIsEight()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var first = new Button { Classes = { "icon" }, Content = Icons.View("refresh", Tokens.IconSize, Palette.Text) };
                var second = new Button { Classes = { "icon" }, Content = Icons.View("table", Tokens.IconSize, Palette.Text) };
                var row = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = Tokens.GroupGap,
                    Children = { first, second },
                };
                var window = new Window { Content = row };
                window.Show();
                window.Measure(new Size(240, 40));
                window.Arrange(new Rect(0, 0, 240, 40));
                Dispatcher.UIThread.RunJobs();

                return new { FirstRight = first.Bounds.Right, SecondLeft = second.Bounds.Left, RowSpacing = row.Spacing };
            },
            CancellationToken.None);

        Assert.Equal(Tokens.GroupGap, report.RowSpacing, Tolerance);
        Assert.Equal(Tokens.GroupGap, report.SecondLeft - report.FirstRight, Tolerance);
    }

    [Fact]
    public async Task PanelInset_PaddingTwelve_ChildInsetMeasured()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var child = new Border
                {
                    Width = 80,
                    Height = 24,
                    Background = Palette.SurfaceAlt,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                };
                var panel = new Border { Padding = new Thickness(Tokens.PanelInset), Child = child };
                var window = new Window { Content = panel };
                window.Show();
                window.Measure(new Size(160, 80));
                window.Arrange(new Rect(0, 0, 160, 80));
                Dispatcher.UIThread.RunJobs();

                return new
                {
                    PaddingLeft = panel.Padding.Left,
                    ChildLeft = child.Bounds.Left,
                    ChildTop = child.Bounds.Top,
                };
            },
            CancellationToken.None);

        Assert.Equal(Tokens.PanelInset, report.PaddingLeft, Tolerance);
        Assert.Equal(Tokens.PanelInset, report.ChildLeft, Tolerance);
        Assert.Equal(Tokens.PanelInset, report.ChildTop, Tolerance);
    }

    [Fact]
    public async Task SectionStack_RealLayout_VerticalGapIsSixteen()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var first = new TextBlock { Text = "标题", FontSize = Tokens.FontBase };
                var second = new TextBlock { Text = "说明文字", FontSize = Tokens.FontSmall };
                var stack = new StackPanel
                {
                    Spacing = Tokens.SectionGap,
                    Children = { first, second },
                };
                var window = new Window { Content = stack };
                window.Show();
                window.Measure(new Size(240, 120));
                window.Arrange(new Rect(0, 0, 240, 120));
                Dispatcher.UIThread.RunJobs();

                return new { FirstBottom = first.Bounds.Bottom, SecondTop = second.Bounds.Top, StackSpacing = stack.Spacing };
            },
            CancellationToken.None);

        Assert.Equal(Tokens.SectionGap, report.StackSpacing, Tolerance);
        Assert.Equal(Tokens.SectionGap, report.SecondTop - report.FirstBottom, Tolerance);
    }

    [Fact]
    public async Task SpacingResources_ResolveToTokenValues()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var application = Application.Current!;
                SpacingStyles.Register(application);
                var resources = application.Resources;
                return new
                {
                    Space4 = (double)resources[SpacingStyles.IconTextGapKey]!,
                    Space8 = (double)resources[SpacingStyles.GroupGapKey]!,
                    Space12 = (double)resources[SpacingStyles.PanelInkeySetKey]!,
                    Space16 = (double)resources[SpacingStyles.SectionGapKey]!,
                    Space24 = (double)resources[SpacingStyles.BlockGapKey]!,
                };
            },
            CancellationToken.None);

        Assert.Equal(Tokens.IconTextGap, report.Space4, Tolerance);
        Assert.Equal(Tokens.GroupGap, report.Space8, Tolerance);
        Assert.Equal(Tokens.PanelInset, report.Space12, Tolerance);
        Assert.Equal(Tokens.SectionGap, report.Space16, Tolerance);
        Assert.Equal(Tokens.BlockGap, report.Space24, Tolerance);
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }
}
