using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AvaloniaGrid = Avalonia.Controls.Grid;
using DataSurf.Abstractions;
using DataSurf.Core.Values;

namespace DataSurf.Desktop.Grid;

internal sealed partial class ResultGridView
{
    /// <summary>首屏装载后由外壳写入分批上下文；不可分批时菜单保持禁用，原因挂到菜单项提示。</summary>
    public void SetPagingContext(bool canPage, string? reason)
    {
        _pagingCanPage = canPage;
        _pagingEnded = false;
        if (_fetchNextItem is not null)
        {
            ToolTip.SetTip(_fetchNextItem, string.IsNullOrWhiteSpace(reason) ? null : "不支持分批：" + reason);
        }

        RefreshPagingMenu();
    }

    /// <summary>
    /// 把下一批服务器结果追加到现有行集合。列数或列名不一致时拒绝追加并返回原因；
    /// 追加不清空列、别名与现有筛选。
    /// </summary>
    public AppendResult AppendPage(QueryResult next, int batchSize)
    {
        if (_result is null || _result.Columns.Count == 0)
        {
            return new AppendResult(false, "当前没有可追加的结果集", false);
        }

        if (next.Columns.Count != _result.Columns.Count)
        {
            return new AppendResult(
                false,
                "列数不一致：本页 " + _result.Columns.Count + " 列，下一批 " + next.Columns.Count + " 列，拒绝追加",
                false);
        }

        for (var i = 0; i < _result.Columns.Count; i++)
        {
            if (!string.Equals(_result.Columns[i].Name, next.Columns[i].Name, StringComparison.Ordinal))
            {
                return new AppendResult(
                    false,
                    "列名不一致：第 " + (i + 1) + " 列本页为 “" + _result.Columns[i].Name + "”，下一批为 “" + next.Columns[i].Name + "”，拒绝追加",
                    false);
            }
        }

        var combined = new List<object?[]>(_result.Rows.Count + next.Rows.Count);
        combined.AddRange(_result.Rows);
        combined.AddRange(next.Rows);
        _result = new QueryResult(
            _result.Columns,
            combined,
            combined.Count,
            next.Elapsed,
            _result.Message,
            _result.Truncated || next.Truncated);

        if (HasLocalView)
        {
            RebuildRows();
        }
        else
        {
            // 行号以底层结果集下标为准；基准为合并前的旧行数（合并后总数减去本批行数），
            // 不受筛选/排序后的可见子集影响。
            var number = _result.Rows.Count - next.Rows.Count;
            foreach (var values in next.Rows)
            {
                number++;
                _rows.Add(new DataRow(values, number, _result.Columns.Count));
            }
        }

        var ended = next.Rows.Count < batchSize;
        if (ended)
        {
            _pagingEnded = true;
        }

        RefreshPagingMenu();
        return new AppendResult(true, null, ended);
    }

    private void RefreshPagingMenu()
    {
        if (_fetchNextItem is null)
        {
            return;
        }

        _fetchNextItem.IsEnabled = CanFetchNext;
    }

    /// <summary>视图分页大小；0 表示不分页。分页只换选中与滚动位置，不改结果集。</summary>
    public int PageSize { get; set; } = 100;

    public int PageCount => PageSize <= 0 || _rows.Count == 0
        ? 1
        : (_rows.Count + PageSize - 1) / PageSize;

    public int CurrentPage => PageSize <= 0 || _rows.Count == 0
        ? 1
        : Math.Clamp(_grid.SelectedIndex, 0, _rows.Count - 1) / PageSize + 1;

    public bool GoToPage(int page)
    {
        if (PageSize <= 0 || _rows.Count == 0)
        {
            return false;
        }

        var target = Math.Clamp(page, 1, PageCount) - 1;
        var row = Math.Min(target * PageSize, _rows.Count - 1);
        _grid.SelectedIndex = row;
        _grid.ScrollIntoView(_rows[row], null);
        return true;
    }

    public string PageStatus() => PageSize <= 0
        ? "未分页 · 共 " + _rows.Count + " 行"
        : "第 " + CurrentPage + " / " + PageCount + " 页 · 每页 " + PageSize + " 行 · 共 " + _rows.Count + " 行";
}
