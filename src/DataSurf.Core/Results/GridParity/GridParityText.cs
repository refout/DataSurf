using System.Globalization;
using DataSurf.Core.Localization;

namespace DataSurf.Core.Results.GridParity;

/// <summary>本地筛选浮层的文案、表头与宽度常量，对齐 DataGrip 2026.3 实拍。</summary>
public static class FilterPopupSpec
{
    /// <summary>浮层宽度（px）。</summary>
    public const double Width = 210;

    /// <summary>值列表头文案。</summary>
    public static string ValueHeader => Locale.Get("Grid Filter Popup Value Header");

    /// <summary>计数列表头文案。</summary>
    public static string CountHeader => Locale.Get("Grid Filter Popup Count Header");

    /// <summary>未勾选任何值时的底部提示。</summary>
    public static string SelectHint => Locale.Get("Grid Filter Popup Select Hint");

    /// <summary>浮层标题：<c>&lt;列名&gt; 的本地筛选器</c>。</summary>
    public static string Title(string column) => string.Format(Locale.Get("Grid Filter Popup Title"), column);

    /// <summary>筛选后命中行计数文案：<c>匹配数 N</c>。</summary>
    public static string Matched(int count) =>
        string.Format(Locale.Get("Grid Filter Popup Matched"), count.ToString(CultureInfo.InvariantCulture));
}

/// <summary>ORDER BY 顶部条与列头标签的文案口径。</summary>
public static class OrderByLabel
{
    /// <summary>单列标签：升序 <c>amount</c>，降序 <c>amount DESC</c>。</summary>
    public static string Render(string column, bool descending) =>
        descending ? column + " " + Locale.Get("Grid Order By Descending Token") : column;
}

/// <summary>右下浮动胶囊与底部状态栏 SUM 文本格式。</summary>
public static class GridStatusText
{
    /// <summary>行计数药丸第一段文本：<c>N 行</c>；▾ 与 ⋮ 是独立控件段，不写进文本。</summary>
    public static string Pill(int rows) =>
        string.Format(Locale.Get("Grid Row Pill"), rows.ToString(CultureInfo.InvariantCulture));

    /// <summary>状态栏右侧：<c>SUM: &lt;和&gt;  &lt;单元&gt; 个单元  &lt;行&gt; 行</c>。</summary>
    public static string Sum(string? sum, int cells, int rows) =>
        string.Format(
            Locale.Get("Grid Status Sum"),
            string.IsNullOrWhiteSpace(sum) ? "0" : sum,
            cells.ToString(CultureInfo.InvariantCulture),
            rows.ToString(CultureInfo.InvariantCulture));
}

/// <summary>选中行目标配色，与桌面 <c>Palette</c> 对齐；供对比度核算与回归断言。</summary>
public static class ParityColors
{
    /// <summary>浅色主题选中行底色。</summary>
    public const string LightSelected = "#A6D2FF";

    /// <summary>深色主题选中行底色。</summary>
    public const string DarkSelected = "#214283";
}

/// <summary>选中列（列级高亮）的 class 名、配色与透明度规格。</summary>
public static class ColumnSelectionSpec
{
    /// <summary>选中列单元格与表头挂载的 class 名。</summary>
    public const string Class = "column-selected";

    /// <summary>浅色主题选中列底色。</summary>
    public const string LightFill = "#A6D2FF";

    /// <summary>深色主题选中列底色。</summary>
    public const string DarkFill = "#214283";

    /// <summary>列底色不透明度（0~1）。</summary>
    public const double Opacity = 0.4;
}

/// <summary>顶部 ORDER BY 条文案规格。</summary>
public static class OrderBarSpec
{
    /// <summary>条目标题前缀。</summary>
    public static string Prefix => Locale.Get("Grid Order Bar Prefix");

    /// <summary>清除排序按钮图标。</summary>
    public const string ClearGlyph = "✕";

    /// <summary>清除排序按钮无障碍名。</summary>
    public static string ClearAccessibleName => Locale.Get("Grid Order Clear Accessible Name");
}

/// <summary>Core 层文案取串入口；薄包装 <see cref="LocalizationService"/>，与桌面 <c>Ui.T</c> 同源。</summary>
internal static class Locale
{
    /// <summary>取 canonical key 对应当前语言文案；缺失时由服务回退 en-US / key 本身。</summary>
    public static string Get(string key) => LocalizationService.Instance.Get(key);
}
