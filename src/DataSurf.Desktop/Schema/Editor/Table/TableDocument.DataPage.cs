using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Core.Results;
using DataSurf.Core.Sql;
using DataSurf.Core.Values;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Schema.Editor.Table;

internal sealed partial class TableDocument
{
    private string _pkSortNote = string.Empty;

    private async Task LoadAsync(int limit)
    {
        _loadCts?.Cancel();
        _loadCts = new CancellationTokenSource();
        var token = _loadCts.Token;
        _stop.IsEnabled = true;
        _summary.Text = "载入中…";
        // 重载先丢掉上一轮的结果与列定义：不能在旧行/旧列上追加，否则第二次载入行数翻倍、列残留旧表结构。
        _lastResult = null;
        _columns = Array.Empty<ColumnInfo>();
        try
        {
            if (_columns.Count == 0)
            {
                _columns = await LoadColumnsAsync();
            }

            var primaryKeys = _columns
                .Where(static column => column.IsPrimaryKey)
                .OrderBy(static column => column.Ordinal)
                .Select(static column => (column.Name, Numeric: IsNumericTypeName(column.TypeName)))
                .ToArray();

            var pkOrder = string.Empty;
            _pkSortNote = string.Empty;
            // 「通过 ORDER BY 排序」关闭后，打开表不再补主键默认排序；显式 ORDER BY 与用户点列头排序仍生效。
            if (_settings?.SortViaOrderBy ?? true)
            {
                var descending = string.Equals(
                    _settings?.NumericPrimaryKeySort, "desc", StringComparison.OrdinalIgnoreCase);
                pkOrder = GridQueryBuilder.BuildDefaultKeyOrder(
                    primaryKeys, descending, ActiveDialect, out var numericEligible);
                // 有主键但都不是数字类型：数字主键排序方向规则无对象可套，明确提示而不是静默跳过。
                if (primaryKeys.Length > 0 && !numericEligible)
                {
                    _pkSortNote = Ui.T("Data Editor Non Numeric Primary Key Hint");
                }
            }

            var orderBy = !string.IsNullOrEmpty(_orderByClause)
                ? _orderByClause
                : _orders.Count > 0
                    ? GridQueryBuilder.BuildOrderByNulls(_orders, ActiveDialect)
                    // 翻页必须稳定：用户没指定排序时按主键排，避免 offset 跨页重复或漏行。
                    : pkOrder;
            if (orderBy.Length == 0 && _session.Dialect.Id.Equals("sqlserver", StringComparison.OrdinalIgnoreCase))
            {
                // offset/fetch 没有 order by 就是一条错 SQL，宁可在本地拒绝，
                // 也不把“看起来像分页失败”的服务器报错丢给用户。
                throw new ProviderException(
                    ProviderErrorKind.Unknown,
                    "该表没有主键，SQL Server 的 offset/fetch 分页必须先排序：点一下列头排序再翻页");
            }

            var baseSelect = "select * from " + Qualified(_schema, _table)
                              + (string.IsNullOrEmpty(_whereClause) ? string.Empty : " where " + _whereClause)
                              + (string.IsNullOrEmpty(orderBy) ? string.Empty : " order by " + orderBy);
            var sql = _session.Dialect.Page(baseSelect, limit, _offset) + ";";
            _lastSql = sql;
            var result = await _session.ExecuteAsync(sql, token);
            _grid.SortOrders = _orders.ToArray();
            _grid.SetResult(result);
            ApplyColumnLayout();
            _lastResult = result;
            KeyColumns = result.Columns.Where(static c => c.IsPrimaryKey).Select(static c => c.Name).ToArray();
            if (_columns.Count == 0)
            {
                _columns = await LoadColumnsAsync();
            }
            _grid.TargetColumns = _columns;
            _grid.TargetSchema = _schema;
            _grid.TargetTable = _table;
            if (KeyColumns.Count == 0)
            {
                KeyColumns = _columns.Where(static c => c.IsPrimaryKey).Select(static c => c.Name).ToArray();
            }

            UpdateEditability(result);
            _grid.UpdateCopyEnabled = KeyColumns.Count > 0;
            _grid.UpdateCopyHint = Ui.T("Grid No Primary Key Insert Only");
            _foreignKeys = await LoadForeignKeysAsync();

            var text = result.Rows.Count + " 行 · " + result.Columns.Count + " 列 · "
                       + result.Elapsed.TotalMilliseconds.ToString("F1") + " ms";
            if (result.Truncated || result.Rows.Count >= limit)
            {
                text += " · 上限 " + limit;
            }

            _baseSummary = text;
            _more.IsVisible = result.Rows.Count >= limit
                              && (_totalRows is not { } knownTotal || _offset + result.Rows.Count < knownTotal);
            _prev.IsEnabled = _offset > 0;
            _firstPage.IsEnabled = _offset > 0;
            _lastPage.IsEnabled = _totalRows is not { } lastTotal || _offset + result.Rows.Count < lastTotal;
            UpdatePageLabel();
            var signature = (_whereClause, _orderByClause);
            if (_historyEntries.Count == 0 || _historyEntries[0] != signature)
            {
                _historyEntries.Insert(0, signature);
                if (_historyEntries.Count > 12)
                {
                    _historyEntries.RemoveAt(_historyEntries.Count - 1);
                }
            }

            UpdateSummary();
            var statusNote = string.IsNullOrEmpty(_pkSortNote) ? string.Empty : " · " + _pkSortNote;
            StatusSink?.Invoke("已打开 " + _schema + "/" + _table + " · " + _baseSummary + statusNote);
        }
        catch (OperationCanceledException)
        {
            _summary.Text = "已取消读取";
        }
        catch (ProviderException ex)
        {
            _summary.Text = ex.Message;
        }
        catch (Exception ex)
        {
            _summary.Text = ex.Message;
        }
        finally
        {
            _stop.IsEnabled = false;
        }
    }

    private void UpdateSummary()
    {
        if (_lastResult is null)
        {
            return;
        }

        _summary.Foreground = Palette.Muted;
        var server = string.IsNullOrEmpty(_whereClause) ? string.Empty : " · 条件 " + _whereClause;
        var sort = _orders.Count == 0
            ? string.Empty
            : " · 排序 " + string.Join(", ", _orders.Select(order => order.Column + (order.Descending ? " ↓" : " ↑")));
        var note = string.IsNullOrEmpty(_pkSortNote) ? string.Empty : " · " + _pkSortNote;
        _summary.Text = _grid.HasLocalView
            ? "本页命中 " + _grid.VisibleRowCount + " / " + _lastResult.Rows.Count + " 行" + server + sort + note
            : _baseSummary + server + sort + note;
    }

    /// <summary>主键列类型名是否为整数 / 定点浮点数值；非数字主键不套用「按数字主键排序表」方向。</summary>
    private static bool IsNumericTypeName(string? typeName) =>
        ValueRules.Classify(typeName) is ValueShape.Integer or ValueShape.Decimal;

    private void Export(string format)
    {
        if (_lastResult is null)
        {
            _summary.Text = "表还没有加载";
            _summary.Foreground = Palette.Error;
            return;
        }

        ExportRequested?.Invoke(format, _lastResult);
    }

    /// <summary>与同 schema 下另一张表做行级内容比较；各取前 500 行，结果进比较窗。</summary>
    private async Task CompareWithOtherAsync()
    {
        if (TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        var other = await PromptWindow.ShowAsync(
            owner,
            "比较内容",
            "另一张表（同一 schema 下的表名）",
            _table,
            "比较",
            "各取前 500 行做行级比较；列结构不同时按列名交集比较。");
        if (string.IsNullOrWhiteSpace(other))
        {
            return;
        }

        var dialect = _session.Dialect;
        var leftSql = dialect.Page("select * from " + Qualified(_schema, _table), 500, 0);
        var rightQualified = string.IsNullOrEmpty(_schema)
            ? dialect.Quote(other)
            : dialect.Quote(_schema) + "." + dialect.Quote(other);
        var rightSql = dialect.Page("select * from " + rightQualified, 500, 0);

        QueryResult left;
        QueryResult right;
        try
        {
            left = await _session.ExecuteAsync(leftSql, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            StatusSink?.Invoke("读取 " + _table + " 失败：" + ex.Message);
            return;
        }

        try
        {
            right = await _session.ExecuteAsync(rightSql, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            StatusSink?.Invoke("读取 " + other + " 失败：" + ex.Message);
            return;
        }

        var diff = ResultSetDiff.Compare(left, right);
        new ResultCompareWindow(diff, _schema + "." + _table, other).Show(owner);
        StatusSink?.Invoke("比较完成：" + diff.Rows.Count + " 处差异");
    }

    private async Task CopyRowAsync(bool asUpdate)
    {
        var (message, error) = await CopyAsync(asUpdate);
        _summary.Text = message;
        _summary.Foreground = error ? Palette.Error : Palette.Success;
    }

    /// <summary>复制为语句：走预览再进剪贴板。</summary>
    private async Task CopySqlAsync(string mode)
    {
        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null)
        {
            return;
        }

        var dialect = _session.Descriptor.Id.Contains("sqlite", StringComparison.OrdinalIgnoreCase)
            ? SqlDialect.Sqlite
            : SqlDialect.Postgres;
        var (message, error) = await RowCopy.CopyManyAsync(owner, _grid, _schema, _table, KeyColumns, mode, dialect);
        _summary.Text = message;
        _summary.Foreground = error ? Palette.Error : Palette.Success;
    }

    /// <summary>把选中行写进剪贴板，返回给状态栏的一句话。</summary>
    internal Task<(string Message, bool Error)> CopyAsync(bool asUpdate) =>
        RowCopy.CopyAsync(this, _grid, _schema, _table, KeyColumns, asUpdate);

    /// <summary>结果右键“查找引用当前行的表”：列出子表，选中后在新查询页执行。</summary>
    private async Task FindReferencingAsync()
    {
        if (_grid.SelectedRowIndex < 0)
        {
            _summary.Foreground = Palette.Muted;
            _summary.Text = "先选中一行，再查反向引用";
            return;
        }

        QueryResult rows;
        var catalogSql = DataSurf.Core.Schema.Dependency.ReferencingRows.CatalogSqlFor(_schema, _table, _session.Dialect);
        if (catalogSql is null)
        {
            _summary.Foreground = Palette.Muted;
            _summary.Text = "当前连接（" + _session.Dialect.Id + "）不支持反向引用目录查询";
            return;
        }

        try
        {
            rows = await _session.ExecuteAsync(catalogSql, CancellationToken.None);
        }
        catch (Exception error)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "读取外键失败：" + error.Message;
            return;
        }

        var keys = DataSurf.Core.Schema.Dependency.ReferencingRows.Parse(rows);
        if (keys.Count == 0)
        {
            _summary.Foreground = Palette.Muted;
            _summary.Text = "没有其他表引用 " + _schema + "." + _table;
            return;
        }

        var values = SelectedRowValues();
        var options = new List<ReferencingWindow.Option>();
        foreach (var key in keys)
        {
            var sql = DataSurf.Core.Schema.Dependency.ReferencingRows.SelectFor(key, values, dialect: _session.Dialect);
            if (sql is not null)
            {
                options.Add(new ReferencingWindow.Option(
                    DataSurf.Core.Schema.Dependency.ReferencingRows.Label(key),
                    sql));
            }
        }

        if (options.Count == 0)
        {
            _summary.Foreground = Palette.Muted;
            _summary.Text = "当前行的键值不全，无法定位引用行";
            return;
        }

        if (TopLevel.GetTopLevel(_grid) is not Window owner)
        {
            return;
        }

        var picked = await ReferencingWindow.ShowAsync(owner, options);
        if (picked is not null)
        {
            SqlRequested?.Invoke(picked);
        }
    }

    private Dictionary<string, object?> SelectedRowValues()
    {
        var map = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var result = _grid.Result;
        if (result is null)
        {
            return map;
        }

        for (var i = 0; i < result.Columns.Count; i++)
        {
            map[result.Columns[i].Name] = _grid.SelectedValue(i);
        }

        return map;
    }

    internal async Task<string> DebugReferencingAsync()
    {
        var catalogSql = DataSurf.Core.Schema.Dependency.ReferencingRows.CatalogSqlFor(_schema, _table, _session.Dialect);
        if (catalogSql is null)
        {
            return "REFERENCING unsupported dialect=" + _session.Dialect.Id;
        }

        var rows = await _session.ExecuteAsync(catalogSql, CancellationToken.None);
        var keys = DataSurf.Core.Schema.Dependency.ReferencingRows.Parse(rows);
        var values = SelectedRowValues();
        var sql = keys.Count == 0 ? null : DataSurf.Core.Schema.Dependency.ReferencingRows.SelectFor(keys[0], values, dialect: _session.Dialect);
        return "REFERENCING count=" + keys.Count +
               " first=" + (keys.Count > 0 ? keys[0].Schema + "." + keys[0].Table : "-") +
               " hasSql=" + (sql is null ? 0 : 1) +
               (sql is null ? string.Empty : " len=" + sql.Length);
    }

    /// <summary>反向引用：把生成好的 SELECT 交给外壳，在新查询页执行。</summary>
    public event Action<string>? SqlRequested;

    /// <summary>本页当前结果与选中行，供复制为 INSERT/UPDATE 取数。</summary>
    public QueryResult? Result => _grid.Result;

    public int SelectedRowIndex => _grid.SelectedRowIndex;

    internal ResultGridView Grid => _grid;

    internal string DebugGridColumnOps() => _grid.DebugGridColumnOps();

    internal string DebugEditableOps() => _grid.DebugEditableOps();

    internal string DebugExtendedFormats() => _grid.DebugExtendedFormats();

    /// <summary>自检：给某列勾一个取值，验证“本页命中”与列头计数。</summary>
    internal void DebugFilterColumn(int column, string value)
    {
        _grid.SetValueFilter(column, new[] { value });
        UpdateSummary();
        Console.WriteLine("COLFILTER=" + column + " HIT=" + _grid.ColumnHitCount(column) + " VISIBLE=" + _grid.VisibleRowCount + " SUMMARY=" + _summary.Text);
    }

    /// <summary>自检用：写入服务端 WHERE 并重新取数。</summary>
    internal Control DebugFilterPanel(int index) => _grid.DebugFilterPanel(index);

    internal bool DebugOpenHeaderFilter(int index) => _grid.DebugOpenHeaderFilter(index);

    internal bool DebugCheckHeaderFilterValue(string value) => _grid.DebugCheckHeaderFilterValue(value);

    internal string DebugFilterState =>
        "VISIBLE=" + _grid.VisibleRowCount + " HASFILTER=" + _grid.HasLocalView + " SUMMARY=" + _summary.Text;



    /// <summary>被别的表外键跳过来时，只留这一行。</summary>
    public bool FilterToKey(string column, object? value)
    {
        var hit = _grid.FilterToValue(column, value);
        _summary.Foreground = hit ? Palette.Success : Palette.Error;
        _summary.Text = hit
            ? "外键定位 " + column + " = " + value
            : "外键值 " + value + " 不在已载入的行里，按刷新重新取数";
        return hit;
    }
}
