using Avalonia.Media;

namespace DataSurf.Desktop;

/// <summary>
/// 配色集中在一处。原型稿用的是 JetBrains 深色系，这里按同一套取色，
/// 后面换主题只改这一张表，不在各处散落色值。
/// </summary>
internal static class Palette
{
    public static readonly IBrush Background = Brush("#1e1f22");
    public static readonly IBrush Surface = Brush("#2b2d30");
    public static readonly IBrush SurfaceAlt = Brush("#26282e");
    public static readonly IBrush Toolbar = Brush("#2b2d30");
    public static readonly IBrush Border = Brush("#393b40");
    public static readonly IBrush BorderSoft = Brush("#303236");
    public static readonly IBrush Text = Brush("#dfe1e5");
    public static readonly IBrush Muted = Brush("#8b95a1");
    public static readonly IBrush Faint = Brush("#6f737a");
    public static readonly IBrush Accent = Brush("#3574f0");
    public static readonly IBrush AccentSoft = Brush("#2e436e");
    public static readonly IBrush Error = Brush("#f75464");
    public static readonly IBrush Warning = Brush("#d9a13b");
    public static readonly IBrush Success = Brush("#62b543");

    // 编辑器取色
    public static readonly IBrush Code = Brush("#bcbec4");
    public static readonly IBrush Keyword = Brush("#cf8e6d");
    public static readonly IBrush String = Brush("#6aab73");
    public static readonly IBrush Number = Brush("#2aacb8");
    public static readonly IBrush Comment = Brush("#7a7e85");
    public static readonly IBrush Identifier = Brush("#c77dbb");
    public static readonly IBrush GutterBackground = Brush("#26282e");

    public const string MonoFont = "Cascadia Mono, JetBrains Mono, Consolas, Menlo, monospace";

    public static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex));
}
