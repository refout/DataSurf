using System.Globalization;

namespace DataSurf.Core.Results;

/// <summary>
/// 结果网格每页行数的预设与解析。0 表示不分页（DataGrip 的 All），
/// 与视图层 PageSize &lt;= 0 的既有不分页路径对齐。
/// </summary>
public static class GridPageSize
{
    /// <summary>不分页哨兵值：选中 All 后走既有不分页分支。</summary>
    public const int All = 0;

    /// <summary>自定义输入允许的最大行数；挡住离谱输入把分页页码算爆。</summary>
    public const int MaxCustom = 1_000_000;

    /// <summary>分页工具条 Page Size 下拉的预设行数；All 由 <see cref="All"/> 单独表示。</summary>
    public static readonly IReadOnlyList<int> Presets = [1, 4, 10, 100, 500, 1000];

    /// <summary>
    /// 解析分页大小文本：All（大小写不敏感）→ 0；正整数按原值；
    /// 空串、非数字、0、负数、超上限一律返回 false，调用方保留当前值不改写。
    /// </summary>
    public static bool TryParse(string? raw, out int pageSize)
    {
        pageSize = All;
        var text = (raw ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return false;
        }

        if (text.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            return false;
        }

        if (value < 1 || value > MaxCustom)
        {
            return false;
        }

        pageSize = value;
        return true;
    }

    /// <summary>当前值是否落在预设列表里；不在列表且非 All 时下拉回显 Custom。</summary>
    public static bool IsPreset(int pageSize) => pageSize == All || Presets.Contains(pageSize);
}
