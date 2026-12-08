using DataSurf.Core.Sql;

namespace DataSurf.Desktop.Schema.Editor.Table;

internal sealed partial class TableDocument
{
    /// <summary>按当前行数上限重新载入第一页数据。</summary>
    public Task ReloadAsync() => LoadAsync(_rowLimit);

    /// <summary>点列头按该列回库排序，Shift 追加为多列；只改 ORDER BY，条件保持原样。</summary>
    private async Task SortByColumnAsync(int index, bool append, bool? descending = null)
    {
        var names = _grid.ColumnNames;
        if (index < 0 || index >= names.Count)
        {
            return;
        }

        var name = names[index];
        var existing = _orders.FindIndex(order => order.Column.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (existing >= 0)
        {
            _orders.RemoveAt(existing);
        }

        // 三态循环：升序 → 降序 → 不排序；Shift 追加多列；优先级按点击先后。
        var next = GridQueryBuilder.NextOrder(_orders, name, append);
        _orders.Clear();
        _orders.AddRange(next);

        _orderByClause = string.Empty;
        _offset = 0;
        _orderBy.Text = string.Join(", ", _orders.Select(order => Quote(order.Column) + (order.Descending ? " desc" : " asc")));
        await ReloadAsync();
    }

    /// <summary>ORDER BY 条直接录入整份列序：替换既有排序，条件保持原样并重载第一页。</summary>
    private async Task ApplyOrdersAsync(IReadOnlyList<(string Column, bool Descending)> orders)
    {
        _orders.Clear();
        _orders.AddRange(orders);
        _orderByClause = string.Empty;
        _offset = 0;
        _orderBy.Text = string.Join(", ", _orders.Select(order => Quote(order.Column) + (order.Descending ? " desc" : " asc")));
        await ReloadAsync();
    }

    /// <summary>清除全部回库排序，回到主键/原始行序并重载第一页。</summary>
    private async Task ClearSortAsync()
    {
        _orders.Clear();
        _orderByClause = string.Empty;
        _offset = 0;
        _orderBy.Text = string.Empty;
        await ReloadAsync();
    }

    /// <summary>自检：列头点击的回库排序。</summary>
    internal Task DebugSortColumnAsync(int column) => SortByColumnAsync(column, false);
}
