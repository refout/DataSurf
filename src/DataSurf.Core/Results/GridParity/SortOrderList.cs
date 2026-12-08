namespace DataSurf.Core.Results.GridParity;

/// <summary>
/// 把一次排序触发落成 ORDER BY 列序。叠加、同列翻转、图标裸点整体替换三种口径集中在这里，
/// 界面层只负责取列名和修饰键，不再各自实现一份。
/// </summary>
public static class SortOrderList
{
    /// <summary>
    /// 按触发来源算出新的 ORDER BY 列序：<see cref="SortTriggerKind.ReplaceClick"/> 整份替换成该列，
    /// 其余来源在该列已存在时原地改方向、不存在时追加到末尾。
    /// </summary>
    /// <param name="current">当前 ORDER BY 列序，按生效先后排列。</param>
    /// <param name="column">本次触发所在的列名。</param>
    /// <param name="requestedDescending">触发时请求的方向。</param>
    /// <param name="kind">触发来源，决定同列是否翻转以及是否清掉其它列。</param>
    public static IReadOnlyList<(string Column, bool Descending)> Apply(
        IReadOnlyList<(string Column, bool Descending)> current,
        string column,
        bool requestedDescending,
        SortTriggerKind kind)
    {
        var list = current.ToList();
        var existing = list.FindIndex(order =>
            order.Column.Equals(column, StringComparison.OrdinalIgnoreCase));
        bool? currentDescending = existing >= 0 ? list[existing].Descending : null;
        var resolved = SortToggle.Resolve(currentDescending, requestedDescending, kind);

        if (kind == SortTriggerKind.ReplaceClick)
        {
            return new[] { (column, resolved) };
        }

        if (existing >= 0)
        {
            list[existing] = (column, resolved);
        }
        else
        {
            list.Add((column, resolved));
        }

        return list;
    }

    /// <summary>
    /// 计算某条排序在列头指示槽上应显示的级别号。口径对齐 DataGrip 2026.3 实拍
    /// （capture-report-20261208.md §1）：排序键数为 1 时只画方向箭头、不画级别号；
    /// 键数 ≥ 2 时按 ORDER BY 位置从 1 开始编号（首列 1、次列 2……）。
    /// </summary>
    /// <param name="orders">当前 ORDER BY 列序，按生效先后排列。</param>
    /// <param name="index">该列在 <paramref name="orders"/> 中的位置（从 0 起）。</param>
    /// <returns>应画的级别号；单键排序或位置越界时返回 null，表示不画级别号。</returns>
    public static int? LevelNumber(IReadOnlyList<(string Column, bool Descending)> orders, int index)
    {
        if (orders.Count < 2 || index < 0 || index >= orders.Count)
        {
            return null;
        }

        return index + 1;
    }
}
