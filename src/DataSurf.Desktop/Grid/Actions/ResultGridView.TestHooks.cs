using DataSurf.Core.Editing;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    // 仅供测试/自检使用：产品代码不得调用。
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

}
