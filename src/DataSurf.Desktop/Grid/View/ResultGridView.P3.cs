using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    /// <summary>条件编辑确认：外壳优先下推 WHERE；事件携带列、运算符与录入值。</summary>
    public event Action<GridCriteria>? CriteriaApplied;

    /// <summary>多列排序确认：外壳按顺序生成 ORDER BY 回库重查。</summary>
    public event Action<GridOrdering>? OrderingApplied;

    /// <summary>请求外壳打开单元格最大化查看器。</summary>
    public event Action? MaximizedEditRequested;

    /// <summary>表视图（行详情/竖向）与结果网格双向切换。</summary>
    public event Action? TableViewToggleRequested;

    /// <summary>跳到当前行对应对象的定义（有 DDL 打开 DDL 页签）。</summary>
    public event Action? NavigateRequested;

    /// <summary>当前是否处于表视图（行详情）模式。</summary>
    public bool IsRecordView { get; private set; }

    /// <summary>Console.TableResult.ToggleFilters：启用/停用本地筛选总开关。</summary>
    public bool ToggleFilters()
    {
        FiltersEnabled = !FiltersEnabled;
        return FiltersEnabled;
    }

    /// <summary>Console.TableResult.ToggleFilterComponent：表头下方过滤行显示/隐藏。</summary>
    public bool ToggleFilterComponent()
    {
        FilterRowVisible = !FilterRowVisible;
        return FilterRowVisible;
    }

    /// <summary>Console.TableResult.EditFilterCriteria：打开条件编辑，确认后下推 WHERE，否则退回本地包含筛选。</summary>
    public async Task EditFilterCriteriaAsync()
    {
        var column = CurrentOutputColumn;
        if (column < 0)
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Column Before Criteria"));
            return;
        }

        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null)
        {
            return;
        }

        var current = TryGetCurrentCell(out _, out var value) ? Format(value) : string.Empty;
        var criteria = await GridCriteriaDialog.ShowAsync(owner, ColumnNameAt(column), current, ColumnNames.ToArray());
        if (criteria is null)
        {
            return;
        }

        CriteriaApplied?.Invoke(criteria);
    }

    /// <summary>Console.TableResult.EditOrdering：打开多列排序对话框，按列顺序生成 ORDER BY。</summary>
    public async Task EditOrderingAsync()
    {
        if (_result is null || ColumnCount == 0)
        {
            StatusRequested?.Invoke(Ui.T("Grid No Sortable Result"));
            return;
        }

        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null)
        {
            return;
        }

        var current = SortOrders.ToArray();
        var ordering = await GridOrderingDialog.ShowAsync(owner, ColumnNames.ToArray(), current);
        if (ordering is null)
        {
            return;
        }

        OrderingApplied?.Invoke(ordering);
    }

    /// <summary>
    /// Console.TableResult.ChangeCellEditorLanguage：切换当前列编辑器语言（sql / text 纯文本 / json），
    /// 标记同时作用于最大化查看器的格式化与高亮口径。
    /// </summary>
    public void ChangeCellEditorLanguage(string language)
    {
        var column = CurrentOutputColumn;
        if (column < 0)
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Column Before Language"));
            return;
        }

        var source = (language ?? string.Empty).Trim();
        var normalized = source.ToLowerInvariant() switch
        {
            "plain" or "text" => "text",
            "sql" => "sql",
            "json" => "json",
            "" => null,
            _ => source.ToLowerInvariant(),
        };
        SetColumnLanguage(column, normalized);
    }

    /// <summary>当前列编辑器语言；未标记按纯文本。</summary>
    public string CurrentCellEditorLanguage()
    {
        var column = CurrentOutputColumn;
        var language = column < 0 ? string.Empty : ColumnLanguage(column);
        return language.Length == 0 ? "text" : language;
    }

    /// <summary>Console.TableResult.EditValueMaximized：打开当前单元格最大化查看器。</summary>
    public void EditValueMaximized()
    {
        if (!TryGetCurrentCell(out _, out _))
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Cell First"));
            return;
        }

        MaximizedEditRequested?.Invoke();
    }

    /// <summary>Console.TableResult.SwitchTo.TableView：结果网格 ⇄ 行详情（竖向）视图双向切换。</summary>
    public bool SwitchToTableView()
    {
        IsRecordView = !IsRecordView;
        TableViewToggleRequested?.Invoke();
        StatusRequested?.Invoke(IsRecordView ? Ui.T("Grid Switched To Table View") : Ui.T("Grid Switched Back To Grid"));
        return IsRecordView;
    }

    /// <summary>Console.TableResult.NavigateAction：跳到当前行对应对象的定义。</summary>
    public void NavigateToDefinition()
    {
        if (_result is null)
        {
            StatusRequested?.Invoke(Ui.T("Grid No Result To Locate"));
            return;
        }

        NavigateRequested?.Invoke();
    }

    /// <summary>
    /// Console.TableResult.SetNull.Fallback：把当前单元格置 NULL；未选中格 / 不可编辑时给出确定提示，不假成功。
    /// 返回是否真的写入了待提交改动。
    /// </summary>
    public bool SetNullFallback()
    {
        if (!Editable)
        {
            StatusRequested?.Invoke(Ui.T("Grid Not Editable Cannot Set Null"));
            return false;
        }

        var row = _grid.SelectedIndex;
        var column = CurrentColumnIndex;
        if (row < 0 || row >= _rows.Count || column < 0)
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Cell Before Set Null"));
            return false;
        }

        SetCellValue(row, column, null);
        StatusRequested?.Invoke(Ui.T("Grid Null Set Pending"));
        return true;
    }

    private void WireP3KeyHooks() =>
        _grid.AddHandler(InputElement.KeyDownEvent, OnP3KeyDown, RoutingStrategies.Tunnel);

    private void OnP3KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && (e.Key == Key.D0 || e.Key == Key.NumPad0))
        {
            e.Handled = SetNullFallback();
        }
    }

    private bool _p3MenuAdded;

    private void OnP3MenuOpened(object? sender, RoutedEventArgs e)
    {
        var menu = _grid.ContextMenu;
        if (_p3MenuAdded || menu is null)
        {
            return;
        }

        _p3MenuAdded = true;
        menu.Items.Add(BuildP3Menu());
    }

    private MenuItem BuildP3Menu()
    {
        var root = new MenuItem { Header = Ui.T("Grid Result Set Operations") };

        var filterCriteria = new MenuItem { Header = Ui.T("Grid Edit Criteria…") };
        filterCriteria.Click += (_, _) => _ = EditFilterCriteriaAsync();
        root.Items.Add(filterCriteria);

        var ordering = new MenuItem { Header = Ui.T("Grid Edit Ordering…") };
        ordering.Click += (_, _) => _ = EditOrderingAsync();
        root.Items.Add(ordering);

        root.Items.Add(new Separator());
        root.Items.Add(MenuItem(Ui.T("Show / Hide Filter Row"), _ => ToggleFilterComponent()));
        root.Items.Add(MenuItem(Ui.T("Grid Toggle Filters Enabled"), _ => ToggleFilters()));

        var language = new MenuItem { Header = Ui.T("Grid Cell Editor Language") };
        language.Items.Add(LanguageItem("SQL", "sql"));
        language.Items.Add(LanguageItem(Ui.T("Grid Language Plain Text"), "text"));
        language.Items.Add(LanguageItem("JSON", "json"));
        root.Items.Add(language);

        root.Items.Add(new Separator());
        root.Items.Add(MenuItem(Ui.T("Grid Maximize Cell"), _ => EditValueMaximized()));
        root.Items.Add(MenuItem(Ui.T("Grid Record Panel Bottom"), _ => MoveLayoutBottom()));
        root.Items.Add(MenuItem(Ui.T("Grid Record Panel Right"), _ => MoveLayoutRight()));
        root.Items.Add(MenuItem(Ui.T("Grid Switch To Table View"), _ => SwitchToTableView()));
        root.Items.Add(MenuItem(Ui.T("Grid Navigate To Definition"), _ => NavigateToDefinition()));
        root.Items.Add(MenuItem(Ui.T("Grid Set Null Menu"), _ => SetNullFallback()));

        var paging = new MenuItem { Header = Ui.T("Grid Floating Paging Bar") };
        paging.Items.Add(PagingItem(PagingDockText(FloatingPagingDock.EditorToolbar), FloatingPagingDock.EditorToolbar));
        paging.Items.Add(PagingItem(PagingDockText(FloatingPagingDock.GridLeft), FloatingPagingDock.GridLeft));
        paging.Items.Add(PagingItem(PagingDockText(FloatingPagingDock.GridCenter), FloatingPagingDock.GridCenter));
        paging.Items.Add(PagingItem(PagingDockText(FloatingPagingDock.GridRight), FloatingPagingDock.GridRight));
        paging.Items.Add(new Separator());
        paging.Items.Add(MenuItem(Ui.T("Grid Hide Paging Bar"), _ => DisableFloatingToolbar()));
        paging.Items.Add(MenuItem(Ui.T("Grid Customize Paging Bar…"), _ => CustomizeFloatingToolbar()));
        root.Items.Add(paging);

        return root;
    }

    private static MenuItem MenuItem(string header, Action<MenuItem> onClick)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => onClick(item);
        return item;
    }

    private MenuItem LanguageItem(string label, string language)
    {
        var item = new MenuItem { Header = label };
        item.Click += (_, _) => ChangeCellEditorLanguage(language);
        return item;
    }

    private MenuItem PagingItem(string label, FloatingPagingDock dock)
    {
        var item = new MenuItem { Header = label };
        item.Click += (_, _) => MoveFloatingPaging(dock);
        return item;
    }

    /// <summary>按列名找回结果列下标；找不到返回 -1。</summary>
    public int ColumnIndexByName(string name)
    {
        if (_result is null || string.IsNullOrWhiteSpace(name))
        {
            return -1;
        }

        for (var i = 0; i < _result.Columns.Count; i++)
        {
            if (_result.Columns[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>按当前 CSV 选项拼可见行文本；导出文件字节由外壳按选项编码写入。</summary>
    public string ExportCsvText() => DebugCsvWithOptions(CsvOptions);

    /// <summary>自检：回读过滤行/筛选开关状态与可见行数。</summary>
    internal string DebugP3FilterState() =>
        "filterRow=" + (FilterRowVisible ? 1 : 0) + " filtersEnabled=" + (FiltersEnabled ? 1 : 0)
        + " visible=" + VisibleRowCount + " total=" + TotalRowCount;

    /// <summary>自检：回读多列排序口径。</summary>
    internal string DebugP3OrderingText()
    {
        var orders = SortOrders.ToArray();
        return orders.Length == 0
            ? LocalSortText()
            : string.Join(", ", orders.Select(order => order.Column + (order.Descending ? " desc" : " asc")));
    }

    /// <summary>自检：回读表视图模式。</summary>
    internal bool DebugIsRecordView() => IsRecordView;
}
