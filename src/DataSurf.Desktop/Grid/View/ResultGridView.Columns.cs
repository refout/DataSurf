using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using DataSurf.Desktop.Grid.Manage;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    /// <summary>当前列顺序是否与查询返回的原始顺序一致；供“恢复列原始顺序”与自检断言。</summary>
    public bool OrderIsOriginal
    {
        get
        {
            var original = ColumnNames;
            var display = DisplayColumnNames;
            if (original.Count != display.Count)
            {
                return false;
            }

            for (var i = 0; i < original.Count; i++)
            {
                if (!original[i].Equals(display[i], StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>当前固定（冻结）的列数；0 表示没有固定列。</summary>
    public int PinnedColumnCount => _grid.FrozenColumnCount;

    /// <summary>按给定列名顺序重排；认不出的列留在末尾。</summary>
    public void ReorderByNames(IReadOnlyList<string> order)
    {
        var rank = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < order.Count; i++)
        {
            rank[order[i]] = i;
        }

        var sorted = _grid.Columns
            .OrderBy(column => rank.TryGetValue(NameOf(column), out var position) ? position : int.MaxValue)
            .ThenBy(static column => column.DisplayIndex)
            .ToArray();

        for (var target = 0; target < sorted.Length; target++)
        {
            if (sorted[target].DisplayIndex != target)
            {
                sorted[target].DisplayIndex = target;
            }
        }
    }

    private string NameOf(DataGridColumn column) =>
        column.Tag is int index && _result is not null && index >= 0 && index < _result.Columns.Count
            ? _result.Columns[index].Name
            : string.Empty;

    public int HiddenColumnCount => _grid.Columns.Count(static column => !column.IsVisible);

    public string ColumnNameAt(int index) =>
        _result is not null && index >= 0 && index < _result.Columns.Count
            ? _result.Columns[index].Name
            : string.Empty;

    /// <summary>显示名：改过就是别名，否则是原列名。</summary>
    public string DisplayColumnNameAt(int index) =>
        _aliases.TryGetValue(index, out var alias) ? alias : ColumnNameAt(index);

    /// <summary>只改列头显示名，不动结果列和 SQL；空名恢复原名。</summary>
    public void RenameColumn(int index, string? displayName)
    {
        if (_result is null || index < 0 || index >= _result.Columns.Count)
        {
            return;
        }

        var original = _result.Columns[index].Name;
        var next = displayName?.Trim();
        if (string.IsNullOrEmpty(next) || string.Equals(next, original, StringComparison.Ordinal))
        {
            _aliases.Remove(index);
            next = original;
        }
        else
        {
            _aliases[index] = next;
        }

        var column = _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == index);
        if (column is null)
        {
            return;
        }

        var header = BuildHeader(index, next, _result.Columns[index].TypeName);
        if (header is Control headerControl)
        {
            headerControl.Width = column.Width.DisplayValue - 12;
            headerControl.HorizontalAlignment = HorizontalAlignment.Left;
        }

        column.Header = header;
        StatusRequested?.Invoke(Ui.T("Grid Column Renamed", original, next));
    }

    public void ResetColumnAliases()
    {
        if (_result is null || _aliases.Count == 0)
        {
            return;
        }

        var indexes = _aliases.Keys.ToArray();
        _aliases.Clear();
        foreach (var index in indexes)
        {
            RenameColumn(index, null);
        }
    }

    public void SetColumnVisible(int index, bool visible)
    {
        var column = _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == index);
        if (column is not null)
        {
            column.IsVisible = visible;
            ClampFrozenToVisible();
        }
    }

    public bool IsColumnVisible(int index) =>
        _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == index)?.IsVisible ?? true;

    /// <summary>列管理面板条目：全部结果列（含已隐藏列），类型小标记复用表头同一套 <see cref="TypeGlyph"/> 口径。</summary>
    public IReadOnlyList<ColumnManageEntry> ColumnManageEntries()
    {
        if (_result is null)
        {
            return [];
        }

        var entries = new List<ColumnManageEntry>(_result.Columns.Count);
        for (var i = 0; i < _result.Columns.Count; i++)
        {
            var column = _result.Columns[i];
            entries.Add(new ColumnManageEntry(i, column.Name, column.TypeName, TypeGlyph(column.TypeName), IsColumnVisible(i)));
        }

        return entries;
    }

    // DataGrip 把列显隐、顺序、宽度、固定、显示类型记在表编辑器的 FileEditorState 里，随页签跨重启还原
    // （TableFileEditorState$Column 的 enabled / position 字段，取证见 docs/column-layout-persistence-20261214.md）。
    // 本类只做视图级开关，不认持久化；表数据页由 TableDocument.PersistColumnLayout 经 TableColumnStates 落 ui.json。

    /// <summary>按勾选表批量设置列可见性；固定列数大于剩余可见列数时夹到可见列数，不抛异常。</summary>
    public void ApplyColumnVisibility(IReadOnlyDictionary<int, bool> visibility)
    {
        foreach (var (index, visible) in visibility)
        {
            if (index >= 0 && index < ColumnCount)
            {
                SetColumnVisible(index, visible);
            }
        }

        ClampFrozenToVisible();
    }

    private void ClampFrozenToVisible()
    {
        var visible = _grid.Columns.Count(static column => column.IsVisible);
        if (_grid.FrozenColumnCount > visible)
        {
            _grid.FrozenColumnCount = visible;
        }
    }

    /// <summary>
    /// 列管理面板统一入口：列头右键菜单项与 Ctrl+F12 都走这一个方法，避免两条接线口径漂移。
    /// </summary>
    internal void RaiseManageColumnsEntry()
    {
        ManageColumnsEntryCountForTest++;
        _ = OpenManageColumnsAsync();
    }

    /// <summary>打开列管理面板；无结果集时给状态提示，不假装有面板可管理。</summary>
    internal async Task OpenManageColumnsAsync()
    {
        if (_result is null || ColumnCount == 0)
        {
            StatusRequested?.Invoke(Ui.T("Grid No Columns To Manage"));
            return;
        }

        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null)
        {
            return;
        }

        var model = new ColumnManageModel(ColumnManageEntries());
        var opener = ManageDialogOpenerForTest ?? GridManageColumnsDialog.ShowAsync;
        await opener(owner, this, model);
    }

    /// <summary>仅供测试/自检替换面板打开动作；产品代码走 <see cref="GridManageColumnsDialog.ShowAsync"/>。</summary>
    internal Func<Window, ResultGridView, ColumnManageModel, Task<bool?>>? ManageDialogOpenerForTest { get; set; }

    /// <summary>仅供无头测试回读统一入口被唤起的次数。</summary>
    internal int ManageColumnsEntryCountForTest { get; private set; }

    private void OnManageColumnsKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F12 && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            RaiseManageColumnsEntry();
        }
    }

    /// <summary>仅供无头测试：向网格投递一次 Ctrl+F12 键事件，复用产品同一套键位判断。</summary>
    internal void RaiseManageColumnsKeyForTest(Key key, KeyModifiers modifiers)
    {
        _grid.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = key,
            KeyModifiers = modifiers,
            Source = _grid,
        });
    }

    /// <summary>当前列的原始下标；没有选中列返回 -1。</summary>
    private int CurrentColumnIndex => _grid.CurrentColumn?.Tag is int index ? index : -1;

    private void HideCurrentColumn()
    {
        var column = CurrentColumnIndex;
        if (column >= 0)
        {
            SetColumnVisible(column, false);
            StatusRequested?.Invoke(Ui.T("Grid Current Column Hidden"));
        }
    }

    /// <summary>只留当前列，其余全隐；列头和值都还在，随时能全部显示回来。</summary>
    private void HideOtherColumns()
    {
        var keep = CurrentColumnIndex;
        if (keep < 0)
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Keep Column First"));
            return;
        }

        var hidden = 0;
        foreach (var column in _grid.Columns)
        {
            if (column.Tag is int index && index != keep && column.IsVisible)
            {
                column.IsVisible = false;
                hidden++;
            }
        }

        StatusRequested?.Invoke(hidden == 0 ? Ui.T("Grid Only Current Column Left") : Ui.T("Grid Other Columns Hidden", hidden));
    }

    /// <summary>恢复列到查询返回的原始顺序；不改变可见性、别名与筛选。</summary>
    public void RestoreOriginalOrder()
    {
        if (_grid.Columns.Count == 0)
        {
            return;
        }

        var sorted = _grid.Columns
            .OrderBy(static column => column.Tag is int tag ? tag : int.MaxValue)
            .ToArray();
        for (var target = 0; target < sorted.Length; target++)
        {
            sorted[target].DisplayIndex = target;
        }

        ColumnOrderChanged?.Invoke(DisplayColumnNames);
        StatusRequested?.Invoke(Ui.T("Restore Original Column Order"));
    }

    /// <summary>取消当前列的固定：当前列若在固定区内，把固定区收缩到它左侧。</summary>
    public void UnpinSelectedColumn()
    {
        var current = _grid.CurrentColumn;
        if (current is null)
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Column Before Unpin"));
            return;
        }

        if (current.DisplayIndex >= _grid.FrozenColumnCount)
        {
            StatusRequested?.Invoke(Ui.T("Grid Column Not Pinned"));
            return;
        }

        _grid.FrozenColumnCount = Math.Max(0, current.DisplayIndex);
        StatusRequested?.Invoke(Ui.T("Grid Current Column Unpinned"));
    }

    /// <summary>把当前列及其左侧所有列冻结，横向滚动时保持可见。</summary>
    private void FreezeThroughCurrent()
    {
        var column = _grid.CurrentColumn;
        if (column is null)
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Column Before Freeze"));
            return;
        }

        _grid.FrozenColumnCount = Math.Max(0, column.DisplayIndex + 1);
        StatusRequested?.Invoke(Ui.T("Grid Left Columns Frozen", _grid.FrozenColumnCount));
    }

    private void UnfreezeColumns()
    {
        _grid.FrozenColumnCount = 0;
        StatusRequested?.Invoke(Ui.T("Grid Unfrozen"));
    }

    /// <summary>列表面板里的“固定到此列”：把从首列到该列的区间冻结，横向滚动保持可见。</summary>
    public void FreezeThroughColumn(int index)
    {
        var column = _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == index);
        if (column is null)
        {
            return;
        }

        _grid.FrozenColumnCount = Math.Max(0, column.DisplayIndex + 1);
        StatusRequested?.Invoke(Ui.T("Grid Frozen To Column", ColumnNameAt(index)));
    }

    private void MoveCurrentColumn(int delta)
    {
        var column = _grid.CurrentColumn;
        if (column is null)
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Column Before Move"));
            return;
        }

        var target = column.DisplayIndex + delta;
        if (target < 0 || target >= _grid.Columns.Count)
        {
            return;
        }

        var other = _grid.Columns.FirstOrDefault(item => item.DisplayIndex == target);
        if (other is null)
        {
            return;
        }

        var current = column.DisplayIndex;
        column.DisplayIndex = target;
        other.DisplayIndex = current;
        ColumnOrderChanged?.Invoke(DisplayColumnNames);
        StatusRequested?.Invoke(delta < 0 ? Ui.T("Grid Column Moved Left") : Ui.T("Grid Column Moved Right"));
    }

    private void AutoFitColumns()
    {
        foreach (var column in _grid.Columns)
        {
            column.Width = DataGridLength.Auto;
        }

        StatusRequested?.Invoke(Ui.T("Grid Auto Fit Applied"));
    }

    private void ResetColumnWidths()
    {
        foreach (var column in _grid.Columns)
        {
            if (column.Tag is int index && _defaultWidths.TryGetValue(index, out var width))
            {
                column.Width = new DataGridLength(width);
            }
        }

        StatusRequested?.Invoke(Ui.T("Grid Default Widths Restored"));
    }

    /// <summary>只恢复当前列的默认列宽；列头菜单「重置列宽」与 Ctrl+Alt+Shift+左箭头走这一个入口。</summary>
    private void ResetCurrentColumnWidth()
    {
        var index = CurrentColumnIndex;
        if (index < 0)
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Column Before Reset Width"));
            return;
        }

        var column = _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == index);
        if (column is null)
        {
            return;
        }

        if (_defaultWidths.TryGetValue(index, out var width))
        {
            column.Width = new DataGridLength(width);
        }

        StatusRequested?.Invoke(Ui.T("Grid Column Width Reset Applied"));
    }

    /// <summary>按本列已载入行内容（含列头显示名）估算最大宽度并固定到该列；宽度上下限 48～480px。</summary>
    private void FitColumnWidthToViewport(int index)
    {
        if (index < 0 || _result is null)
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Column Before Fit"));
            return;
        }

        var column = _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == index);
        if (column is null)
        {
            return;
        }

        var widest = DisplayColumnNameAt(index).Length;
        foreach (var row in _rows)
        {
            var text = CellText(row, index);
            if (text.Length > widest)
            {
                widest = Math.Min(text.Length, 48);
            }
        }

        column.Width = new DataGridLength(EstimateColumnWidth(widest, 48, 480));
        StatusRequested?.Invoke(Ui.T("Grid Column Width Fit Applied"));
    }

    internal void DebugAutoFitColumns() => AutoFitColumns();

    internal void DebugResetColumnWidths() => ResetColumnWidths();

    internal void DebugHideCurrentColumn() => HideCurrentColumn();

    internal string DebugColumnWidths() =>
        string.Join(",", _grid.Columns.Select(column => column.Width.DisplayValue.ToString("0.#")));

    internal string DebugVisibleColumns() =>
        _grid.Columns.Count(column => column.IsVisible) + ":" +
        string.Join("|", _grid.Columns.Select((column, index) => column.IsVisible ? index.ToString() : "-"));

    /// <summary>把整页都是 NULL/空串的列收起来，和 DataGrip 的“隐藏空列”一致。返回隐藏数量。</summary>
    public int HideEmptyColumns()
    {
        var result = _result;
        if (result is null || _rows.Count == 0)
        {
            return 0;
        }

        var hidden = 0;
        foreach (var column in _grid.Columns)
        {
            if (column.Tag is not int index || index < 0 || index >= result.Columns.Count)
            {
                continue;
            }

            var empty = _rows.All(row => row.Current(index) switch
            {
                null or DBNull => true,
                string text => text.Length == 0,
                _ => false,
            });
            if (empty && column.IsVisible)
            {
                column.IsVisible = false;
                hidden++;
            }
        }

        return hidden;
    }

    public void ShowAllColumns()
    {
        foreach (var column in _grid.Columns)
        {
            column.IsVisible = true;
        }
    }

    /// <summary>某列当前在屏幕上的位置；列管理里的上移/下移按它算。</summary>
    public int DisplayPosition(int index) =>
        _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == index)?.DisplayIndex ?? -1;

    /// <summary>把某列挪到指定位置；固定列不在这里做，横滚保持可见交给 DataGrid 的冻结列。</summary>
    public void MoveColumn(int index, int target)
    {
        var column = _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == index);
        if (column is null || _grid.Columns.Count == 0)
        {
            return;
        }

        column.DisplayIndex = Math.Clamp(target, 0, _grid.Columns.Count - 1);
    }

    public void FreezeFirstColumn(bool freeze)
    {
        // DataGrid 的冻结靠 FrozenColumnCount，首列固定时横滚不动
        _grid.FrozenColumnCount = freeze ? 1 : 0;
    }

    /// <summary>把当前列挪到最前并固定，等于 DataGrip 的 Pin 当前列。</summary>
    public bool PinCurrentColumn()
    {
        var index = CurrentOutputColumn;
        if (index < 0)
        {
            return false;
        }

        MoveColumn(index, 0);
        FreezeColumns(1);
        return true;
    }

    public void UnpinAllColumns() => FreezeColumns(0);

    /// <summary>按内容坐标 x 找列；右键与自检共用，避免两套命中口径。</summary>
    private DataGridColumn? ColumnAt(double x)
    {
        var left = 0d;
        foreach (var column in _grid.Columns.OrderBy(static item => item.DisplayIndex))
        {
            if (!column.IsVisible || column.ActualWidth <= 0)
            {
                continue;
            }

            if (x >= left && x < left + column.ActualWidth)
            {
                return column;
            }

            left += column.ActualWidth;
        }

        return null;
    }

    internal string DebugHitTestColumns()
    {
        var visible = _grid.Columns.Where(static column => column.IsVisible && column.ActualWidth > 0)
            .OrderBy(static column => column.DisplayIndex)
            .ToArray();
        if (visible.Length < 2)
        {
            return "not-enough-columns";
        }

        var first = ColumnAt(1);
        var second = ColumnAt(visible[0].ActualWidth + 1);
        return (first?.Tag as int? ?? -1) + ":" + (second?.Tag as int? ?? -1);
    }
}
