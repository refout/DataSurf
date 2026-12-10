using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 分割条与浮层圆角阴影规格：分割条常态取 <see cref="Palette.Border"/>、悬停取
/// <see cref="Palette.RowHover"/>，拖动热区不小于 4px；浮层圆角取 <see cref="Tokens.RadiusBrand"/>，
/// 阴影偏移 / 模糊取间距 token，颜色沿用 QuickDoc 浮层既有黑阴影。
/// 色值全部取自既有 <see cref="Palette"/>，尺寸取自 <see cref="Tokens"/>，不自创数值。
/// </summary>
internal static class SplitterStyles
{
    /// <summary>分割条拖动热区宽度（DIP）：水平分割取 Height，垂直分割取 Width。</summary>
    internal const double HotZone = Tokens.Space2;

    /// <summary>浮层圆角半径（DIP）：与既有 QuickDoc / Toast 浮层 4px 口径一致。</summary>
    internal const double OverlayRadius = Tokens.RadiusBrand;

    /// <summary>浮层阴影 Y 偏移（DIP）。</summary>
    internal const double ShadowOffsetY = Tokens.Space2;

    /// <summary>浮层阴影模糊半径（DIP）。</summary>
    internal const double ShadowBlur = Tokens.Space5;

    /// <summary>浮层阴影颜色：90 透明度黑，与 QuickDocPanel 既有阴影同一档。</summary>
    internal static readonly Color ShadowColor = Color.FromArgb(90, 0, 0, 0);

    /// <summary>已挂载样式的应用实例；换实例时再挂一次，避免同一实例重复叠加。</summary>
    private static Application? _owner;

    /// <summary>
    /// 把分割条常态 / 悬停画刷挂到应用样式链上。产品在 XAML 加载之后调用一次；
    /// 无头测试在挂载主题之后调用同一注册器，保证两套环境读到同一套画刷。
    /// </summary>
    /// <param name="application">当前应用实例。</param>
    public static void Register(Application application)
    {
        if (ReferenceEquals(_owner, application))
        {
            return;
        }

        // 常态：Border 分隔底色。
        application.Styles.Add(new Style(x => x.OfType<GridSplitter>())
        {
            Setters = { new Setter(GridSplitter.BackgroundProperty, Palette.Border) },
        });

        // 悬停：RowHover 悬停底色，与菜单 / 图标按钮同一套悬停画刷。
        application.Styles.Add(new Style(x => x.OfType<GridSplitter>().Class(":pointerover"))
        {
            Setters = { new Setter(GridSplitter.BackgroundProperty, Palette.RowHover) },
        });

        _owner = application;
    }

    /// <summary>
    /// 给分割条挂上拖动热区宽度；方向按 <see cref="GridSplitter.ResizeDirection"/>
    /// 取 Height（Rows）或 Width（Columns），同时压住主题默认的 6px 最小尺寸。
    /// 常态 / 悬停画刷由 <see cref="Register"/> 挂的样式链提供，这里不本地赋值，
    /// 否则本地值优先级会压过悬停伪类样式。
    /// </summary>
    /// <param name="splitter">待装配的分割条。</param>
    public static GridSplitter ApplyResultSplitter(GridSplitter splitter)
    {
        if (splitter.ResizeDirection == GridResizeDirection.Columns)
        {
            splitter.Width = HotZone;
            splitter.MinWidth = HotZone;
        }
        else
        {
            splitter.Height = HotZone;
            splitter.MinHeight = HotZone;
        }

        return splitter;
    }

    /// <summary>给浮层 Border 套上统一圆角与投影阴影。</summary>
    /// <param name="border">浮层容器。</param>
    public static void ApplyOverlay(Border border)
    {
        border.CornerRadius = new CornerRadius(OverlayRadius);
        border.BoxShadow = new BoxShadows(new BoxShadow
        {
            OffsetX = 0,
            OffsetY = ShadowOffsetY,
            Blur = ShadowBlur,
            Color = ShadowColor,
        });
    }
}
