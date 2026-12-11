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

    /// <summary>切语言后无条件重设占位符、工具条按钮、ToolTip 与事务标签；数据类文案打开时刷新。</summary>
    internal void RefreshLanguage()
    {
        _showSql.Content = Ui.T("View SQL");
        _commitEdit.Content = Ui.T("Commit");
        _discardEdit.Content = Ui.T("Discard");
        _txCommit.Content = Ui.T("Commit Transaction");
        _txRollback.Content = Ui.T("Rollback Transaction");

        _where.PlaceholderText = Ui.T("Where Placeholder");
        _orderBy.PlaceholderText = Ui.T("Order Placeholder");
        _txLabel.Text = _session.InTransaction ? Ui.T("Tx Manual") : Ui.T("Tx Auto");
        ToolTip.SetTip(_refresh, Ui.T("Reload Data"));
        ToolTip.SetTip(_stop, Ui.T("Stop Reading"));
        ToolTip.SetTip(_history, Ui.T("Where Order History"));
        ToolTip.SetTip(_undo, Ui.T("Undo Cell Edits"));
        ToolTip.SetTip(_redo, Ui.T("Redo Cell Edits"));
        ToolTip.SetTip(_searchButton, Ui.T("Search Current Results"));
        ToolTip.SetTip(_filterButton, Ui.T("Toggle Header Filter"));
        SetTip(_ddlButton, Ui.T("View Table Ddl"));
        ToolTip.SetTip(_showSql, Ui.T("View Executed Select"));
        SetButtonText(_compare, Ui.T("Compare…"));
        SetTip(_compare, Ui.T("Compare With Other Table"));
        SetTip(_exportCsv, Ui.T("Export CSV"));
        SetTip(_exportExcel, Ui.T("Export Excel Workbook"));
        SetTip(_exportSql, Ui.T("Export Insert Statement"));
    }

    private static void SetTip(Button? button, string text)
    {
        if (button is not null)
        {
            ToolTip.SetTip(button, text);
        }
    }

    private static void SetButtonText(Button? button, string text)
    {
        if (button is null)
        {
            return;
        }

        if (button.Content is TextBlock block)
        {
            block.Text = text;
        }
        else
        {
            button.Content = text;
        }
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

    /// <summary>自检回读：比较按钮文案。</summary>
    internal string CompareButtonForTest => _compare?.Content?.ToString() ?? string.Empty;

    /// <summary>自检回读：Tx 状态标签文案。</summary>
    internal string TxLabelForTest => _txLabel.Text ?? string.Empty;

    /// <summary>自检回读：WHERE 输入框占位符。</summary>
    internal string WherePlaceholderForTest => _where.PlaceholderText;

    /// <summary>自检回读：刷新按钮 ToolTip。</summary>
    internal string ReloadToolTipForTest => ToolTip.GetTip(_refresh)?.ToString() ?? string.Empty;

}
