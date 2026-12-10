using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 页签专属样式：关闭钮 16×16 点击热区（图标 12px 居中）、悬停 / 按下态与溢出下拉钮规格。
/// 色值全部取自既有 <see cref="Palette"/>，尺寸取自 <see cref="Tokens"/>，不自创数值；
/// 不改动 <see cref="MenuStyles"/> / <see cref="ButtonStyles"/> 既有口径。
/// 状态底色同时刷模板根 Button.Background 与 PART_ContentPresenter：主题模板在悬停态
/// 会用自己的资源覆盖 presenter 底色，单侧设置不一定落盘（同 icon 按钮链路）。
/// </summary>
internal static class TabStyles
{
    /// <summary>页签行高（与 <see cref="Tokens.TabHeight"/> 同一口径）。</summary>
    internal const double RowHeight = Tokens.TabHeight;

    /// <summary>关闭钮点击热区边长（与 <see cref="Tokens.TabCloseHotSize"/> 同一口径）。</summary>
    internal const double CloseHotSize = Tokens.TabCloseHotSize;

    /// <summary>关闭钮视觉图标边长（与 <see cref="Tokens.TabCloseIconSize"/> 同一口径）。</summary>
    internal const double CloseIconSize = Tokens.TabCloseIconSize;

    /// <summary>单页签最大宽度（与 <see cref="Tokens.TabMaxWidth"/> 同一口径）。</summary>
    internal const double MaxWidth = Tokens.TabMaxWidth;

    /// <summary>已挂载布局样式的应用实例；换实例时再挂一次，避免同一实例重复叠加。</summary>
    private static Application? _owner;

    /// <summary>
    /// 把页签规格挂到应用样式链上。产品在 XAML 加载之后调用一次；
    /// 无头测试在挂载主题之后调用同一注册器，保证两套环境读到同一套画刷。
    /// </summary>
    /// <param name="application">当前应用实例。</param>
    public static void Register(Application application)
    {
        if (ReferenceEquals(_owner, application))
        {
            return;
        }

        // 关闭钮：16×16 方形热区、内容居中、透明底无边框；覆盖全局按钮 28 高的默认口径。
        application.Styles.Add(new Style(x => x.OfType<Button>().Class("tab-close"))
        {
            Setters =
            {
                new Setter(Button.WidthProperty, Tokens.TabCloseHotSize),
                new Setter(Button.HeightProperty, Tokens.TabCloseHotSize),
                new Setter(Button.MinWidthProperty, 0.0),
                new Setter(Button.MinHeightProperty, 0.0),
                new Setter(Button.PaddingProperty, new Thickness(0)),
                new Setter(Button.BackgroundProperty, Brushes.Transparent),
                new Setter(Button.BorderThicknessProperty, new Thickness(0)),
                new Setter(Button.HorizontalContentAlignmentProperty, HorizontalAlignment.Center),
                new Setter(Button.VerticalContentAlignmentProperty, VerticalAlignment.Center),
            },
        });

        // 关闭钮悬停：TabHover 浅底、TextStrong 前景。
        application.Styles.Add(new Style(
            x => x.OfType<Button>().Class("tab-close").Class(":pointerover")
                .Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"))
        {
            Setters = { new Setter(ContentPresenter.BackgroundProperty, Palette.TabHover) },
        });
        application.Styles.Add(new Style(x => x.OfType<Button>().Class("tab-close").Class(":pointerover"))
        {
            Setters =
            {
                new Setter(Button.BackgroundProperty, Palette.TabHover),
                new Setter(Button.ForegroundProperty, Palette.TextStrong),
            },
        });

        // 关闭钮按下：RowSelectedUnfocused 柔选底、TextStrong 前景。
        application.Styles.Add(new Style(
            x => x.OfType<Button>().Class("tab-close").Class(":pressed")
                .Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"))
        {
            Setters = { new Setter(ContentPresenter.BackgroundProperty, Palette.RowSelectedUnfocused) },
        });
        application.Styles.Add(new Style(x => x.OfType<Button>().Class("tab-close").Class(":pressed"))
        {
            Setters =
            {
                new Setter(Button.BackgroundProperty, Palette.RowSelectedUnfocused),
                new Setter(Button.ForegroundProperty, Palette.TextStrong),
            },
        });

        // 溢出下拉钮：28 高、透明底无边框，左右留 4px 内边距。
        application.Styles.Add(new Style(x => x.OfType<Button>().Class("tab-overflow"))
        {
            Setters =
            {
                new Setter(Button.MinHeightProperty, Tokens.TabHeight),
                new Setter(Button.PaddingProperty, new Thickness(Tokens.Space2, 0)),
                new Setter(Button.BackgroundProperty, Brushes.Transparent),
                new Setter(Button.BorderThicknessProperty, new Thickness(0)),
            },
        });

        _owner = application;
    }
}
