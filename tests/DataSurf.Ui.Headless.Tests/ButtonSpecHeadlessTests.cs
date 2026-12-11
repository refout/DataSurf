using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Desktop.Shell.Chrome;
using FluentIcons.Avalonia.Fluent;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 按钮规格无头回归：标准文本按钮实测高 28、纯图标按钮 28×28 方形居中、
/// 工具条按钮嵌在 32px 行内；悬停 / 按下 / 禁用态画刷与既有 Palette 同一实例。
/// 几何来自无头会话真实 Measure/Arrange 后的 Bounds，不只读属性声明值。
/// </summary>
public sealed class ButtonSpecHeadlessTests
{
    private const double Tolerance = 0.5;

    [Fact]
    public async Task TextButton_MeasuredHeight28_Padding12MinWidthToken()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var (window, button) = BuildTextButton();
                return new
                {
                    Window = window,
                    BoundsHeight = button.Bounds.Height,
                    BoundsWidth = button.Bounds.Width,
                    MinHeight = button.MinHeight,
                    MinWidth = button.MinWidth,
                    Padding = button.Padding,
                    Foreground = button.Foreground,
                };
            },
            CancellationToken.None);

        Assert.Equal(ButtonStyles.ButtonHeight, report.MinHeight, Tolerance);
        Assert.Equal(Tokens.ButtonMinWidth, report.MinWidth, Tolerance);
        Assert.Equal(Tokens.ButtonHeight, report.BoundsHeight, Tolerance);
        Assert.True(report.BoundsWidth >= Tokens.ButtonMinWidth,
            $"文本按钮宽 {report.BoundsWidth:F1} 未达到最小宽 {Tokens.ButtonMinWidth}");
        Assert.Equal(new Thickness(Tokens.ButtonHorizontalPadding, 0), report.Padding);
        Assert.True(ReferenceEquals(Palette.Text, report.Foreground), "常态前景未应用 Text 画刷");
    }

    [Fact]
    public async Task TextButtonHover_AppliesRowHoverBackground()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var (window, button) = BuildTextButton();
                ForcePseudo(button, ":pointerover");
                Dispatcher.UIThread.RunJobs();
                var presenter = Presenter(button);
                return new { Window = window, Background = presenter?.Background, Foreground = button.Foreground };
            },
            CancellationToken.None);

        Assert.True(ReferenceEquals(Palette.RowHover, report.Background), "文本按钮悬停底色未应用 RowHover 画刷");
        Assert.True(ReferenceEquals(Palette.TextStrong, report.Foreground), "文本按钮悬停前景未应用 TextStrong 画刷");
    }

    [Fact]
    public async Task TextButtonPressed_AppliesRowSelectedUnfocusedBackground()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var (window, button) = BuildTextButton();
                ForcePseudo(button, ":pressed");
                ForcePseudo(button, ":pointerover");
                Dispatcher.UIThread.RunJobs();
                var presenter = Presenter(button);
                return new { Window = window, Background = presenter?.Background, Foreground = button.Foreground };
            },
            CancellationToken.None);

        Assert.True(ReferenceEquals(Palette.RowSelectedUnfocused, report.Background), "文本按钮按下底色未应用 RowSelectedUnfocused 画刷");
        Assert.True(ReferenceEquals(Palette.TextStrong, report.Foreground), "文本按钮按下前景未应用 TextStrong 画刷");
    }

    [Fact]
    public async Task TextButtonDisabled_MutedForeground()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var (window, button) = BuildTextButton();
                button.IsEnabled = false;
                Dispatcher.UIThread.RunJobs();
                var presenter = Presenter(button);
                return new { Window = window, Foreground = button.Foreground, PresenterForeground = presenter?.Foreground };
            },
            CancellationToken.None);

        Assert.True(ReferenceEquals(Palette.Muted, report.Foreground), "文本按钮禁用前景未应用 Muted 画刷");
        Assert.True(ReferenceEquals(Palette.Muted, report.PresenterForeground),
            "文本按钮禁用 presenter 前景未应用 Muted 画刷（主题半透明白前景未被覆盖）");
    }

    [Fact]
    public async Task IconButton_IsSquare28_ContentCentered()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var (window, button) = BuildIconButton();
                var icon = button.GetVisualDescendants().OfType<FluentIcon>().FirstOrDefault();
                var buttonPos = button.TranslatePoint(new Point(0, 0), window) ?? default;
                Point iconCenter;
                if (icon is null)
                {
                    iconCenter = new Point(buttonPos.X + button.Bounds.Width / 2, buttonPos.Y + button.Bounds.Height / 2);
                }
                else
                {
                    var iconPos = icon.TranslatePoint(new Point(0, 0), window) ?? default;
                    iconCenter = new Point(iconPos.X + icon.Bounds.Width / 2, iconPos.Y + icon.Bounds.Height / 2);
                }

                return new
                {
                    Window = window,
                    BoundsWidth = button.Bounds.Width,
                    BoundsHeight = button.Bounds.Height,
                    MinWidth = button.MinWidth,
                    Padding = button.Padding,
                    ButtonCenter = new Point(buttonPos.X + button.Bounds.Width / 2, buttonPos.Y + button.Bounds.Height / 2),
                    IconCenter = iconCenter,
                };
            },
            CancellationToken.None);

        Assert.Equal(ButtonStyles.IconSquare, report.BoundsWidth, Tolerance);
        Assert.Equal(ButtonStyles.IconSquare, report.BoundsHeight, Tolerance);
        Assert.True(Math.Abs(report.BoundsWidth - report.BoundsHeight) <= Tolerance,
            $"纯图标按钮非方形：宽 {report.BoundsWidth:F1}、高 {report.BoundsHeight:F1}");
        Assert.Equal(0, report.MinWidth, Tolerance);
        Assert.Equal(new Thickness(0), report.Padding);
        Assert.True(Math.Abs(report.ButtonCenter.X - report.IconCenter.X) <= Tolerance, "图标水平未居中");
        Assert.True(Math.Abs(report.ButtonCenter.Y - report.IconCenter.Y) <= Tolerance, "图标垂直未居中");
    }

    [Fact]
    public async Task ToolbarButton_Rows32_IconButtonSquare28()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var (window, bar, button) = BuildToolbarBar();
                return new
                {
                    Window = window,
                    BarHeight = bar.Bounds.Height,
                    ButtonWidth = button.Bounds.Width,
                    ButtonHeight = button.Bounds.Height,
                };
            },
            CancellationToken.None);

        Assert.Equal(Tokens.ToolbarRowHeight, report.BarHeight, Tolerance);
        Assert.Equal(ButtonStyles.IconSquare, report.ButtonWidth, Tolerance);
        Assert.Equal(ButtonStyles.IconSquare, report.ButtonHeight, Tolerance);
        Assert.True(Math.Abs(report.ButtonWidth - report.ButtonHeight) <= Tolerance, "工具条图标按钮非方形");
    }

    [Fact]
    public async Task IconHover_AppliesRowHoverBackground()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var (window, button) = BuildIconButton();
                ForcePseudo(button, ":pointerover");
                Dispatcher.UIThread.RunJobs();
                var presenter = Presenter(button);
                return new { Window = window, Background = presenter?.Background, Foreground = button.Foreground };
            },
            CancellationToken.None);

        Assert.True(ReferenceEquals(Palette.RowHover, report.Background), "悬停底色未应用 RowHover 画刷");
        Assert.True(ReferenceEquals(Palette.TextStrong, report.Foreground), "悬停前景未应用 TextStrong 画刷");
    }

    [Fact]
    public async Task IconPressed_AppliesRowSelectedUnfocusedBackground()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var (window, button) = BuildIconButton();
                ForcePseudo(button, ":pressed");
                ForcePseudo(button, ":pointerover");
                Dispatcher.UIThread.RunJobs();
                var presenter = Presenter(button);
                return new { Window = window, Background = presenter?.Background, Foreground = button.Foreground };
            },
            CancellationToken.None);

        Assert.True(ReferenceEquals(Palette.RowSelectedUnfocused, report.Background), "按下底色未应用 RowSelectedUnfocused 画刷");
        Assert.True(ReferenceEquals(Palette.TextStrong, report.Foreground), "按下前景未应用 TextStrong 画刷");
    }

    [Fact]
    public async Task IconDisabled_MutedForeground()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var (window, button) = BuildIconButton();
                button.IsEnabled = false;
                Dispatcher.UIThread.RunJobs();
                return new { Window = window, Foreground = button.Foreground };
            },
            CancellationToken.None);

        Assert.True(ReferenceEquals(Palette.Muted, report.Foreground), "禁用前景未应用 Muted 画刷");
    }

    [Fact]
    public async Task IconButtonNormal_TransparentBackground_TextForeground()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var (window, button) = BuildIconButton();
                return new { Window = window, Background = button.Background, Foreground = button.Foreground };
            },
            CancellationToken.None);

        Assert.True(ReferenceEquals(Brushes.Transparent, report.Background), "常态图标按钮底色应为透明");
        Assert.True(ReferenceEquals(Palette.Text, report.Foreground), "常态图标按钮前景未应用 Text 画刷");
    }

    [Fact]
    public async Task IconHover_AndPressed_BackgroundsAreDistinct()
    {
        var hover = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var (window, button) = BuildIconButton();
                ForcePseudo(button, ":pointerover");
                Dispatcher.UIThread.RunJobs();
                return new { Window = window, Background = button.Background };
            },
            CancellationToken.None);

        var pressed = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var (window, button) = BuildIconButton();
                ForcePseudo(button, ":pressed");
                ForcePseudo(button, ":pointerover");
                Dispatcher.UIThread.RunJobs();
                return new { Window = window, Background = button.Background };
            },
            CancellationToken.None);

        Assert.True(ReferenceEquals(Palette.RowHover, hover.Background), "悬停底色未应用 RowHover 画刷");
        Assert.True(ReferenceEquals(Palette.RowSelectedUnfocused, pressed.Background), "按下底色未应用 RowSelectedUnfocused 画刷");
        Assert.NotEqual(hover.Background, pressed.Background);
    }

    private static (Window Window, Button Button) BuildTextButton()
    {
        var button = new Button
        {
            Content = "Apply",
            VerticalAlignment = VerticalAlignment.Center,
        };
        var window = new Window { Content = button };
        window.Show();
        window.Measure(new Size(220, 44));
        window.Arrange(new Rect(0, 0, 220, 44));
        Dispatcher.UIThread.RunJobs();
        return (window, button);
    }

    private static (Window Window, Button Button) BuildIconButton()
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("check", Tokens.Icon, Palette.Text),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        var window = new Window { Content = button };
        window.Show();
        window.Measure(new Size(44, 44));
        window.Arrange(new Rect(0, 0, 44, 44));
        Dispatcher.UIThread.RunJobs();
        return (window, button);
    }

    private static (Window Window, StackPanel Bar, Button Button) BuildToolbarBar()
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("flash", Tokens.Icon, Palette.Muted),
        };
        var bar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Height = Tokens.ToolbarRowHeight,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { button },
        };
        var window = new Window { Content = bar };
        window.Show();
        window.Measure(new Size(220, Tokens.ToolbarRowHeight));
        window.Arrange(new Rect(0, 0, 220, Tokens.ToolbarRowHeight));
        Dispatcher.UIThread.RunJobs();
        return (window, bar, button);
    }

    private static ContentPresenter? Presenter(Button button) =>
        button.GetVisualDescendants()
            .OfType<ContentPresenter>()
            .FirstOrDefault(presenter => presenter.Name == "PART_ContentPresenter");

    /// <summary>经反射把伪类写到控件的 PseudoClasses 集合，强制渲染悬停/按下视觉态（同自检钩子链路）。</summary>
    private static void ForcePseudo(Control control, string pseudoClass)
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
        ButtonStyles.Register(application);
    }
}
