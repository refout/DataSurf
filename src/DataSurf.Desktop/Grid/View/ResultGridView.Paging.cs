using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    /// <summary>首屏装载后由外壳写入分批上下文；不可分批时菜单保持禁用，原因挂到菜单项提示。</summary>
    public void SetPagingContext(bool canPage, string? reason)
    {
        _pagingCanPage = canPage;
        _pagingEnded = false;
        if (_fetchNextItem is not null)
        {
            ToolTip.SetTip(_fetchNextItem, string.IsNullOrWhiteSpace(reason) ? null : Ui.T("Grid Batch Not Supported Prefix", reason));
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
            return new AppendResult(false, Ui.T("Grid No Result To Append"), false);
        }

        if (next.Columns.Count != _result.Columns.Count)
        {
            return new AppendResult(
                false,
                Ui.T("Grid Append Column Count Mismatch", _result.Columns.Count, next.Columns.Count),
                false);
        }

        for (var i = 0; i < _result.Columns.Count; i++)
        {
            if (!string.Equals(_result.Columns[i].Name, next.Columns[i].Name, StringComparison.Ordinal))
            {
                return new AppendResult(
                    false,
                    Ui.T("Grid Append Column Name Mismatch", (i + 1), _result.Columns[i].Name, next.Columns[i].Name),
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
                _rows.Add(new DataRow(this, values, number, _result.Columns.Count));
            }
        }

        var ended = next.Rows.Count < batchSize;
        if (ended)
        {
            _pagingEnded = true;
        }

        RefreshPagingMenu();
        RefreshRowCountPill();
        EmitSummary();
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

    /// <summary>新开网格的默认每页行数；由外壳从偏好设置写入，0 表示不分页（All）。</summary>
    public static int DefaultPageSize { get; set; } = 500;

    /// <summary>新开网格的分页控件默认落点；由外壳从偏好设置写入。默认贴网格右下角。</summary>
    public static FloatingPagingDock DefaultPagingDock { get; set; } = FloatingPagingDock.GridRight;

    /// <summary>单元格链接点击放行口径；由外壳从偏好设置写入，默认四类链接全部关闭。</summary>
    public static LinkOpenPolicy LinkPolicy { get; set; } = LinkOpenPolicy.Default;

    /// <summary>把当前每页行数写成新的全局默认；外壳负责落盘并回写静态口径。</summary>
    public event Action<int>? ChangeDefaultPageSizeRequested;

    private int _pageSize = DefaultPageSize;

    /// <summary>视图分页大小；0 表示不分页。分页只换选中与滚动位置，不改结果集。</summary>
    public int PageSize
    {
        get => _pageSize;
        set
        {
            _pageSize = value;
            RefreshPagingStatus();
            SyncPagingSizeBar();
        }
    }

    /// <summary>构造期套入静态默认口径：每页行数与落点一并落到当前网格。</summary>
    internal void ApplyPagingDefaults()
    {
        PageSize = DefaultPageSize;
        ApplyPagingPosition();
        SyncPagingSizeBar();
    }

    /// <summary>设置窗 Apply 后只刷新落点；当前网格会话内改过的每页行数保留不动。</summary>
    internal void ApplyPagingPosition()
    {
        _pagingDock = DefaultPagingDock;
        ApplyPagingBarLayout();
    }

    private void SyncPagingSizeBar()
    {
        if (_rowCountPill is not null)
        {
            _rowCountPill.PageSize = PageSize;
            _rowCountPill.DefaultPageSize = DefaultPageSize;
            _rowCountPill.Refresh();
        }
    }

    private void ApplyPageSize(int size) => PageSize = size;

    /// <summary>
    /// 偏好设置位置串 → 落点枚举；非法值回落默认的右下角浮动。
    /// 旧版的贴底居中落点曾写成 <c>gridBottom</c>，现按 DataGrip 的浮层口径归到右下角；
    /// 显式选择的居中另用 <c>gridCenter</c> 表达，不再与旧值混用。
    /// </summary>
    internal static FloatingPagingDock DockFromSetting(string? position) =>
        (position ?? string.Empty).ToLowerInvariant() switch
        {
            "gridbottom" => FloatingPagingDock.GridRight,
            "gridcenter" => FloatingPagingDock.GridCenter,
            "gridleft" => FloatingPagingDock.GridLeft,
            "gridright" => FloatingPagingDock.GridRight,
            "editortoolbar" => FloatingPagingDock.EditorToolbar,
            _ => FloatingPagingDock.GridRight,
        };

    /// <summary>落点枚举 → 偏好设置位置串。</summary>
    internal static string SettingFromDock(FloatingPagingDock dock) => dock switch
    {
        FloatingPagingDock.GridCenter => "gridCenter",
        FloatingPagingDock.GridRight => "gridRight",
        FloatingPagingDock.EditorToolbar => "editorToolbar",
        _ => "gridLeft",
    };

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
        ? Ui.T("Grid Page Status Unpaged", _rows.Count)
        : Ui.T("Grid Page Status Paged", CurrentPage, PageCount, PageSize, _rows.Count);
}
