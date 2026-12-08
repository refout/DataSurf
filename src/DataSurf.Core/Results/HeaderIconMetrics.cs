namespace DataSurf.Core.Results;

/// <summary>
/// 结果网格表头排序标记与筛选漏斗的几何口径：纯数值常量与布局计算，不耦合画刷、控件或 Avalonia 类型。
/// 基准坐标空间为 12×12 方框（100% 缩放），桌面层按缩放系数重排后再生成矢量路径；
/// 图标高度不得超过列名文字（13px）。
/// 漏斗口径取自 DataGrip 安装包 `intellij.database.jar` 内 `icons/funnel-gray.svg` /
/// `icons/funnel-hover.svg` / `icons/funnel-selected.svg`（16×16 viewBox，填充剪影、无 stroke）。
/// </summary>
public static class HeaderIconMetrics
{
    /// <summary>列名文字字号基数（DIP）。</summary>
    public const double HeaderLabelFontSize = 13;

    /// <summary>排序箭头 / 未排序槽 / 漏斗的基准方框边长（DIP）。</summary>
    public const double IconBoxSize = 12;

    /// <summary>漏斗源 SVG 视框边长（16×16 真实图标），渲染时由 12×12 方框等比拉伸。</summary>
    public const double FunnelSourceViewBoxSize = 16;

    /// <summary>漏斗距列名右缘的间距（DIP）。</summary>
    public const double FunnelLabelGap = 6;

    /// <summary>漏斗未激活态填充不透明度（取自 funnel-gray.svg fill-opacity 0.5）。</summary>
    public const double FunnelIdleOpacity = 0.5;

    /// <summary>漏斗悬停态填充不透明度（取自 funnel-hover.svg fill-opacity 0.9）。</summary>
    public const double FunnelHoverOpacity = 0.9;

    /// <summary>漏斗筛选生效态填充不透明度（取自 funnel-selected.svg，不透明度 1.0）。</summary>
    public const double FunnelActiveOpacity = 1.0;

    /// <summary>漏斗悬停浅底圆角半径（DIP）。</summary>
    public const double FunnelHoverCornerRadius = 2;

    /// <summary>未排序槽单枚小三角宽度（DIP）；未取到对应 SVG / 反编译常量，分值待实拍复核（见 PR 未证实清单）。</summary>
    public const double IdleTriangleWidth = 5;

    /// <summary>未排序槽单枚小三角高度（DIP）；未取到对应 SVG / 反编译常量，分值待实拍复核。</summary>
    public const double IdleTriangleHeight = 4.5;

    /// <summary>未排序槽上下两枚三角的间距（DIP）；未取到对应 SVG / 反编译常量，分值待实拍复核。</summary>
    public const double IdleTriangleGap = 1;

    /// <summary>未排序槽整体前景透明度（0–1）；未取到对应 SVG / 反编译常量，分值待实拍复核。</summary>
    public const double IdleOpacity = 0.30;

    /// <summary>多键排序级别号与箭头的间距（DIP）。</summary>
    public const double LevelNumberGap = 2;

    /// <summary>级别号字号基数（DIP）：跟随列名字号，不单独放大。</summary>
    public const double LevelNumberFontSize = HeaderLabelFontSize;

    /// <summary>判断给定宽高是否落在图标基准方框内（含边界、非负）。</summary>
    public static bool FitsIconBox(double width, double height) =>
        width >= 0d && height >= 0d && width <= IconBoxSize && height <= IconBoxSize;

    /// <summary>未排序槽两枚三角在 12×12 方框内的居中布局（基准 DIP）。</summary>
    public static (Box Up, Box Down) IdleTriangleLayout()
    {
        var totalHeight = IdleTriangleHeight * 2d + IdleTriangleGap;
        var top = (IconBoxSize - totalHeight) / 2d;
        var left = (IconBoxSize - IdleTriangleWidth) / 2d;
        var up = new Box(left, top, IdleTriangleWidth, IdleTriangleHeight);
        var down = new Box(left, top + IdleTriangleHeight + IdleTriangleGap, IdleTriangleWidth, IdleTriangleHeight);
        return (up, down);
    }

    /// <summary>基准坐标系下的轴对齐矩形（纯数值，避免 Core 依赖 Avalonia.Rect）。</summary>
    public readonly record struct Box(double X, double Y, double Width, double Height);
}
