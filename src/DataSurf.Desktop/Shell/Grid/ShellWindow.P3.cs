using System.Globalization;
using System.Text;
using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Core.Sql;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>B2 结果网格残量：条件/排序下推、表视图切换、定义导航与三库提交回查的外壳协同。</summary>
internal sealed partial class ShellWindow
{
    private GridRecordWindow? _recordWindow;

    private void WireP3GridEvents()
    {
        _grid.CriteriaApplied += async criteria => await ApplyCriteriaAsync(criteria);
        _grid.OrderingApplied += async ordering => await ApplyOrderingAsync(ordering);
        _grid.MaximizedEditRequested += ShowCurrentCell;
        _grid.TableViewToggleRequested += ToggleRecordViewPanel;
        _grid.NavigateRequested += () => _ = ShowResultGridDdlAsync();
    }

    /// <summary>分页工具条「设为默认」：把当前每页行数写入偏好并落盘，新开网格沿用。</summary>
    private void SetDefaultPageSize(int pageSize)
    {
        _settings.DefaultPageSize = pageSize;
        ResultGridView.DefaultPageSize = pageSize;
        _settings.Save();
        SetStatus(Ui.T("Grid Page Size Default Saved", pageSize));
    }

    /// <summary>条件确认：能定位到目标表就下推 WHERE 回库重查；定位不到退回本地包含筛选。</summary>
    private async Task ApplyCriteriaAsync(GridCriteria criteria)
    {
        var grid = ActiveGrid;
        var session = _session;
        var (_, table) = ResolveTargetTable(_lastSql);
        if (session is null || table.Length == 0 || criteria.IsCompound)
        {
            ApplyLocalCondition(grid, criteria);
            SetStatus(Ui.T("Grid Criteria Local Fallback", criteria.Column));
            return;
        }

        var dialect = CopyAsSql.FromProviderId(session.Descriptor.Id);
        var rawValue = criteria.Op == GridQueryBuilder.FilterOperator.Like
            ? GridQueryBuilder.LikePattern(criteria.Value)
            : criteria.Value;
        var predicate = GridQueryBuilder.BuildWhere(criteria.Column, criteria.Op, rawValue, dialect);
        var baseSql = StripTrailingSemicolon(_lastSql);
        var hasWhere = baseSql.Contains(" where ", StringComparison.OrdinalIgnoreCase);
        var wrapped = hasWhere ? baseSql + " and " + predicate : baseSql + " where " + predicate;
        try
        {
            await RerunAsync(wrapped);
            SetStatus(Ui.T("Grid Criteria Pushed", predicate));
        }
        catch (ProviderException ex)
        {
            ApplyLocalCondition(grid, criteria);
            SetStatus(Ui.T("Grid Criteria Push Failed", ex.Message), error: true);
        }
    }

    /// <summary>多列排序对话框确认：委托给统一的排序下推链路。</summary>
    private Task ApplyOrderingAsync(GridOrdering ordering) => PushOrderingAsync(ordering.Orders);

    /// <summary>
    /// 把一组排序列下推成 ORDER BY 回库重跑；无会话或下推失败时退回本页排序。
    /// 表头三态循环、多列排序对话框、清除全部排序都走这一条链路。排序列为空时
    /// 重跑剥掉 ORDER BY 的原语句，回到数据库原始行序。
    /// </summary>
    private async Task PushOrderingAsync(IReadOnlyList<(string Column, bool Descending)> orders)
    {
        var grid = ActiveGrid;
        var session = _session;
        var dialect = CopyAsSql.FromProviderId(session?.Descriptor.Id);
        var orderBy = GridQueryBuilder.BuildOrderByNulls(orders, dialect);
        if (session is null)
        {
            ApplyLocalOrder(grid, orders);
            grid.SortOrders = orders.ToArray();
            return;
        }

        var baseSql = StripOrderBy(StripTrailingSemicolon(_lastSql));
        var wrapped = orderBy.Length == 0 ? baseSql : baseSql + " order by " + orderBy;
        try
        {
            await RerunAsync(wrapped);
            grid.SortOrders = orders.ToArray();
            SetStatus(orderBy.Length == 0 ? Ui.T("Grid Sorting Cleared") : Ui.T("Grid Ordering Pushed", orderBy));
        }
        catch (ProviderException ex)
        {
            ApplyLocalOrder(grid, orders);
            grid.SortOrders = orders.ToArray();
            SetStatus(Ui.T("Grid Ordering Push Failed", ex.Message), error: true);
        }
    }

    private static void ApplyLocalCondition(ResultGridView grid, GridCriteria criteria)
    {
        var index = grid.ColumnIndexByName(criteria.Column);
        if (index >= 0)
        {
            grid.SetColumnCondition(index, criteria.Expression);
        }
    }

    private static void ApplyLocalOrder(ResultGridView grid, IReadOnlyList<(string Column, bool Descending)> orders)
    {
        grid.ClearLocalSort();
        foreach (var order in orders)
        {
            var index = grid.ColumnIndexByName(order.Column);
            if (index >= 0)
            {
                grid.AddLocalSort(index, order.Descending);
            }
        }
    }

    /// <summary>表视图（行详情）与结果网格双向切换：再次切回关闭详情面板。</summary>
    private void ToggleRecordViewPanel()
    {
        if (_recordWindow is not null)
        {
            _recordWindow.Close();
            _recordWindow = null;
            return;
        }

        if (TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        _recordWindow = GridRecordWindow.ForTest(ActiveGrid);
        _recordWindow.Closed += (_, _) => _recordWindow = null;
        _recordWindow.Show(owner);
    }

    private static string StripTrailingSemicolon(string sql) =>
        (sql ?? string.Empty).Trim().TrimEnd(';').Trim();

    private static string StripOrderBy(string sql)
    {
        var index = sql.LastIndexOf(" order by ", StringComparison.OrdinalIgnoreCase);
        return index < 0 ? sql : sql[..index];
    }

    /// <summary>按 CSV 选项解析导出编码；utf-8-bom 带 BOM，utf-16 为小端带 BOM，其余无 BOM UTF-8。</summary>
    internal static Encoding ResolveCsvEncoding(string encoding) => (encoding ?? string.Empty).ToLowerInvariant() switch
    {
        "utf-8-bom" => new UTF8Encoding(true),
        "utf-16" => new UnicodeEncoding(false, true),
        _ => new UTF8Encoding(false),
    };

    /// <summary>自检：触发选中行删除流程（与右键“删除行”同一处理器）。</summary>
    internal Task DebugDeleteSelectedAsync() => DeleteSelectedResultRowsAsync();

    private static string ExportCellText(object? value) => value switch
    {
        null => string.Empty,
        byte[] bytes => Convert.ToHexString(bytes),
        bool flag => flag ? "true" : "false",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
    };
}
