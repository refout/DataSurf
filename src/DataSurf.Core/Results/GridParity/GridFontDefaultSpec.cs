using System.Globalization;

namespace DataSurf.Core.Results.GridParity;

/// <summary>
/// DataGrip 2026.3 数据编辑器默认字体参考口径：未勾选「使用自定义字体」时，
/// 字体族 / 字号 / 行高灰显不可编辑。本规格只提供展示值，不参与实际字体切换。
/// </summary>
public static class GridFontDefaultSpec
{
    /// <summary>默认字体族（未勾选自定义字体时的灰显展示值）。</summary>
    public const string Family = "JetBrains Mono";

    /// <summary>默认字号（未勾选自定义字体时的灰显展示值）。</summary>
    public const double Size = 13.0;

    /// <summary>默认行高倍率（未勾选自定义字体时的灰显展示值）。</summary>
    public const double LineHeight = 1.2;

    /// <summary>字体族 + 字号灰显展示值：<c>JetBrains Mono 13</c>。</summary>
    public static string FamilyDisplay =>
        string.Format(CultureInfo.InvariantCulture, "{0} {1:0.#}", Family, Size);

    /// <summary>行高灰显展示值：<c>1.2</c>。</summary>
    public static string LineHeightDisplay =>
        LineHeight.ToString("0.#", CultureInfo.InvariantCulture);
}
