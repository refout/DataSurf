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
}
