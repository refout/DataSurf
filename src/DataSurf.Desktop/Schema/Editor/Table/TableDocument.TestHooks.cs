using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Core.Editing;
using DataSurf.Desktop.Schema.Tree.Completion;

namespace DataSurf.Desktop.Schema.Editor.Table;

internal sealed partial class TableDocument : UserControl
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal string LastSqlForTest => _lastSql;

    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task SetWhereForTestAsync(string where)
    {
        _where.Text = where;
        _whereClause = where.Trim();
        _offset = 0;
        await ReloadAsync();
        Console.WriteLine("WHERE=" + _whereClause + " ROWS=" + (_lastResult?.Rows.Count ?? 0) + " SUMMARY=" + _summary.Text);
    }

    /// <summary>自检用：直接写入筛选词。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetFilterForTest(string text) => _filter.Text = text;

    /// <summary>自检回读：结果网格本地筛选框，补全浮层状态只读断言用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal FilterCompletionBox FilterBoxForTest => _filter;

    /// <summary>自检用：双击第 column 列，模拟外键跳转。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateCellForTest(int column)
    {
        _grid.SelectRow(0);
        OnCellActivated(column);
    }

    /// <summary>自检用：按表结构直接插一行（复用工具条“插入行”的同一套 InsertPlanner 链路）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task<bool> DebugInsertRowForTestAsync(IReadOnlyList<CellChange> values)
    {
        if (_columns.Count == 0)
        {
            return false;
        }

        await ApplyInsertAsync(values);
        return !(_summary.Text ?? string.Empty).Contains("失败", StringComparison.OrdinalIgnoreCase);
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<ForeignKeyInfo> ForeignKeysForTest => _foreignKeys;

}
