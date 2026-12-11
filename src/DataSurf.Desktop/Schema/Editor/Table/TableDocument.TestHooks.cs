using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Core.Editing;
using DataSurf.Desktop.Localization;
using DataSurf.Desktop.Schema.Tree.Completion;
using DataSurf.Editor;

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

    /// <summary>自检用：绕过会话加载，直接把结果集喂给结果网格（补全候选断言用）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetResultForTest(QueryResult result) => _grid.SetResult(result);

    /// <summary>自检回读：按给定文本走全局筛选框补全闭包（读当前结果集，未做前缀过滤）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<CompletionItem> BuildGlobalCandidatesForTest(string text) => BuildGlobalCandidates(text);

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

    /// <summary>切语言后无条件重设数据操作与事务按钮文案。</summary>
    internal void RefreshLanguage()
    {
        _showSql.Content = Ui.T("View SQL");
        _commitEdit.Content = Ui.T("Commit");
        _discardEdit.Content = Ui.T("Discard");
        _txCommit.Content = Ui.T("Commit Transaction");
        _txRollback.Content = Ui.T("Rollback Transaction");
    }

    /// <summary>自检回读：查看 SQL 按钮文案。</summary>
    internal string ViewSqlButtonForTest => _showSql.Content?.ToString() ?? string.Empty;

    /// <summary>自检回读：提交按钮文案。</summary>
    internal string CommitButtonForTest => _commitEdit.Content?.ToString() ?? string.Empty;

    /// <summary>自检回读：放弃按钮文案。</summary>
    internal string DiscardButtonForTest => _discardEdit.Content?.ToString() ?? string.Empty;

    /// <summary>自检回读：提交事务按钮文案。</summary>
    internal string CommitTxButtonForTest => _txCommit.Content?.ToString() ?? string.Empty;

    /// <summary>自检回读：回滚事务按钮文案。</summary>
    internal string RollbackTxButtonForTest => _txRollback.Content?.ToString() ?? string.Empty;

}
