using System.Globalization;
using Avalonia.Controls;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    public void MoveColumnToEdge(bool last)
    {
        var column = CurrentColumnIndex;
        if (column < 0)
        {
            StatusRequested?.Invoke("先定位到列");
            return;
        }

        MoveColumn(column, last ? _grid.Columns.Count - 1 : 0);
        _grid.CurrentColumn = _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == column);
        StatusRequested?.Invoke(last ? "已移到最后一列" : "已移到第一列");
    }

    public void FreezeColumns(int count)
    {
        _grid.FrozenColumnCount = Math.Clamp(count, 0, _grid.Columns.Count);
        StatusRequested?.Invoke(count == 0 ? "已取消冻结" : "已冻结前 " + count + " 列");
    }

    public void SetColumnWidth(double width)
    {
        foreach (var column in _grid.Columns)
        {
            column.Width = new DataGridLength(width);
        }

        StatusRequested?.Invoke("列宽已设为 " + width.ToString("0", CultureInfo.InvariantCulture));
    }

    public void SetRowHeight(double height)
    {
        RowHeight = height;
        ApplyDensity();
        StatusRequested?.Invoke("行高已设为 " + height.ToString("0", CultureInfo.InvariantCulture));
    }

    public void ShowOnlyCurrentColumn()
    {
        var current = CurrentColumnIndex;
        if (current < 0)
        {
            StatusRequested?.Invoke("先定位到列");
            return;
        }

        foreach (var column in _grid.Columns)
        {
            column.IsVisible = column.Tag is int tag && tag == current;
        }

        StatusRequested?.Invoke("只显示当前列");
    }

    public void HideColumnsBeforeCurrent()
    {
        var current = CurrentColumnIndex;
        if (current < 0)
        {
            StatusRequested?.Invoke("先定位到列");
            return;
        }

        foreach (var column in _grid.Columns)
        {
            if (column.Tag is int tag && tag < current)
            {
                column.IsVisible = false;
            }
        }

        StatusRequested?.Invoke("已隐藏当前列左侧");
    }

    public void HideColumnsAfterCurrent()
    {
        var current = CurrentColumnIndex;
        if (current < 0)
        {
            StatusRequested?.Invoke("先定位到列");
            return;
        }

        foreach (var column in _grid.Columns)
        {
            if (column.Tag is int tag && tag > current)
            {
                column.IsVisible = false;
            }
        }

        StatusRequested?.Invoke("已隐藏当前列右侧");
    }

    public void InvertSelection()
    {
        var selected = _grid.SelectedItems?.OfType<DataRow>().ToHashSet() ?? new HashSet<DataRow>();
        _grid.SelectedItems?.Clear();
        foreach (var row in _rows.Where(row => !selected.Contains(row)))
        {
            _grid.SelectedItems?.Add(row);
        }

        StatusRequested?.Invoke("已反向选择");
    }

    public void SelectRowsByParity(bool even)
    {
        _grid.SelectedItems?.Clear();
        for (var index = 0; index < _rows.Count; index++)
        {
            if ((index % 2 == 0) == even)
            {
                _grid.SelectedItems?.Add(_rows[index]);
            }
        }

        StatusRequested?.Invoke(even ? "已选偶数行" : "已选奇数行");
    }

    public void SelectEdgeRows(bool last, int count)
    {
        _grid.SelectedItems?.Clear();
        var start = last ? Math.Max(0, _rows.Count - count) : 0;
        var end = last ? _rows.Count : Math.Min(_rows.Count, count);
        for (var index = start; index < end; index++)
        {
            _grid.SelectedItems?.Add(_rows[index]);
        }

        StatusRequested?.Invoke((last ? "已选后 " : "已选前 ") + Math.Max(0, end - start) + " 行");
    }

    public void GoToExtremeValue(bool max)
    {
        var column = CurrentOutputColumn;
        if (column < 0 || _rows.Count == 0)
        {
            StatusRequested?.Invoke("先定位到有结果的列");
            return;
        }

        var best = -1;
        object? bestValue = null;
        for (var index = 0; index < _rows.Count; index++)
        {
            var value = _rows[index].Current(column);
            if (value is null or DBNull)
            {
                continue;
            }

            if (best < 0)
            {
                best = index;
                bestValue = value;
                continue;
            }

            var compared = CompareValues(value, bestValue);
            if ((max && compared > 0) || (!max && compared < 0))
            {
                best = index;
                bestValue = value;
            }
        }

        if (best < 0)
        {
            StatusRequested?.Invoke("当前列没有可比较的值");
            return;
        }

        _grid.SelectedIndex = best;
        _grid.CurrentColumn = _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == column);
        _grid.ScrollIntoView(_rows[best], _grid.CurrentColumn!);
        StatusRequested?.Invoke((max ? "最大值" : "最小值") + "：第 " + _rows[best].Number + " 行");
    }

    public string ExtremeValueText(bool max)
    {
        var column = CurrentOutputColumn;
        if (column < 0 || _rows.Count == 0)
        {
            return string.Empty;
        }

        object? best = null;
        foreach (var row in _rows)
        {
            var value = row.Current(column);
            if (value is null or DBNull)
            {
                continue;
            }

            if (best is null)
            {
                best = value;
                continue;
            }

            var compared = CompareValues(value, best);
            if ((max && compared > 0) || (!max && compared < 0))
            {
                best = value;
            }
        }

        return best is null ? string.Empty : Format(best);
    }

    public string DimensionStatus()
    {
        var total = _result?.Rows.Count ?? 0;
        return "可见 " + _rows.Count + " / 共 " + total + " 行 · " + (_result?.Columns.Count ?? 0) + " 列";
    }

    internal string DebugBulkGrid()
    {
        if (_rows.Count == 0)
        {
            return "NO_ROWS";
        }

        _grid.SelectedIndex = 0;
        _grid.CurrentColumn = _grid.Columns.FirstOrDefault();
        MoveColumnToEdge(true);
        var moved = DisplayPosition(0);
        FreezeColumns(Math.Min(2, _grid.Columns.Count));
        var frozen = _grid.FrozenColumnCount;
        SetColumnWidth(120);
        ShowOnlyCurrentColumn();
        var visible = _grid.Columns.Count(column => column.IsVisible);
        ShowAllColumns();
        InvertSelection();
        var selected = _grid.SelectedItems?.Count ?? 0;
        SelectRowsByParity(true);
        var even = _grid.SelectedItems?.Count ?? 0;
        SelectEdgeRows(false, 2);
        var edge = _grid.SelectedItems?.Count ?? 0;
        GoToExtremeValue(true);
        var extreme = ExtremeValueText(true);
        return "MOVE=" + moved + " FREEZE=" + frozen + " ONLY=" + visible +
               " SELECT=" + selected + "/" + even + "/" + edge +
               " MAX=" + extreme + " DIM=" + DimensionStatus();
    }
}
