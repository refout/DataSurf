namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 界面用的字号、间距、圆角、图标号与按钮规格。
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
    /// <summary>界面图标方框边长（DIP）：16×16，在 24px 行高与 28px 按钮内居中。</summary>
    public const double IconSize = 16;

    /// <summary>兼容别名：同 <see cref="IconSize"/>。</summary>
    public const double Icon = IconSize;

    // 按钮
    /// <summary>标准文本按钮高度（对话框页脚、列表操作、浏览按钮）。</summary>
    public const double ButtonHeight = 28;

    /// <summary>纯图标按钮方形边长（工具条 / 表头 / 菜单内图标按钮）。</summary>
    public const double ButtonIconSquare = 28;

    /// <summary>标准文本按钮最小宽度。</summary>
    public const double ButtonMinWidth = 72;

    /// <summary>标准文本按钮左右内边距。</summary>
    public const double ButtonHorizontalPadding = 12;

    // 页签
    /// <summary>页签行高（DIP）：28，与既有页签 MinHeight 同一口径。</summary>
    public const double TabHeight = 28;

    /// <summary>页签关闭钮点击热区边长（DIP）：不小于 16×16。</summary>
    public const double TabCloseHotSize = 16;

    /// <summary>页签关闭钮视觉图标边长（DIP）：12，居中于 16×16 热区内。</summary>
    public const double TabCloseIconSize = 12;

    /// <summary>单个页签最大宽度（DIP）：超出后标题省略截断。</summary>
    public const double TabMaxWidth = 168;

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
