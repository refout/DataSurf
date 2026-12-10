using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 菜单交互态无头回归：主菜单 / 上下文菜单 / 工具条溢出菜单共用同一套 <see cref="MenuStyles"/>。
/// 断言常态、悬停、按下、禁用态的背景与前景画刷（与既有 Palette 同一实例），项高 24、左右内边距 8，
/// 以及可勾选项的勾选标记可见且填充跟随条目前景。几何与画刷均来自无头会话真实 Measure/Arrange 后的回读。
/// </summary>
public sealed class MenuStatesHeadlessTests
{
    private sealed record StateReport(
        IBrush? Background,
        Color? BackgroundColor,
        IBrush? Foreground,
        IBrush? AcceleratorForeground,
        double MinHeight,
        Thickness Padding,
        double BoundsHeight,
        Window Window);

    [Fact]
    public async Task NormalState_TransparentBackground_TextForeground_Height24_Padding8()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var (window, item) = BuildItem("常态条目");
                var root = LayoutRoot(item);
                var header = HeaderPresenter(item);
                return new StateReport(
                    root?.Background,
                    (root?.Background as SolidColorBrush)?.Color,
                    header?.Foreground,
                    null,
                    item.MinHeight,
                    item.Padding,
                    item.Bounds.Height,
                    window);
            },
            CancellationToken.None);

        Assert.True(IsTransparent(report.BackgroundColor), "常态底色应为透明");
        Assert.True(ReferenceEquals(Palette.Text, report.Foreground), "常态前景未应用 Text 画刷");
        Assert.Equal(MenuStyles.ItemHeight, report.MinHeight, 0.5);
        Assert.Equal(new Thickness(MenuStyles.ItemHorizontalPadding, 0), report.Padding);
        Assert.True(report.BoundsHeight >= 23.5, $"项高 {report.BoundsHeight:F1} 未达到 24");
    }

    [Fact]
    public async Task HoverState_AppliesRowHoverBackground_TextStrongForeground()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var (window, item) = BuildItem("悬停条目");
                ForcePseudoClass(item, ":selected");
                Dispatcher.UIThread.RunJobs();

                var root = LayoutRoot(item);
                var header = HeaderPresenter(item);
                var accelerator = AcceleratorText(item);
                return new StateReport(
                    root?.Background,
                    (root?.Background as SolidColorBrush)?.Color,
                    header?.Foreground,
                    accelerator?.Foreground,
                    item.MinHeight,
                    item.Padding,
                    item.Bounds.Height,
                    window);
            },
            CancellationToken.None);

        Assert.True(ReferenceEquals(Palette.RowHover, report.Background), "悬停底色未应用 RowHover 画刷");
        Assert.True(ReferenceEquals(Palette.TextStrong, report.Foreground), "悬停前景未应用 TextStrong 画刷");
        Assert.True(ReferenceEquals(Palette.TextStrong, report.AcceleratorForeground), "悬停快捷键前景未应用 TextStrong 画刷");
    }

    [Fact]
    public async Task PressedState_AppliesRowSelectedUnfocusedBackground_TextStrongForeground()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var (window, item) = BuildItem("按下条目");
                ForcePseudoClass(item, ":pressed");
                var root = LayoutRoot(item);
                ForcePseudoClass(root!, ":pointerover");
                Dispatcher.UIThread.RunJobs();

                var header = HeaderPresenter(item);
                return new StateReport(
                    root?.Background,
                    (root?.Background as SolidColorBrush)?.Color,
                    header?.Foreground,
                    null,
                    item.MinHeight,
                    item.Padding,
                    item.Bounds.Height,
                    window);
            },
            CancellationToken.None);

        Assert.True(ReferenceEquals(Palette.RowSelectedUnfocused, report.Background), "按下底色未应用 RowSelectedUnfocused 画刷");
        Assert.True(ReferenceEquals(Palette.TextStrong, report.Foreground), "按下前景未应用 TextStrong 画刷");
    }

    [Fact]
    public async Task DisabledState_TransparentBackground_MutedForeground()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var (window, item) = BuildItem("禁用条目");
                item.IsEnabled = false;
                Dispatcher.UIThread.RunJobs();

                var root = LayoutRoot(item);
                var header = HeaderPresenter(item);
                var accelerator = AcceleratorText(item);
                return new StateReport(
                    root?.Background,
                    (root?.Background as SolidColorBrush)?.Color,
                    header?.Foreground,
                    accelerator?.Foreground,
                    item.MinHeight,
                    item.Padding,
                    item.Bounds.Height,
                    window);
            },
            CancellationToken.None);

        Assert.True(IsTransparent(report.BackgroundColor), "禁用底色应为透明");
        Assert.True(ReferenceEquals(Palette.Muted, report.Foreground), "禁用标题前景未应用 Muted 画刷");
        Assert.True(ReferenceEquals(Palette.Faint, report.AcceleratorForeground), "禁用快捷键前景未应用 Faint 画刷");
    }

    [Fact]
    public async Task Checked_TogglePresenterVisible_CheckmarkFollowsForeground()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var (window, item) = BuildItem("可勾选项");
                item.ToggleType = MenuItemToggleType.CheckBox;
                item.IsChecked = true;
                Dispatcher.UIThread.RunJobs();

                var toggle = item.GetVisualDescendants()
                    .OfType<ContentControl>()
                    .FirstOrDefault(control => control.Name == "PART_ToggleIconPresenter");
                var checkmark = toggle?.GetVisualDescendants().OfType<Shape>().FirstOrDefault();
                return new
                {
                    ToggleVisible = toggle?.IsVisible,
                    CheckmarkFill = checkmark?.Fill,
                    ItemForeground = item.Foreground,
                    Window = window,
                };
            },
            CancellationToken.None);

        Assert.True(report.ToggleVisible == true, "勾选态切换标记未显示");
        Assert.NotNull(report.CheckmarkFill);
        Assert.True(ReferenceEquals(Palette.Text, report.ItemForeground), "勾选项条目前景未应用 Text 画刷");
        Assert.True(ReferenceEquals(report.ItemForeground, report.CheckmarkFill), "勾选标记填充未跟随条目前景");
    }

    [Fact]
    public async Task ContextMenuItem_Hover_AppliesSameRowHoverBackground()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var item = new MenuItem { Header = "右键菜单项" };
                var menu = new ContextMenu { Items = { item } };
                var host = new Button { Content = "host", ContextMenu = menu };
                var window = new Window { Content = host };
                window.Show();
                window.Measure(new Size(300, 300));
                window.Arrange(new Rect(0, 0, 300, 300));
                Dispatcher.UIThread.RunJobs();

                menu.Open();
                Dispatcher.UIThread.RunJobs();
                ForcePseudoClass(item, ":selected");
                Dispatcher.UIThread.RunJobs();

                var root = LayoutRoot(item);
                return new { Background = root?.Background, Window = window };
            },
            CancellationToken.None);

        Assert.True(ReferenceEquals(Palette.RowHover, report.Background), "上下文菜单悬停底色未应用 RowHover 画刷");
    }

    private static (Window Window, MenuItem Item) BuildItem(string header)
    {
        var item = new MenuItem { Header = header };
        var window = new Window { Content = item };
        window.Show();
        window.Measure(new Size(300, 300));
        window.Arrange(new Rect(0, 0, 300, 300));
        Dispatcher.UIThread.RunJobs();
        return (window, item);
    }

    private static Border? LayoutRoot(MenuItem item) =>
        item.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Name == "PART_LayoutRoot");

    private static ContentPresenter? HeaderPresenter(MenuItem item) =>
        item.GetVisualDescendants().OfType<ContentPresenter>().FirstOrDefault(c => c.Name == "PART_HeaderPresenter");

    private static TextBlock? AcceleratorText(MenuItem item) =>
        item.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Name == "PART_InputGestureText");

    /// <summary>透明判定：颜色为 null 或纯色且 alpha 为 0。</summary>
    private static bool IsTransparent(Color? color) => color is null || color.Value.A == 0;

    /// <summary>经反射把伪类写到控件的 PseudoClasses 集合，强制渲染悬停/按下视觉态（同自检钩子链路）。</summary>
    private static void ForcePseudoClass(Control control, string pseudoClass)
    {
        var property = typeof(StyledElement).GetProperty(
            "PseudoClasses", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        var pseudoClasses = property!.GetValue(control);
        var add = typeof(IPseudoClasses).GetMethod("Add")!;
        add.Invoke(pseudoClasses, new object[] { pseudoClass });
    }

    private static void EnsureTheme()
    {
        var application = Application.Current!;
        if (application.Styles.Count == 0)
        {
            application.Styles.Add(new FluentTheme());
        }

        MenuStyles.Register(application);
    }
}
