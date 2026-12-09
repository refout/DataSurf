namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 界面用的字号、间距、圆角和图标号。控件高度不在这里，由各控件按内容决定。
/// 字号三档：11 px 辅助、12 px 次要、13 px 正文；间距只用 2/4/6/8/12/16 px；圆角只用 Radius。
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
    public const double Icon = 16;
    public const double IconSmall = 14;

    /// <summary>编辑器上方工具条整行高度：数据源胶囊/事务键 24px，上下各留 4px。</summary>
    public const double ToolbarRowHeight = 32;

    /// <summary>工具条内数据源胶囊/事务键高度（24px，嵌在 32px 行内上下各 4px）。</summary>
    public const double ToolbarControlHeight = 24;

    // 编辑器边栏
    /// <summary>书签边栏宽度（圆点槽位）。</summary>
    public const double EditorBookmarkMarginWidth = 10;

    /// <summary>折叠边栏宽度（折叠标记槽位）。</summary>
    public const double EditorFoldingMarginWidth = 13;
}
