using Avalonia.Media;

namespace DataSurf.Desktop;

/// <summary>
/// 配色集中在一处。数值不是凭感觉调的：用 craft-anything 抓到本机 DataGrip 2026.2 的窗口，
/// 按区域取众数得到——顶栏与状态栏 #26282C，内容区与面板 #191A1C，
/// 选中页签 #233558 且顶边 #2D4981。换主题只改这张表。
/// </summary>
internal static class Palette
{
    public static readonly IBrush Background = Brush("#191A1C");
    public static readonly IBrush Surface = Brush("#191A1C");
    public static readonly IBrush SurfaceAlt = Brush("#1E1F23");
    public static readonly IBrush Toolbar = Brush("#26282C");
    public static readonly IBrush Border = Brush("#2F3136");
    public static readonly IBrush BorderSoft = Brush("#26282C");
    public static readonly IBrush Text = Brush("#C5C8CE");
    public static readonly IBrush TextStrong = Brush("#DFE1E5");
    public static readonly IBrush Muted = Brush("#9A9EA6");
    public static readonly IBrush Faint = Brush("#6E7278");
    public static readonly IBrush RowNumber = Brush("#5C6066");
    public static readonly IBrush Accent = Brush("#3574F0");

    /// <summary>执行键的绿：DataGrip 抓图像素 #4B7D4F，深底上略提一档到 #4E8C57 才不糊。</summary>
    public static readonly IBrush Run = Brush("#4E8C57");

    /// <summary>待提交的单元格修改。DataGrip 的“已改未提交”就是这档偏黄的绿。</summary>
    public static readonly IBrush Edit = Brush("#62B543");
    public static readonly IBrush AccentSoft = Brush("#233558");
    public static readonly IBrush AccentEdge = Brush("#2D4981");

    /// <summary>选中的文档页签：比内容区亮一档，比强调色淡，和 DataGrip 的选中页签同一观感。</summary>
    public static readonly IBrush TabActive = Brush("#2B2D30");
    public static readonly IBrush TabHover = Brush("#232528");
    public static readonly IBrush Error = Brush("#DB5C5C");
    public static readonly IBrush Warning = Brush("#D6AE58");
    public static readonly IBrush Success = Brush("#5FAF5F");

    // 编辑器取色（Darcula 2026 的实测近似值）
    public static readonly IBrush Code = Brush("#BCBEC4");
    public static readonly IBrush Keyword = Brush("#CF8E6D");
    public static readonly IBrush String = Brush("#6AAB73");
    public static readonly IBrush Number = Brush("#2AACB8");
    public static readonly IBrush Comment = Brush("#7A7E85");
    public static readonly IBrush Identifier = Brush("#C77DBB");
    public static readonly IBrush GutterBackground = Brush("#191A1C");

    public const string MonoFont = "Cascadia Mono, JetBrains Mono, Consolas, Menlo, monospace";

    public static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex));
}
