using Avalonia.Media;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 配色集中在一处，两套值共用同一批画刷实例，切主题时改颜色而不是重建控件。
/// 深色取自本机 DataGrip 2026.2 窗口的实测区域众数，浅色按同样的层级关系配对。
/// </summary>
internal static class Palette
{
    public static readonly SolidColorBrush Background = Brush("#191A1C");
    public static readonly SolidColorBrush Surface = Brush("#191A1C");
    public static readonly SolidColorBrush SurfaceAlt = Brush("#1E1F23");
    public static readonly SolidColorBrush Toolbar = Brush("#26282C");
    public static readonly SolidColorBrush Border = Brush("#2F3136");
    public static readonly SolidColorBrush BorderSoft = Brush("#26282C");
    public static readonly SolidColorBrush Text = Brush("#C5C8CE");
    public static readonly SolidColorBrush TextStrong = Brush("#DFE1E5");
    public static readonly SolidColorBrush Muted = Brush("#9A9EA6");
    public static readonly SolidColorBrush Faint = Brush("#6E7278");
    public static readonly SolidColorBrush RowNumber = Brush("#5C6066");
    public static readonly SolidColorBrush Accent = Brush("#3574F0");
    public static readonly SolidColorBrush Run = Brush("#4E8C57");
    public static readonly SolidColorBrush Edit = Brush("#62B543");
    public static readonly SolidColorBrush AccentSoft = Brush("#233558");
    public static readonly SolidColorBrush AccentEdge = Brush("#2D4981");
    public static readonly SolidColorBrush TabActive = Brush("#2B2D30");
    public static readonly SolidColorBrush TabHover = Brush("#232528");
    public static readonly SolidColorBrush RowSelected = Brush("#214283");
    public static readonly SolidColorBrush RowSelectedUnfocused = Brush("#26303D");
    public static readonly SolidColorBrush RowHover = Brush("#232528");

    /// <summary>选中页签 pill 底色（主题分列：浅 <see cref="PillSelectedBackground"/> 取 DG 实拍 #E3EBFE，深取蓝系 #2459C4）。</summary>
    public static readonly SolidColorBrush PillSelectedBackground = Brush("#2459C4");

    /// <summary>选中页签文字前景（浅色近黑、深色近白），与 <see cref="PillSelectedBackground"/> 对比度 ≥4.5:1。</summary>
    public static readonly SolidColorBrush PillSelectedForeground = Brush("#FFFFFF");

    /// <summary>选中页签图标前景（浅色强调蓝 #3383D8、深色近白浅蓝）。</summary>
    public static readonly SolidColorBrush PillSelectedIcon = Brush("#FFFFFF");
    public static readonly SolidColorBrush Error = Brush("#DB5C5C");
    public static readonly SolidColorBrush Warning = Brush("#D6AE58");
    public static readonly SolidColorBrush Success = Brush("#5FAF5F");
    public static readonly SolidColorBrush Code = Brush("#BCBEC4");
    public static readonly SolidColorBrush Keyword = Brush("#CF8E6D");
    public static readonly SolidColorBrush String = Brush("#6AAB73");
    public static readonly SolidColorBrush Number = Brush("#2AACB8");
    public static readonly SolidColorBrush Comment = Brush("#7A7E85");
    public static readonly SolidColorBrush Identifier = Brush("#C77DBB");
    public static readonly SolidColorBrush GutterBackground = Brush("#191A1C");
    public static readonly SolidColorBrush CurrentLineBackground = Brush("#1E1F23");
    public static readonly SolidColorBrush IndentGuide = Brush("#2F3136");

    public const string MonoFont = "Cascadia Mono, JetBrains Mono, Consolas, Menlo, monospace";

    /// <summary>当前是不是深色，界面按它决定图标与菜单勾选状态。</summary>
    public static bool IsDark { get; private set; } = true;

    /// <summary>切主题：只改画刷颜色，已建好的控件跟着重绘。</summary>
    public static void Apply(bool dark)
    {
        IsDark = dark;
        var c = dark ? Dark : Light;

        Background.Color = c.Background;
        Surface.Color = c.Surface;
        SurfaceAlt.Color = c.SurfaceAlt;
        Toolbar.Color = c.Toolbar;
        Border.Color = c.Border;
        BorderSoft.Color = c.BorderSoft;
        Text.Color = c.Text;
        TextStrong.Color = c.TextStrong;
        Muted.Color = c.Muted;
        Faint.Color = c.Faint;
        RowNumber.Color = c.RowNumber;
        Accent.Color = c.Accent;
        Run.Color = c.Run;
        Edit.Color = c.Edit;
        AccentSoft.Color = c.AccentSoft;
        AccentEdge.Color = c.AccentEdge;
        TabActive.Color = c.TabActive;
        TabHover.Color = c.TabHover;
        RowSelected.Color = c.RowSelected;
        RowSelectedUnfocused.Color = c.RowSelectedUnfocused;
        RowHover.Color = c.RowHover;

        // 选中页签 pill：浅色照 DG 实拍（#E3EBFE 底 / 近黑字 / #3383D8 图标）；深色深底浅字，
        // 白字对 #2459C4 对比度 6.36 ≥4.5:1。
        var pill = dark
            ? (Background: Color.Parse("#2459C4"), Foreground: Color.Parse("#FFFFFF"), Icon: Color.Parse("#DCE9FF"))
            : (Background: Color.Parse("#E3EBFE"), Foreground: Color.Parse("#000000"), Icon: Color.Parse("#3383D8"));
        PillSelectedBackground.Color = pill.Background;
        PillSelectedForeground.Color = pill.Foreground;
        PillSelectedIcon.Color = pill.Icon;
        Error.Color = c.Error;
        Warning.Color = c.Warning;
        Success.Color = c.Success;
        Code.Color = c.Code;
        Keyword.Color = c.Keyword;
        String.Color = c.String;
        Number.Color = c.Number;
        Comment.Color = c.Comment;
        Identifier.Color = c.Identifier;
        GutterBackground.Color = c.GutterBackground;
        CurrentLineBackground.Color = c.CurrentLineBackground;
        IndentGuide.Color = c.IndentGuide;
    }

    private static SolidColorBrush Brush(string hex) => new(Color.Parse(hex));

    private static readonly Scheme Dark = new(
        Color.Parse("#191A1C"),
        Color.Parse("#191A1C"),
        Color.Parse("#1E1F23"),
        Color.Parse("#26282C"),
        Color.Parse("#2F3136"),
        Color.Parse("#26282C"),
        Color.Parse("#C5C8CE"),
        Color.Parse("#DFE1E5"),
        Color.Parse("#9A9EA6"),
        Color.Parse("#6E7278"),
        Color.Parse("#5C6066"),
        Color.Parse("#3574F0"),
        Color.Parse("#4E8C57"),
        Color.Parse("#62B543"),
        Color.Parse("#233558"),
        Color.Parse("#2D4981"),
        Color.Parse("#2B2D30"),
        Color.Parse("#232528"),
        Color.Parse("#214283"),
        Color.Parse("#26303D"),
        Color.Parse("#232528"),
        Color.Parse("#DB5C5C"),
        Color.Parse("#D6AE58"),
        Color.Parse("#5FAF5F"),
        Color.Parse("#BCBEC4"),
        Color.Parse("#CF8E6D"),
        Color.Parse("#6AAB73"),
        Color.Parse("#2AACB8"),
        Color.Parse("#7A7E85"),
        Color.Parse("#C77DBB"),
        Color.Parse("#26282D"),
        Color.Parse("#272930"),
        Color.Parse("#33363C"));

    private static readonly Scheme Light = new(
        Color.Parse("#FFFFFF"),
        Color.Parse("#FFFFFF"),
        Color.Parse("#F6F7F9"),
        Color.Parse("#E9EAEE"),
        Color.Parse("#DDE1E6"),
        Color.Parse("#E8EAED"),
        Color.Parse("#2B2F36"),
        Color.Parse("#16191D"),
        Color.Parse("#5F6672"),
        Color.Parse("#8A9099"),
        Color.Parse("#9AA0A8"),
        Color.Parse("#2F6FEB"),
        Color.Parse("#3B7A44"),
        Color.Parse("#2F8F3F"),
        Color.Parse("#E3EDFD"),
        Color.Parse("#C7D9F7"),
        Color.Parse("#FFFFFF"),
        Color.Parse("#EDEFF2"),
        Color.Parse("#A6D2FF"),
        Color.Parse("#EAF3FF"),
        Color.Parse("#F2F6FC"),
        Color.Parse("#C0392B"),
        Color.Parse("#A66B00"),
        Color.Parse("#2E7D32"),
        Color.Parse("#24292F"),
        Color.Parse("#0033B3"),
        Color.Parse("#067D17"),
        Color.Parse("#1750EB"),
        Color.Parse("#8C8C8C"),
        Color.Parse("#871094"),
        Color.Parse("#ECEEF1"),
        Color.Parse("#EBF0F6"),
        Color.Parse("#DDE1E6"));

    private sealed record Scheme(
        Color Background,
        Color Surface,
        Color SurfaceAlt,
        Color Toolbar,
        Color Border,
        Color BorderSoft,
        Color Text,
        Color TextStrong,
        Color Muted,
        Color Faint,
        Color RowNumber,
        Color Accent,
        Color Run,
        Color Edit,
        Color AccentSoft,
        Color AccentEdge,
        Color TabActive,
        Color TabHover,
        Color RowSelected,
        Color RowSelectedUnfocused,
        Color RowHover,
        Color Error,
        Color Warning,
        Color Success,
        Color Code,
        Color Keyword,
        Color String,
        Color Number,
        Color Comment,
        Color Identifier,
        Color GutterBackground,
        Color CurrentLineBackground,
        Color IndentGuide);
}
