using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;
using MenuGrid = Avalonia.Controls.Grid;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 主菜单骨架回归：Header 必须是三列网格而非带制表符的字符串；图标列为固定宽度方框，
/// 无图标时占位同宽；标题左缘对齐，快捷键独立右对齐且同组右缘成线；项高保持 24。
/// 几何断言全部来自无头会话真实 Measure/Arrange 后的 Bounds，不只读属性声明值。
/// 本类要构造外壳，外壳构造会改写进程级静态口径，故挂进不并行的静态口径集合
/// （见 <see cref="ShellWindowStaticStateCollection"/>），避免与网格/树用例互相踩状态。
/// </summary>
[Collection(ShellWindowStaticStateCollection.Name)]
public sealed class MenuItemsHeadlessTests
{
    private sealed record RowGeometry(
        int ParentIndex,
        bool HasIcon,
        double IconWidth,
        double IconHeight,
        double TitleX,
        double? HotkeyRight,
        HorizontalAlignment? HotkeyAlign,
        double ItemHeight);

    private sealed record SubmenuRow(
        double MinHeight,
        Thickness Padding,
        double FontSize,
        IBrush? Foreground,
        double BoundsHeight);

    private sealed record PresenterReport(
        IBrush? Background,
        CornerRadius CornerRadius,
        int ShadowCount,
        double ShadowOffsetY,
        double ShadowBlur,
        byte ShadowAlpha);

    private sealed record PopupBorderReport(
        bool Found,
        int ShadowCount,
        double ShadowOffsetY,
        double ShadowBlur,
        byte ShadowAlpha);

    [Fact]
    public async Task AssembledMenu_HeaderIsSkeletonGrid_TitleContainsNoTab()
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

                    var problems = new List<string>();
                    foreach (var item in items)
                    {
                        if (item.Header is not MenuGrid grid)
                        {
                            problems.Add($"header 非骨架网格: [{item.Header}]");
                            continue;
                        }

                        var title = FindTagged(grid, "menu-title") as TextBlock;
                        if (title is null || title.Text?.Contains('\t') == true)
                        {
                            problems.Add($"标题缺失或残留制表符: [{title?.Text}]");
                        }
                    }

                    return new { Count = items.Count, Problems = problems };
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.True(report.Count > 0, "主菜单应装配出条目");
        Assert.Empty(report.Problems);
    }

    [Fact]
    public async Task SkeletonLayout_IconColumnFixed_PlaceholderMatches_HotkeyRightAligned_RowHeight24()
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
                    var groups = flyout?.Items?.OfType<MenuItem>().ToArray() ?? [];
                    foreach (var group in groups)
                    {
                        group.IsSubMenuOpen = true;
                    }

                    Dispatcher.UIThread.RunJobs();

                    var rows = new List<RowGeometry>();
                    for (var parentIndex = 0; parentIndex < groups.Length; parentIndex += 1)
                    {
                        foreach (var child in groups[parentIndex].Items.OfType<MenuItem>())
                        {
                            if (child.Header is not MenuGrid grid)
                            {
                                continue;
                            }

                            var iconBox = FindTagged(grid, "menu-icon-column");
                            var title = FindTagged(grid, "menu-title") as TextBlock;
                            var hotkey = FindTagged(grid, "menu-hotkey") as TextBlock;
                            if (title is null)
                            {
                                continue;
                            }

                            rows.Add(new RowGeometry(
                                parentIndex,
                                (iconBox as Panel)?.Children.Count > 0,
                                iconBox?.Bounds.Width ?? double.NaN,
                                iconBox?.Bounds.Height ?? double.NaN,
                                title.Bounds.X,
                                hotkey is null ? null : hotkey.Bounds.Right,
                                hotkey?.HorizontalAlignment,
                                child.Bounds.Height));
                        }
                    }

                    return rows;
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.True(report.Count >= 5, "应有足够叶子条目回读真实布局");

        foreach (var row in report)
        {
            Assert.Equal(ShellWindow.MenuIconColumnSize, row.IconWidth, 0.5);
            Assert.Equal(ShellWindow.MenuIconColumnSize, row.IconHeight, 0.5);
            Assert.True(row.ItemHeight >= 23.5, $"项高 {row.ItemHeight:F1} 未达到 24");
        }

        var withIcon = report.Where(static row => row.HasIcon).ToArray();
        var withoutIcon = report.Where(static row => !row.HasIcon).ToArray();
        Assert.True(withIcon.Length >= 1, "应至少有一条带图标的条目");
        Assert.True(withoutIcon.Length >= 1, "应至少有一条无图标占位条目");
        Assert.Equal(withIcon[0].IconWidth, withoutIcon[0].IconWidth, 0.5);

        // 同一分组内标题左缘对齐。
        foreach (var group in report.GroupBy(static row => row.ParentIndex))
        {
            var titleSpread = group.Max(static row => row.TitleX) - group.Min(static row => row.TitleX);
            Assert.True(titleSpread <= 1.0, $"分组 {group.Key} 标题左缘发散 {titleSpread:F1}px");
        }

        // 快捷键右对齐，且同分组右缘贴同一条基线。
        var hotkeyRows = report.Where(static row => row.HotkeyRight is not null).ToArray();
        Assert.True(hotkeyRows.Length >= 2, "应有多条带快捷键的行参与右基线比对");
        Assert.All(hotkeyRows, static row => Assert.Equal(HorizontalAlignment.Right, row.HotkeyAlign));
        foreach (var group in hotkeyRows.GroupBy(static row => row.ParentIndex))
        {
            var rightSpread = group.Max(static row => row.HotkeyRight!.Value) - group.Min(static row => row.HotkeyRight!.Value);
            Assert.True(rightSpread <= 1.0, $"分组 {group.Key} 快捷键右缘发散 {rightSpread:F1}px");
        }
    }

    [Fact]
    public async Task SubmenuChildren_ShareTopLevelHeightPaddingFont_ForegroundText()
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
                    var groups = flyout?.Items?.OfType<MenuItem>().ToArray() ?? [];
                    foreach (var group in groups)
                    {
                        group.IsSubMenuOpen = true;
                    }

                    Dispatcher.UIThread.RunJobs();

                    var rows = new List<SubmenuRow>();
                    foreach (var group in groups)
                    {
                        foreach (var child in group.Items.OfType<MenuItem>())
                        {
                            rows.Add(new SubmenuRow(
                                child.MinHeight,
                                child.Padding,
                                child.FontSize,
                                child.Foreground,
                                child.Bounds.Height));
                        }
                    }

                    return rows;
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.True(report.Count >= 5, "应有足够二级子菜单条目回读几何");
        foreach (var row in report)
        {
            Assert.Equal(MenuStyles.ItemHeight, row.MinHeight, 0.5);
            Assert.Equal(new Thickness(MenuStyles.ItemHorizontalPadding, 0), row.Padding);
            Assert.Equal(Tokens.FontSmall, row.FontSize, 0.5);
            Assert.True(ReferenceEquals(Palette.Text, row.Foreground), "子菜单条目前景未应用 Text 画刷");
            Assert.True(row.BoundsHeight >= 23.5, $"子菜单项高 {row.BoundsHeight:F1} 未达到 24");
        }
    }

    [Fact]
    public async Task MenuPresenter_UsesOverlaySurfaceAlt_Radius4_Shadow()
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
                    var topLevel = flyout?.Items?.OfType<MenuItem>().FirstOrDefault();
                    var presenter = topLevel?.GetVisualAncestors().OfType<MenuFlyoutPresenter>().FirstOrDefault();
                    var root = presenter?.GetVisualDescendants()
                        .OfType<Border>()
                        .FirstOrDefault(b => b.Name == "LayoutRoot");
                    var shadow = root is not null && root.BoxShadow.Count > 0
                        ? root.BoxShadow[0]
                        : default;

                    return new PresenterReport(
                        presenter?.Background,
                        presenter?.CornerRadius ?? default,
                        root?.BoxShadow.Count ?? 0,
                        shadow.OffsetY,
                        shadow.Blur,
                        shadow.Color.A);
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.True(ReferenceEquals(Palette.SurfaceAlt, report.Background), "浮层容器底色未应用 SurfaceAlt 画刷");
        Assert.True(Math.Abs(report.CornerRadius.TopLeft - MenuStyles.OverlayRadius) < 0.5,
            $"浮层圆角 {report.CornerRadius.TopLeft:F1} 未达到 {MenuStyles.OverlayRadius}");
        Assert.True(report.ShadowCount >= 1, "浮层容器未挂投影");
        Assert.Equal(SplitterStyles.ShadowOffsetY, report.ShadowOffsetY, 0.5);
        Assert.Equal(SplitterStyles.ShadowBlur, report.ShadowBlur, 0.5);
        Assert.Equal(SplitterStyles.ShadowColor.A, report.ShadowAlpha);
    }

    [Fact]
    public async Task SubmenuPopupBorder_UsesOverlayShadow()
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
                    var groups = flyout?.Items?.OfType<MenuItem>().ToArray() ?? [];
                    foreach (var group in groups)
                    {
                        group.IsSubMenuOpen = true;
                    }

                    Dispatcher.UIThread.RunJobs();

                    Border? popupBorder = null;
                    foreach (var group in groups)
                    {
                        var child = group.Items.OfType<MenuItem>().FirstOrDefault();
                        popupBorder = child?.GetVisualAncestors()
                            .OfType<Border>()
                            .FirstOrDefault(b => b.Name != "PART_LayoutRoot");
                        if (popupBorder is not null)
                        {
                            break;
                        }

                        var popup = group.GetVisualDescendants().OfType<Popup>().FirstOrDefault();
                        popupBorder = popup?.Child as Border;
                        if (popupBorder is not null)
                        {
                            break;
                        }
                    }

                    var shadow = popupBorder is not null && popupBorder.BoxShadow.Count > 0
                        ? popupBorder.BoxShadow[0]
                        : default;

                    return new PopupBorderReport(
                        popupBorder is not null,
                        popupBorder?.BoxShadow.Count ?? 0,
                        shadow.OffsetY,
                        shadow.Blur,
                        shadow.Color.A);
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.True(report.Found, "二级弹出 Border 未在视觉树中定位到");
        Assert.True(report.ShadowCount >= 1, "二级弹出 Border 未挂投影");
        Assert.Equal(SplitterStyles.ShadowOffsetY, report.ShadowOffsetY, 0.5);
        Assert.Equal(SplitterStyles.ShadowBlur, report.ShadowBlur, 0.5);
        Assert.Equal(SplitterStyles.ShadowColor.A, report.ShadowAlpha);
    }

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

        MenuStyles.Register(Application.Current);
    }
}
