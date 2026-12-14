namespace DataSurf.Core.Results;

/// <summary>
/// 结果网格表头排序标记与筛选漏斗的几何 / 不透明度口径：纯数值常量，不耦合画刷、控件或 Avalonia 类型。
/// 基准坐标空间为 12×12 方框（100% 缩放），桌面层按缩放系数重排；图标高度不得超过列名文字（13px）。
/// 字形本身统一走 FluentIcons（见桌面层 <c>Icons</c> 封装），这里只保留间距、方框与三档不透明度等数值口径。
/// DataGrip jar 内漏斗 SVG（16×16 viewBox、填充剪影无 stroke、不透明度 0.5 / 0.9 / 1.0）的取证事实
/// 归档于 <c>docs/decompile/icons.md</c>，代码侧不内嵌 SVG 路径资源。
/// </summary>
public static class HeaderIconMetrics
{
    /// <summary>列名文字字号基数（DIP）。</summary>
    public const double HeaderLabelFontSize = 13;

    /// <summary>排序箭头 / 未排序槽 / 漏斗的基准方框边长（DIP）。方框只定点击热区与留白，不再等于字形字号。</summary>
    public const double IconBoxSize = 12;

    /// <summary>
    /// 排序箭头 / 漏斗 Fluent 字形的字号（DIP）。Fluent 字形在 em 框内留有内部留白，
    /// 字号取方框的约 1.33 倍，使 100% 缩放下可见墨迹高度 ≥10px；离屏渲染实测口径见表头图标无头测试。
    /// </summary>
    public const double IconGlyphFontSize = 16;

    /// <summary>漏斗距列名右缘的间距（DIP）。</summary>
    public const double FunnelLabelGap = 6;

    /// <summary>
    /// 漏斗未激活态填充不透明度。DG 2026.3 浅色列头带实测漏斗墨迹 12×13、灰度 112；
    /// 本侧漏斗底色取 <c>Palette.Muted</c>（#5F6672，灰度 101），叠加 0.93 后合成灰度 111，
    /// 与 DG 同坐标实拍一致（0.50 时合成灰度 174，肉眼明显偏淡）。
    /// </summary>
    public const double FunnelIdleOpacity = 0.93;

    /// <summary>漏斗悬停态填充不透明度：悬停只在底色上叠 <see cref="FunnelHoverCornerRadius"/> 圆角浅底，漏斗本身取满不透明度。</summary>
    public const double FunnelHoverOpacity = 1.0;

    /// <summary>漏斗筛选生效态填充不透明度（取自 funnel-selected.svg，不透明度 1.0）。</summary>
    public const double FunnelActiveOpacity = 1.0;

    /// <summary>漏斗悬停浅底圆角半径（DIP）。</summary>
    public const double FunnelHoverCornerRadius = 2;

    /// <summary>
    /// 未排序槽整体前景透明度（0–1）；双箭头占位按此弱化常显。
    /// 实拍依据：DataGrip 2026.3 浅色 100% 列头带（<c>dg2026.3_grid_sort_none_light_100.png</c>，1564×777）
    /// 未排序双箭头两段各 6×3、合成灰度 110；本侧取 <c>Palette.Text</c>（#2B2F36），按字形覆盖率折算
    /// 叠 0.81 后合成灰度 110，与 DG 同坐标实测一致（0.30 时合成灰度 193、0.70 时 130，均偏淡）。
    /// </summary>
    public const double IdleOpacity = 0.81;

    /// <summary>多键排序级别号与箭头的间距（DIP）。</summary>
    public const double LevelNumberGap = 2;

    /// <summary>级别号字号基数（DIP）：跟随列名字号，不单独放大。</summary>
    public const double LevelNumberFontSize = HeaderLabelFontSize;

    /// <summary>判断给定宽高是否落在图标基准方框内（含边界、非负）。</summary>
    public static bool FitsIconBox(double width, double height) =>
        width >= 0d && height >= 0d && width <= IconBoxSize && height <= IconBoxSize;
}
