using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;
using FluentIcons.Avalonia.Fluent;
using MenuGrid = Avalonia.Controls.Grid;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// #30 图标尺寸收口回归：界面图标方框统一 <see cref="Tokens.IconSize"/>（16px），
/// 在 24px 行高与 28px 按钮内居中。几何断言来自无头会话真实 Measure/Arrange 后的 Bounds，
/// 不只读控件声明值；既有菜单项列宽断言只收紧，不放宽。
/// </summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class IconSizeHeadlessTests
{
    private const double Tolerance = 0.5;

    private sealed record GlyphGeometry(double Width, double Height, HorizontalAlignment Horizontal, VerticalAlignment Vertical, double FontSize);

    private sealed record IconInButton(string Tip, bool Found, double Width, double Height, double IconCenterY, double ButtonCenterY);

    private sealed record MenuGlyph(double Width, double Height, double IconCenterX, double BoxCenterX, double IconCenterY, double BoxCenterY);

    [Fact]
    public void IconToken_IsSixteenPixels()
    {
        Assert.Equal(16, Tokens.IconSize, Tolerance);
        Assert.Equal(Tokens.IconSize, Tokens.Icon, Tolerance);
    }

    [Fact]
    public async Task DetachedViewAndSolidGlyphs_Are16By16_CenterAligned()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var names = new[] { "refresh", "table", "database", "close", "filter", "plus", "chevron-up" };
                var rows = new List<GlyphGeometry>();
                foreach (var name in names)
                {
                    rows.Add(Measure((FluentIcon)Icons.View(name, Tokens.IconSize, Palette.Muted)));
                }

                rows.Add(Measure((FluentIcon)Icons.Solid("play", Tokens.IconSize, Palette.Run)));
                return rows;
            },
            CancellationToken.None);

        Assert.All(report, g =>
        {
            Assert.Equal(16, g.Width, Tolerance);
            Assert.Equal(16, g.Height, Tolerance);
            Assert.Equal(HorizontalAlignment.Center, g.Horizontal);
            Assert.Equal(VerticalAlignment.Center, g.Vertical);
            Assert.Equal(16, g.FontSize, Tolerance);
        });
    }

    [Fact]
    public async Task ToolbarIcons_RealLayout_Are16AndVerticallyCentered()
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

                    var tips = new[]
                    {
                        "数据源属性",
                        "重新载入结构",
                        "执行光标处语句或选中内容（F5 / Ctrl+Enter）",
                    };
                    var rows = new List<IconInButton>();
                    foreach (var tip in tips)
                    {
                        var button = window.ExplorerToolbarButtonForTest(tip);
                        var icon = button?.GetVisualDescendants().OfType<FluentIcon>().FirstOrDefault();
                        if (button is null || icon is null)
                        {
                            rows.Add(new IconInButton(tip, false, 0, 0, 0, 0));
                            continue;
                        }

                        var iconCenterY = (icon.Bounds.Top + icon.Bounds.Bottom) / 2;
                        var buttonCenterY = (button.Bounds.Top + button.Bounds.Bottom) / 2;
                        rows.Add(new IconInButton(tip, true, icon.Bounds.Width, icon.Bounds.Height, iconCenterY, buttonCenterY));
                    }

                    return rows;
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        var found = report.Where(static row => row.Found).ToArray();
        Assert.True(found.Length >= 2, "应至少定位到两个工具条图标按钮");
        Assert.All(found, row =>
        {
            Assert.Equal(16, row.Width, Tolerance);
            Assert.Equal(16, row.Height, Tolerance);
            Assert.Equal(row.ButtonCenterY, row.IconCenterY, Tolerance);
        });
    }

    [Fact]
    public async Task MenuSkeleton_InnerGlyph_16AndCenteredInIconColumn()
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
                    window.ShowMainMenuForTest();
                    Dispatcher.UIThread.RunJobs();

                    var flyout = window.MainMenuFlyoutForTest;
                    var items = new List<MenuItem>();
                    CollectItems(flyout?.Items, items);
                    foreach (var parent in items.Where(static item => item.Items.Count > 0))
                    {
                        parent.IsSubMenuOpen = true;
                    }

                    Dispatcher.UIThread.RunJobs();

                    var rows = new List<MenuGlyph>();
                    foreach (var item in items)
                    {
                        if (item.Header is not MenuGrid grid)
                        {
                            continue;
                        }

                        var box = FindTagged(grid, "menu-icon-column");
                        var icon = box?.GetVisualDescendants().OfType<FluentIcon>().FirstOrDefault();
                        if (box is null || icon is null)
                        {
                            continue;
                        }

                        var iconCenterX = (icon.Bounds.Left + icon.Bounds.Right) / 2;
                        var boxCenterX = (box.Bounds.Left + box.Bounds.Right) / 2;
                        var iconCenterY = (icon.Bounds.Top + icon.Bounds.Bottom) / 2;
                        var boxCenterY = (box.Bounds.Top + box.Bounds.Bottom) / 2;
                        rows.Add(new MenuGlyph(icon.Bounds.Width, icon.Bounds.Height, iconCenterX, boxCenterX, iconCenterY, boxCenterY));
                    }

                    return rows;
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.True(report.Count >= 1, "主菜单应至少有一条带图标条目");
        Assert.All(report, row =>
        {
            Assert.Equal(16, row.Width, Tolerance);
            Assert.Equal(16, row.Height, Tolerance);
            Assert.Equal(row.BoxCenterX, row.IconCenterX, Tolerance);
            Assert.Equal(row.BoxCenterY, row.IconCenterY, Tolerance);
        });
    }

    private static GlyphGeometry Measure(FluentIcon icon) =>
        new(icon.Width, icon.Height, icon.HorizontalAlignment, icon.VerticalAlignment, icon.FontSize);

    private static void CollectItems(System.Collections.IEnumerable? items, List<MenuItem> result)
    {
        if (items is null)
        {
            return;
        }

        foreach (var entry in items)
        {
            if (entry is MenuItem item)
            {
                result.Add(item);
                CollectItems(item.Items, result);
            }
        }
    }

    private static Control? FindTagged(Panel root, string tag) =>
        root.Children.FirstOrDefault(control => string.Equals(control.Tag as string, tag, StringComparison.Ordinal));

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }
}
