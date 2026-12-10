using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 按钮高度体系与纯图标按钮规格：标准文本按钮 28 高 / 最小宽 72，纯图标按钮 28×28 方形居中。
/// 色值全部取自既有 <see cref="Palette"/>，尺寸取自 <see cref="Tokens"/>，不自创数值；
/// 悬停 / 按下 / 禁用态同时覆盖文本按钮与纯图标按钮：文本链挂基类态样式，图标链另有更具体的
/// <c>Class("icon")</c> 选择器叠加，两者画刷取同一批 Palette 实例。
/// 最小宽 72 由本基样式在 <see cref="Button.MinWidthProperty"/> 上强制；纯图标按钮与
/// 对话框链接 / 窄栏图标按钮在各自类样式或实例本地值上让位回 0 / 32，不继承该地板。
/// 状态底色同时刷模板根 Button.Background 与模板内 PART_ContentPresenter：主题模板在悬停态
/// 会用自己的资源覆盖 presenter 底色，单侧设置不一定落盘（同对话框 dlg-icon 链路）。
/// </summary>
internal static class ButtonStyles
{
    /// <summary>标准文本按钮高度（与 <see cref="Tokens.ButtonHeight"/> 同一口径）。</summary>
    internal const double ButtonHeight = Tokens.ButtonHeight;

    /// <summary>纯图标按钮方形边长（与 <see cref="Tokens.ButtonIconSquare"/> 同一口径）。</summary>
    internal const double IconSquare = Tokens.ButtonIconSquare;

    /// <summary>标准文本按钮最小宽度（与 <see cref="Tokens.ButtonMinWidth"/> 同一口径）。</summary>
    internal const double MinWidth = Tokens.ButtonMinWidth;

    /// <summary>已挂载布局样式的应用实例；换实例时再挂一次，避免同一实例重复叠加。</summary>
    private static Application? _owner;

    /// <summary>
    /// 把按钮规格挂到应用样式链上。产品在 XAML 加载之后调用一次；
    /// 无头测试在挂载主题之后调用同一注册器，保证两套环境读到同一套画刷。
    /// </summary>
    /// <param name="application">当前应用实例。</param>
    public static void Register(Application application)
    {
        if (ReferenceEquals(_owner, application))
        {
            return;
        }

        // 标准文本按钮：28 高、最小宽 72、左右 12 内边距；前景取 Text 画刷。
        application.Styles.Add(new Style(x => x.OfType<Button>())
        {
            Setters =
            {
                new Setter(Button.MinHeightProperty, Tokens.ButtonHeight),
                new Setter(Button.MinWidthProperty, Tokens.ButtonMinWidth),
                new Setter(Button.PaddingProperty, new Thickness(Tokens.ButtonHorizontalPadding, 0)),
                new Setter(Button.ForegroundProperty, Palette.Text),
            },
        });

        // 文本按钮悬停：RowHover 浅底、TextStrong 前景；底色同时刷模板根与 PART_ContentPresenter，
        // 脱离窗口离屏渲染时 ContentPresenter 自身背景不一定落盘，模板根背景兜底。
        application.Styles.Add(new Style(
            x => x.OfType<Button>().Class(":pointerover")
                .Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"))
        {
            Setters = { new Setter(ContentPresenter.BackgroundProperty, Palette.RowHover) },
        });
        application.Styles.Add(new Style(x => x.OfType<Button>().Class(":pointerover"))
        {
            Setters =
            {
                new Setter(Button.BackgroundProperty, Palette.RowHover),
                new Setter(Button.ForegroundProperty, Palette.TextStrong),
            },
        });

        // 文本按钮按下：RowSelectedUnfocused 柔选底、TextStrong 前景。
        application.Styles.Add(new Style(
            x => x.OfType<Button>().Class(":pressed")
                .Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"))
        {
            Setters = { new Setter(ContentPresenter.BackgroundProperty, Palette.RowSelectedUnfocused) },
        });
        application.Styles.Add(new Style(x => x.OfType<Button>().Class(":pressed"))
        {
            Setters =
            {
                new Setter(Button.BackgroundProperty, Palette.RowSelectedUnfocused),
                new Setter(Button.ForegroundProperty, Palette.TextStrong),
            },
        });

        // 文本按钮禁用：前景弱化到 Muted。主题在模板 presenter / TextBlock 上挂了半透明白前景，
        // 只设按钮根 Foreground 透不下去，presenter 与内容 TextBlock 一并接 Muted 画刷。
        application.Styles.Add(new Style(x => x.OfType<Button>().Class(":disabled"))
        {
            Setters = { new Setter(Button.ForegroundProperty, Palette.Muted) },
        });
        application.Styles.Add(new Style(
            x => x.OfType<Button>().Class(":disabled")
                .Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"))
        {
            Setters = { new Setter(ContentPresenter.ForegroundProperty, Palette.Muted) },
        });
        application.Styles.Add(new Style(
            x => x.OfType<Button>().Class(":disabled").Descendant().OfType<TextBlock>())
        {
            Setters = { new Setter(TextBlock.ForegroundProperty, Palette.Muted) },
        });

        // 纯图标按钮：28×28 方形、内容居中、透明底无边框；最小宽让位给方形边长。
        application.Styles.Add(new Style(x => x.OfType<Button>().Class("icon"))
        {
            Setters =
            {
                new Setter(Button.WidthProperty, Tokens.ButtonIconSquare),
                new Setter(Button.HeightProperty, Tokens.ButtonIconSquare),
                new Setter(Button.MinWidthProperty, 0.0),
                new Setter(Button.PaddingProperty, new Thickness(0)),
                new Setter(Button.BackgroundProperty, Brushes.Transparent),
                new Setter(Button.BorderThicknessProperty, new Thickness(0)),
                new Setter(Button.HorizontalContentAlignmentProperty, HorizontalAlignment.Center),
                new Setter(Button.VerticalContentAlignmentProperty, VerticalAlignment.Center),
            },
        });

        // 悬停：RowHover 浅底、TextStrong 前景；底色同时刷模板根与 PART_ContentPresenter，
        // 脱离窗口离屏渲染时 ContentPresenter 自身背景不一定落盘，模板根背景兜底。
        application.Styles.Add(new Style(
            x => x.OfType<Button>().Class("icon").Class(":pointerover")
                .Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"))
        {
            Setters = { new Setter(ContentPresenter.BackgroundProperty, Palette.RowHover) },
        });
        application.Styles.Add(new Style(x => x.OfType<Button>().Class("icon").Class(":pointerover"))
        {
            Setters =
            {
                new Setter(Button.BackgroundProperty, Palette.RowHover),
                new Setter(Button.ForegroundProperty, Palette.TextStrong),
            },
        });

        // 按下：RowSelectedUnfocused 柔选底、TextStrong 前景。
        application.Styles.Add(new Style(
            x => x.OfType<Button>().Class("icon").Class(":pressed")
                .Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"))
        {
            Setters = { new Setter(ContentPresenter.BackgroundProperty, Palette.RowSelectedUnfocused) },
        });
        application.Styles.Add(new Style(x => x.OfType<Button>().Class("icon").Class(":pressed"))
        {
            Setters =
            {
                new Setter(Button.BackgroundProperty, Palette.RowSelectedUnfocused),
                new Setter(Button.ForegroundProperty, Palette.TextStrong),
            },
        });

        // 禁用：前景弱化到 Muted。
        application.Styles.Add(new Style(x => x.OfType<Button>().Class("icon").Class(":disabled"))
        {
            Setters = { new Setter(Button.ForegroundProperty, Palette.Muted) },
        });

        _owner = application;
    }
}
