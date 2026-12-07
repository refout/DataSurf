using System.Globalization;
using DataSurf.Abstractions;
using DataSurf.Core.Sql;

namespace DataSurf.Desktop.Schema.Editor.Table;

internal sealed partial class TableDocument
{
    /// <summary>按当前行数上限重新载入第一页数据。</summary>
    public Task ReloadAsync() => LoadAsync(_rowLimit);

    /// <summary>按 limit/offset 翻页；负方向到第一页为止。</summary>
    private async Task LoadPageAsync(int direction)
    {
        var next = _offset + direction * Math.Max(1, _rowLimit);
        if (next < 0)
        {
            return;
        }

        _offset = next;
        await LoadAsync(_rowLimit);
    }

    internal async Task<string> DebugPageAsync(int direction)
    {
        await LoadPageAsync(direction);
        var first = _lastResult is { Rows.Count: > 0 } loaded && loaded.Rows[0].Length > 0
            ? loaded.Rows[0][0]?.ToString() ?? "null"
            : "-";
        return "PAGE offset=" + _offset + " rows=" + (_lastResult?.Rows.Count ?? 0)
               + " first=" + first
               + " prev=" + (_prev.IsEnabled ? 1 : 0) + " label=" + _pageLabel.Text;
    }

    /// <summary>跳到指定页，页码从 1 开始；非法页码不动。</summary>
    private async Task GoToPageAsync(int page)
    {
        if (page < 1)
        {
            return;
        }

        _offset = (page - 1) * Math.Max(1, _rowLimit);
        await LoadAsync(_rowLimit);
    }

    private void UpdatePageLabel()
    {
        var page = _offset / Math.Max(1, _rowLimit) + 1;
        _pageLabel.Text = _totalRows is { } total
            ? "第 " + page + " 页 · 共 " + total + " 行"
            : "第 " + page + " 页";
    }

    private string CountSql() =>
        "select count(*) from " + Qualified(_schema, _table)
        + (string.IsNullOrEmpty(_whereClause) ? string.Empty : " where " + _whereClause) + ";";

    private async Task<long?> CountRowsAsync(bool showStatus)
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        _countCancel = cancel;
        _countRows.Content = "取消统计";
        try
        {
            var result = await _session.ExecuteAsync(CountSql(), cancel.Token);
            if (result.Rows.Count == 0 || result.Rows[0].Length == 0)
            {
                return _totalRows;
            }

            var total = System.Convert.ToInt64(result.Rows[0][0], CultureInfo.InvariantCulture);
            _totalRows = total;
            UpdatePageLabel();
            _lastPage.IsEnabled = _offset + (_lastResult?.Rows.Count ?? 0) < total;
            _more.IsVisible = _lastPage.IsEnabled && (_lastResult?.Rows.Count ?? 0) >= _rowLimit;
            if (showStatus)
            {
                StatusSink?.Invoke("总行数 " + total);
            }

            return total;
        }
        catch (OperationCanceledException)
        {
            StatusSink?.Invoke("统计总行数已取消或超过 20 秒");
            return null;
        }
        catch (ProviderException ex)
        {
            StatusSink?.Invoke("统计总行数失败：" + ex.Message);
            return null;
        }
        finally
        {
            _countCancel = null;
            _countRows.Content = "总行数";
        }
    }

    private async Task GoToLastPageAsync()
    {
        var total = _totalRows ?? await CountRowsAsync(showStatus: false);
        if (total is not { } known || known <= 0)
        {
            if (total == 0)
            {
                await GoToPageAsync(1);
            }

            return;
        }

        _offset = (int)((known - 1) / Math.Max(1, _rowLimit) * Math.Max(1, _rowLimit));
        await LoadAsync(_rowLimit);
    }

    internal async Task<string> DebugCountAsync()
    {
        var total = await CountRowsAsync(showStatus: false);
        return "COUNT total=" + (total?.ToString(CultureInfo.InvariantCulture) ?? "-") + " label=" + _pageLabel.Text;
    }

    internal async Task<string> DebugLastPageAsync()
    {
        await GoToLastPageAsync();
        return "LASTPAGE offset=" + _offset + " rows=" + (_lastResult?.Rows.Count ?? 0)
               + " more=" + (_more.IsVisible ? 1 : 0) + " label=" + _pageLabel.Text;
    }

    internal async Task<string> DebugPageToAsync(int page)
    {
        await GoToPageAsync(page);
        return "GOTOPAGE page=" + page + " offset=" + _offset
               + " rows=" + (_lastResult?.Rows.Count ?? 0) + " label=" + _pageLabel.Text;
    }

    /// <summary>筛选生效时在统计前补“x / y 行”，清空后回到原始统计。</summary>
    /// <summary>点列头按该列回库排序，Shift 追加为多列；只改 ORDER BY，条件保持原样。</summary>
    private async Task SortByColumnAsync(int index, bool append, bool? descending = null)
    {
        var names = _grid.ColumnNames;
        if (index < 0 || index >= names.Count)
        {
            return;
        }

        var name = names[index];
        if (descending.HasValue)
        {
            var existing = _orders.FindIndex(order => order.Column.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0)
            {
                _orders[existing] = (name, descending.Value);
            }
            else
            {
                _orders.Add((name, descending.Value));
            }
        }
        else
        {
            // 三态循环：升序 → 降序 → 不排序；Shift 追加多列，优先级按点击先后。
            var next = GridQueryBuilder.NextOrder(_orders, name, append);
            _orders.Clear();
            _orders.AddRange(next);
        }

        _orderByClause = string.Empty;
        _offset = 0;
        _totalRows = null;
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
        _totalRows = null;
        _orderBy.Text = string.Join(", ", _orders.Select(order => Quote(order.Column) + (order.Descending ? " desc" : " asc")));
        await ReloadAsync();
    }

    /// <summary>清除全部回库排序，回到主键/原始行序并重载第一页。</summary>
    private async Task ClearSortAsync()
    {
        _orders.Clear();
        _orderByClause = string.Empty;
        _offset = 0;
        _totalRows = null;
        _orderBy.Text = string.Empty;
        await ReloadAsync();
    }

    /// <summary>自检：列头点击的回库排序。</summary>
    internal Task DebugSortColumnAsync(int column) => SortByColumnAsync(column, false);

    /// <summary>自检：点「取更多」升一档并重载。</summary>
    internal async Task DebugTakeMoreAsync()
    {
        if (!_more.IsVisible)
        {
            Console.WriteLine("MORE=HIDDEN ROWS=" + (_lastResult is null ? 0 : _lastResult.Rows.Count) + " LIMIT=" + _rowLimit);
            return;
        }

        _limit.SelectedIndex++;
        await Task.Delay(1200);
        Console.WriteLine("MORE=ROWS " + (_lastResult is null ? 0 : _lastResult.Rows.Count) + " LIMIT=" + _rowLimit + " VISIBLE_MORE=" + _more.IsVisible + " SUMMARY=" + _summary.Text);
    }
}
