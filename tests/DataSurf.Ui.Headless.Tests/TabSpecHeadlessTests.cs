using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Desktop.Shell.Chrome;
using FluentIcons.Avalonia.Fluent;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// #31 页签规格无头回归：关闭钮热区 ≥16×16、图标 12px 居中、页签行高 28、
/// 溢出下拉条目数与项高 24、长标题按 <see cref="Tokens.TabMaxWidth"/> 省略截断。
/// 几何来自无头会话真实 Measure/Arrange 后的 Bounds，不只读控件声明值；既有断言只收紧，不放宽。
/// </summary>
public sealed class TabSpecHeadlessTests
{
    private const double Tolerance = 0.5;

    [Fact]
    public async Task TabRowHeight_Is28_CloseHotAreaAtLeast16_Icon12Centered()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var strip = new DockTabStrip();
                strip.Add(new TextBlock { Text = "query-table-01" }, closable: true);
                strip.Add(new TextBlock { Text = "query-table-02" }, closable: true);

                var window = new Window { Content = strip };
                window.Show();
                window.Measure(new Size(900, 44));
                window.Arrange(new Rect(0, 0, 900, 44));
                Dispatcher.UIThread.RunJobs();

                var close = strip.CloseButtonAt(0);
                var icon = close?.GetVisualDescendants().OfType<FluentIcon>().FirstOrDefault();
                return new
                {
                    RowHeight = strip.FirstButton?.Bounds.Height ?? 0,
                    CloseWidth = close?.Bounds.Width ?? 0,
                    CloseHeight = close?.Bounds.Height ?? 0,
                    IconWidth = icon?.Bounds.Width ?? 0,
                    IconHeight = icon?.Bounds.Height ?? 0,
                };
            },
            CancellationToken.None);

        Assert.Equal(Tokens.TabHeight, report.RowHeight, Tolerance);
        Assert.True(report.CloseWidth >= Tokens.TabCloseHotSize - Tolerance,
            $"关闭钮宽 {report.CloseWidth:F1} 不足 16");
        Assert.True(report.CloseHeight >= Tokens.TabCloseHotSize - Tolerance,
            $"关闭钮高 {report.CloseHeight:F1} 不足 16");
        Assert.Equal(Tokens.TabCloseIconSize, report.IconWidth, Tolerance);
        Assert.Equal(Tokens.TabCloseIconSize, report.IconHeight, Tolerance);
    }

    [Fact]
    public async Task Overflow_HiddenTabsListedInFlyout_ItemHeight24()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var strip = new DockTabStrip();
                for (var i = 0; i < 12; i++)
                {
                    strip.Add(new TextBlock { Text = $"query-very-long-table-name-{i:00}" }, closable: true);
                }

                var window = new Window { Content = strip };
                window.Show();
                window.Measure(new Size(300, 44));
                window.Arrange(new Rect(0, 0, 300, 44));
                Dispatcher.UIThread.RunJobs();

                var flyout = strip.OverflowFlyout;
                var items = flyout.Items.OfType<MenuItem>().ToList();
                flyout.ShowAt(strip);
                Dispatcher.UIThread.RunJobs();

                return new
                {
                    HiddenCount = strip.HiddenCount,
                    FlyoutItemCount = items.Count,
                    ItemHeights = items.Select(item => item.Bounds.Height).ToList(),
                    Headers = items.Select(item => item.Header?.ToString() ?? string.Empty).ToList(),
                };
            },
            CancellationToken.None);

        Assert.True(report.HiddenCount > 0, "窄宽度下应出现隐藏页签");
        Assert.Equal(report.HiddenCount, report.FlyoutItemCount);
        Assert.All(report.ItemHeights, height => Assert.True(height >= MenuStyles.ItemHeight - Tolerance,
            $"下拉项高 {height:F1} 不足 24"));
        Assert.All(report.Headers, header => Assert.False(string.IsNullOrWhiteSpace(header)));
    }

    [Fact]
    public async Task LongTitle_TruncatesAtTabMaxWidth()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var strip = new DockTabStrip();
                strip.Add(new TextBlock { Text = "a-very-long-query-table-name-that-should-be-truncated" }, closable: true);

                var window = new Window { Content = strip };
                window.Show();
                window.Measure(new Size(260, 44));
                window.Arrange(new Rect(0, 0, 260, 44));
                Dispatcher.UIThread.RunJobs();

                var header = strip.HeaderAt(0) as TextBlock;
                return new
                {
                    MaxWidth = header?.MaxWidth ?? 0,
                    Trimming = header?.TextTrimming ?? TextTrimming.None,
                };
            },
            CancellationToken.None);

        Assert.Equal(Tokens.TabMaxWidth, report.MaxWidth, Tolerance);
        Assert.Equal(TextTrimming.CharacterEllipsis, report.Trimming);
    }

    [Fact]
    public async Task CloseHotArea_MeetsHotSize_IconCenteredWithinHotArea()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var strip = new DockTabStrip();
                strip.Add(new TextBlock { Text = "query-table-01" }, closable: true);

                var window = new Window { Content = strip };
                window.Show();
                window.Measure(new Size(300, 44));
                window.Arrange(new Rect(0, 0, 300, 44));
                Dispatcher.UIThread.RunJobs();

                var close = strip.CloseButtonAt(0);
                var icon = close?.GetVisualDescendants().OfType<FluentIcon>().FirstOrDefault();
                var closePos = close?.TranslatePoint(new Point(0, 0), window) ?? default;
                var iconPos = icon?.TranslatePoint(new Point(0, 0), window) ?? default;
                var closeCx = closePos.X + (close?.Bounds.Width ?? 0) / 2;
                var closeCy = closePos.Y + (close?.Bounds.Height ?? 0) / 2;
                var iconCx = iconPos.X + (icon?.Bounds.Width ?? 0) / 2;
                var iconCy = iconPos.Y + (icon?.Bounds.Height ?? 0) / 2;
                return new
                {
                    CloseWidth = close?.Bounds.Width ?? 0,
                    CloseHeight = close?.Bounds.Height ?? 0,
                    IconCenterOffsetX = iconCx - closeCx,
                    IconCenterOffsetY = iconCy - closeCy,
                };
            },
            CancellationToken.None);

        Assert.True(report.CloseWidth >= Tokens.TabCloseHotSize - Tolerance,
            $"关闭钮宽 {report.CloseWidth:F1} 不足 16");
        Assert.True(report.CloseHeight >= Tokens.TabCloseHotSize - Tolerance,
            $"关闭钮高 {report.CloseHeight:F1} 不足 16");
        Assert.True(Math.Abs(report.IconCenterOffsetX) <= Tolerance, "关闭图标未水平居中于热区");
        Assert.True(Math.Abs(report.IconCenterOffsetY) <= Tolerance, "关闭图标未垂直居中于热区");
    }

    [Fact]
    public async Task OverflowFlyout_HeadersFollowHiddenOrder()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var strip = new DockTabStrip();
                for (var i = 0; i < 12; i++)
                {
                    strip.Add(new TextBlock { Text = $"query-very-long-table-name-{i:00}" }, closable: true);
                }

                var window = new Window { Content = strip };
                window.Show();
                window.Measure(new Size(300, 44));
                window.Arrange(new Rect(0, 0, 300, 44));
                Dispatcher.UIThread.RunJobs();

                var flyout = strip.OverflowFlyout;
                flyout.ShowAt(strip);
                Dispatcher.UIThread.RunJobs();

                var headers = flyout.Items.OfType<MenuItem>()
                    .Select(item => item.Header?.ToString() ?? string.Empty)
                    .ToList();
                var expected = strip.HiddenIndexes
                    .Select(index => strip.HeaderAt(index) is TextBlock block ? (block.Text ?? string.Empty) : string.Empty)
                    .ToList();
                return new { HiddenCount = strip.HiddenCount, Headers = headers, Expected = expected };
            },
            CancellationToken.None);

        Assert.Equal(report.HiddenCount, report.Headers.Count);
        Assert.Equal(report.Expected, report.Headers);
    }

    private static void EnsureTheme()
    {
        var application = Application.Current!;
        if (application.Styles.Count == 0)
        {
            application.Styles.Add(new FluentTheme());
        }

        MenuStyles.Register(application);
        ButtonStyles.Register(application);
        TabStyles.Register(application);
    }
}
