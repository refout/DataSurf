using Avalonia.Media;
using DataSurf.Core.Results;

namespace DataSurf.Desktop.Grid.Export;

/// <summary>
/// 差异三重标识配色：新增 / 删除 / 修改 各一种颜色、一个图标、一段文字；浅深两套取值，
/// 正文颜色对背景对比度按 WCAG AA ≥ 4.5:1，数值可回读供自检核对。
/// </summary>
internal static class DiffColors
{
    private static readonly (Color Dark, Color Light) Red = (Color.Parse("#DB5C5C"), Color.Parse("#C0392B"));
    private static readonly (Color Dark, Color Light) Green = (Color.Parse("#5FAF5F"), Color.Parse("#2E7D32"));
    private static readonly (Color Dark, Color Light) Amber = (Color.Parse("#D6AE58"), Color.Parse("#8A5A00"));

    /// <summary>差异类型对应的前景色（随当前主题）。</summary>
    public static IBrush Foreground(DiffKind kind) => new SolidColorBrush(ResolveColor(kind));

    /// <summary>差异文字标签：新增 / 删除 / 修改。</summary>
    public static string Label(DiffKind kind) => kind switch
    {
        DiffKind.RightOnly => "新增",
        DiffKind.LeftOnly => "删除",
        _ => "修改",
    };

    /// <summary>差异图标语义名（映射到 <see cref="Icons"/>）。</summary>
    public static string Icon(DiffKind kind) => kind switch
    {
        DiffKind.RightOnly => "plus",
        DiffKind.LeftOnly => "minus",
        _ => "flash",
    };

    /// <summary>该类型前景色对当前背景的对比度比。</summary>
    public static double ContrastRatio(DiffKind kind)
    {
        var fg = ResolveColor(kind);
        var bg = Palette.Background.Color;
        return Contrast.Ratio(fg.R, fg.G, fg.B, bg.R, bg.G, bg.B);
    }

    /// <summary>三套标识在当前主题下的最低对比度比，自检回读。</summary>
    public static double MinContrast() =>
        Math.Min(
            Math.Min(ContrastRatio(DiffKind.LeftOnly), ContrastRatio(DiffKind.RightOnly)),
            ContrastRatio(DiffKind.Changed));

    private static Color ResolveColor(DiffKind kind)
    {
        var pair = kind switch
        {
            DiffKind.RightOnly => Green,
            DiffKind.LeftOnly => Red,
            _ => Amber,
        };
        return Palette.IsDark ? pair.Dark : pair.Light;
    }
}
