namespace DataSurf.Core.Results;

/// <summary>
/// WCAG 2.1 相对亮度与对比度比：只做纯数学，不耦合界面画刷。
/// 正文与背景对比度比需 ≥ 4.5:1（AA）；界面构件 ≥ 3:1。
/// </summary>
public static class Contrast
{
    /// <summary>计算两个 sRGB 颜色（0–255 通道）的对比度比，范围 1:1 到 21:1。</summary>
    public static double Ratio(int r1, int g1, int b1, int r2, int g2, int b2)
    {
        var l1 = Luminance(r1, g1, b1);
        var l2 = Luminance(r2, g2, b2);
        var lighter = Math.Max(l1, l2);
        var darker = Math.Min(l1, l2);
        return (lighter + 0.05) / (darker + 0.05);
    }

    /// <summary>sRGB 相对亮度（0–1），通道先做伽马反编码。</summary>
    public static double Luminance(int r, int g, int b)
    {
        var rr = Linear(r / 255.0);
        var gg = Linear(g / 255.0);
        var bb = Linear(b / 255.0);
        return 0.2126 * rr + 0.7152 * gg + 0.0722 * bb;
    }

    private static double Linear(double channel) =>
        channel <= 0.03928 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
}
