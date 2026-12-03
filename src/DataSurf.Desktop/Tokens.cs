namespace DataSurf.Desktop;

/// <summary>
/// 组件尺度的 token 层。配色在 <see cref="Palette"/>（原语），这里放像素：
/// 字号、控件高度、间距、圆角、图标。
///
/// 规则（改界面时先看这里，别直接写数字）：
/// 1. 字号只有三档：11 辅助、12 次要、13 正文。DataGrip 默认就是 13，界面与编辑器同档。
/// 2. 间距只用 2/4/6/8/12/16。出现 5、7、9、10 这类值说明在凭手感调。
/// 3. 控件高度只有 24/26/28/30，结构性高度是 41 顶栏、24 状态栏。
/// 4. 圆角 3，只有品牌方块用 4。
/// 这是 craft-anything 抓 DataGrip 实测后倒推出来的刻度，不要为了单个控件破例。
/// </summary>
internal static class Tokens
{
    // 字号
    public const double FontTiny = 11;
    public const double FontSmall = 12;
    public const double FontBase = 13;

    // 间距
    public const double Space1 = 2;
    public const double Space2 = 4;
    public const double Space3 = 6;
    public const double Space4 = 8;
    public const double Space5 = 12;
    public const double Space6 = 16;

    // 高度
    public const double ControlSmall = 24;
    public const double Control = 26;
    public const double Tab = 28;
    public const double Toolbar = 30;
    public const double Header = 41;
    public const double Status = 24;

    // 圆角
    public const double Radius = 3;
    public const double RadiusBrand = 4;

    // 图标
    public const double Icon = 15;
    public const double IconSmall = 14;

    // 结果网格
    public const double GridRow = 24;
    public const double GridHeader = 26;
    public const double GridGutter = 44;
}
