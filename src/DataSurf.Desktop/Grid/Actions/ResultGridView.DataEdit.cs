using DataSurf.Abstractions;
using DataSurf.Core.Editing;
using DataSurf.Core.Results;

namespace DataSurf.Desktop.Grid.View;

/// <summary>
/// 数据编辑高级：批量修改、选区聚合、网格内转置视图。纯界面协同，DML 规划与聚合口径都在 Core 层。
/// </summary>
internal sealed partial class ResultGridView
{
    private QueryResult? _originalForTranspose;

    /// <summary>当前是否处于转置视图。</summary>
    public bool IsTransposed { get; private set; }

    /// <summary>批量改动落表结果：改动格数与状态说明。</summary>
    public sealed record BulkApplyResult(int Changed, string Message);

    /// <summary>
    /// 对当前选区（当前列）按口径批量写入待提交改动；不直接执行 DML，提交仍走现有预览/提交链路。
    /// </summary>
    public BulkApplyResult ApplyBulkEdit(BulkEditMode mode, object? argument)
    {
        var result = _result;
        var column = CurrentOutputColumn;
        if (result is null || column < 0)
        {
            return new BulkApplyResult(0, "未定位到可编辑列");
        }

        var selected = SelectedRowIndexes;
        var rows = selected
            .Where(index => index >= 0 && index < _rows.Count)
            .Select(index => _rows[index].Values)
            .ToList();
        if (rows.Count == 0)
        {
            return new BulkApplyResult(0, "没有选中行");
        }

        var changes = BulkEditPlanner.Plan(rows, column, mode, argument);
        foreach (var change in changes)
        {
            if (change.RowIndex >= 0 && change.RowIndex < _rows.Count)
            {
                SetCellValue(change.RowIndex, column, change.Value);
            }
        }

        StatusRequested?.Invoke("批量改动 " + changes.Count + " 格，待提交");
        return new BulkApplyResult(changes.Count, "已生成待提交改动");
    }

    internal BulkApplyResult ApplyBulkEditForTest(BulkEditMode mode, object? argument, int column)
    {
        var result = _result;
        if (result is null || column < 0)
        {
            return new BulkApplyResult(0, "未定位到可编辑列");
        }

        var rows = BulkRowIndexes()
            .Select(index => _rows[index].Values)
            .ToList();
        if (rows.Count == 0)
        {
            return new BulkApplyResult(0, "没有选中行");
        }

        var changes = BulkEditPlanner.Plan(rows, column, mode, argument);
        foreach (var change in changes)
        {
            if (change.RowIndex >= 0 && change.RowIndex < _rows.Count)
            {
                SetCellValue(change.RowIndex, column, change.Value);
            }
        }

        return new BulkApplyResult(changes.Count, "已生成待提交改动");
    }

    /// <summary>
    /// 批量/聚合作用域：有多选行时只取选中行；没有显式多选时覆盖全部可见行（与聚合条默认口径一致）。
    /// </summary>
    private List<int> BulkRowIndexes()
    {
        var multi = _grid.SelectedItems?
            .OfType<DataRow>()
            .Select(row => _rows.IndexOf(row))
            .Where(index => index >= 0)
            .ToList();
        if (multi is { Count: > 1 })
        {
            return multi;
        }

        return Enumerable.Range(0, _rows.Count).ToList();
    }

    /// <summary>当前选区在当前列上的聚合；未定位列时返回空统计。</summary>
    public AggregateStats SelectionAggregate()
    {
        var column = CurrentOutputColumn;
        return AggregateForColumn(column);
    }

    internal AggregateStats AggregateForColumn(int column)
    {
        var result = _result;
        if (result is null || column < 0)
        {
            return AggregateStats.Empty;
        }

        var values = BulkRowIndexes()
            .Select(index => _rows[index].Current(column))
            .ToList();
        return ValueAggregates.Compute(values, Format);
    }

    /// <summary>切换转置视图：原列名成为首列，原每行成为一列；再点一次还原。转置模型上沿用现有排序与导出。</summary>
    public void ToggleTranspose()
    {
        if (IsTransposed)
        {
            var original = _originalForTranspose;
            _originalForTranspose = null;
            IsTransposed = false;
            if (original is not null)
            {
                SetResult(original);
            }

            StatusRequested?.Invoke("已还原原始视图");
            return;
        }

        var source = _result;
        if (source is null || source.Columns.Count == 0 || source.Rows.Count == 0)
        {
            StatusRequested?.Invoke("当前结果集为空，无法转置");
            return;
        }

        _originalForTranspose = source;
        var transposed = BuildTransposedResult(source);
        IsTransposed = true;
        SetResult(transposed);
        StatusRequested?.Invoke(
            "转置视图：" + transposed.Columns.Count + " 列 × " + transposed.Rows.Count + " 行");
    }

    private static QueryResult BuildTransposedResult(QueryResult source)
    {
        var matrix = TransposeMatrix.Transpose(source.Columns, source.Rows);
        var headers = TransposeMatrix.Headers(source.Columns, source.Rows.Count);
        var columns = new List<ColumnInfo>(headers.Count);
        for (var index = 0; index < headers.Count; index++)
        {
            columns.Add(new ColumnInfo(headers[index], "text", true, index));
        }

        var rows = matrix.Select(item => item.ToArray()).ToArray();
        return new QueryResult(columns, rows, source.AffectedRows, source.Elapsed, "转置视图", source.Truncated);
    }
}
