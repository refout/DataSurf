namespace DataSurf.Desktop;

/// <summary>
/// 只放"Fluent 不管的那部分"：字号、间距、圆角、图标号。
///
/// 高度一律不在这里定义——顶栏、页签条、工具条、状态栏、表格行高都交给 FluentAvalonia
/// 的控件自己决定（控件多高、行多高，由库的模板说了算）。要改密度就换主题，不在这里改数字。
///
/// 规则（改界面时先看这里，别直接写数字）：
/// 1. 字号三档：11 辅助、12 次要、13 正文。
/// 2. 间距只用 2/4/6/8/12/16。出现 5、7、9、10 这类值说明在凭手感调。
/// 3. 圆角只用 Radius，品牌方块用 RadiusBrand。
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

    // 圆角
    public const double Radius = 3;
    public const double RadiusBrand = 4;

    // 图标
    public const double Icon = 15;
    public const double IconSmall = 14;
}
