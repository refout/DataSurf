using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.VisualTree;
using DataSurf.Core.Values;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    /// <summary>取当前单元格的列名与原值；没有结果或没选中列时返回 false。</summary>
    public bool TryGetCurrentCell(out string column, out object? value)
    {
        column = string.Empty;
        value = null;
        var result = _result;
        var rowIndex = _grid.SelectedIndex;
        var columnIndex = _grid.CurrentColumn is { } current ? _grid.Columns.IndexOf(current) : -1;
        if (result is null || rowIndex < 0 || rowIndex >= result.Rows.Count
            || columnIndex < 0 || columnIndex >= result.Columns.Count)
        {
            return false;
        }

        column = result.Columns[columnIndex].Name;
        value = result.Rows[rowIndex][columnIndex];
        return true;
    }

    /// <summary>当前单元格按显示规则转文本；二进制转十六进制，超长截断。</summary>
    public bool TryGetCurrentCellText(out string column, out string text)
    {
        if (!TryGetCurrentCell(out column, out var value))
        {
            text = string.Empty;
            return false;
        }

        text = value switch
        {
            null => "NULL",
            byte[] bytes => System.Convert.ToHexString(bytes),
            _ => System.Convert.ToString(value) ?? string.Empty,
        };
        if (text.Length > 100_000)
        {
            text = text[..100_000] + Environment.NewLine + "-- 已截断，仅显示前 100000 字符";
        }

        return true;
    }

    /// <summary>选中某一行（按可见顺序）。</summary>
    public void SelectRow(int index)
    {
        if (index >= 0 && index < _rows.Count)
        {
            _grid.SelectedIndex = index;
        }
    }

    /// <summary>切回某个结果集时恢复选中行。</summary>
    public void RestoreRow(int index) => SelectRow(index);

    /// <summary>在当前结果里按单元格文本查找，命中即选中；从当前单元格之后开始，找不到返回 false。</summary>
    public bool FindNext(string needle, bool forward)
    {
        if (string.IsNullOrWhiteSpace(needle) || _result is null || _rows.Count == 0 || _result.Columns.Count == 0)
        {
            return false;
        }

        var columns = _result.Columns.Count;
        var total = _rows.Count * columns;
        var row = Math.Clamp(_grid.SelectedIndex, 0, _rows.Count - 1);
        var column = Math.Clamp(CurrentOutputColumn, 0, columns - 1);
        var origin = row * columns + column;
        for (var step = 1; step <= total; step++)
        {
            var position = forward ? (origin + step) % total : ((origin - step) % total + total) % total;
            var candidateRow = position / columns;
            var candidateColumn = position % columns;
            var text = Format(_rows[candidateRow].Current(candidateColumn));
            if (text.Contains(needle.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                SelectCell(candidateRow, candidateColumn);
                return true;
            }
        }

        return false;
    }

    /// <summary>Ctrl+G：按可见行号定位。返回是否命中。</summary>
    public bool GoToRow(int number)
    {
        if (number < 1 || number > _rows.Count)
        {
            return false;
        }

        _grid.SelectedIndex = number - 1;
        _grid.ScrollIntoView(_rows[number - 1], null);
        return true;
    }

    /// <summary>自检：把当前单元格定到某行某列，聚合条据此取列。</summary>
    public void SelectCell(int row, int column)
    {
        if (row >= 0 && row < _rows.Count && column >= 0 && column < _grid.Columns.Count)
        {
            _grid.SelectedIndex = row;
            _grid.CurrentColumn = _grid.Columns[column];
            UpdateAggregation();
        }
    }

    /// <summary>自检：选中全部行并定位某列，聚合条按整页统计。</summary>
    public void SelectAllInColumn(int column)
    {
        if (column >= 0 && column < _grid.Columns.Count && _rows.Count > 0)
        {
            _grid.SelectedIndex = 0;
            try
            {
                _grid.CurrentColumn = _grid.Columns[column];
            }
            catch (InvalidOperationException)
            {
                // 行还没装载时没有 current row，聚合按已选行计算即可
            }

            UpdateAggregation();
        }
    }

    /// <summary>取当前选中行某一列的原始值。</summary>
    public object? SelectedValue(int column)
    {
        var index = _grid.SelectedIndex;
        if (index < 0 || index >= _rows.Count || column < 0 || column >= _rows[index].Values.Length)
        {
            return null;
        }

        return _rows[index].Current(column);
    }

    /// <summary>右键落在哪个单元格，就把它设为当前单元格，避免复制/排序作用到上一次选中列。</summary>
    private void OnGridPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(_grid).Properties.IsRightButtonPressed || e.Source is not Visual source)
        {
            return;
        }

        if (source.FindAncestorOfType<DataGridRow>(includeSelf: true) is { } row)
        {
            _grid.SelectedIndex = row.Index;
        }

        var x = e.GetPosition(_grid).X - _grid.RowHeaderWidth +
            (_grid.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault()?.Offset.X ?? 0);
        if (ColumnAt(x) is { } column)
        {
            _grid.CurrentColumn = column;
        }
    }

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

    internal string DebugEditableOps()
    {
        DebugSelectFirstCell();
        if (!Editable)
        {
            return "READONLY";
        }

        var before = EditCount;
        SetCurrentCellValue(null, "debug-null");
        var afterSet = EditCount;
        RevertCurrentRow();
        var afterRevert = EditCount;
        return "BEFORE=" + before + " SET=" + afterSet + " REVERT=" + afterRevert;
    }

    private void OnGridDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (!_grid.IsReadOnly || e.Source is not Control source)
        {
            return;
        }

        var cell = source.FindAncestorOfType<DataGridCell>(includeSelf: true);
        if (cell is null)
        {
            return;
        }

        var column = _grid.CurrentColumn;
        if (column is not null && _grid.Columns.IndexOf(column) is var index and >= 0)
        {
            CellActivated?.Invoke(index);
        }
    }

    private void OnGridKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.D && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            DuplicateRowRequested?.Invoke();
        }
        else if (e.Key == Key.G && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            GoToRowRequested?.Invoke();
        }
    }

    private ContextMenu BuildContextMenu()
    {
        var menu = new ContextMenu();

        var copy = new MenuItem { Header = "复制为" };

        var insertAll = new MenuItem { Header = "INSERT（全部列）" };
        insertAll.Click += (_, _) => CopySqlRequested?.Invoke("insert-all", SelectedRowIndexes, Array.Empty<string>());
        copy.Items.Add(insertAll);

        var insertSelected = new MenuItem { Header = "INSERT（当前列）" };
        insertSelected.Click += (_, _) => CopySqlRequested?.Invoke("insert-selected", SelectedRowIndexes, SelectedColumnNames);
        copy.Items.Add(insertSelected);

        var update = new MenuItem
        {
            Header = "UPDATE（按主键）",
            IsEnabled = UpdateCopyEnabled,
        };
        if (!UpdateCopyEnabled)
        {
            ToolTip.SetTip(update, UpdateCopyHint);
        }

        update.Click += (_, _) => CopySqlRequested?.Invoke("update", SelectedRowIndexes, Array.Empty<string>());
        copy.Items.Add(update);
        var delete = new MenuItem
        {
            Header = "DELETE（按主键）",
            IsEnabled = UpdateCopyEnabled,
        };
        if (!UpdateCopyEnabled)
        {
            ToolTip.SetTip(delete, UpdateCopyHint);
        }

        delete.Click += (_, _) => CopySqlRequested?.Invoke("delete", SelectedRowIndexes, Array.Empty<string>());
        copy.Items.Add(delete);
        menu.Items.Add(copy);

        var deleteRows = new MenuItem
        {
            Header = "删除选中行…",
            IsEnabled = UpdateCopyEnabled,
        };
        if (!UpdateCopyEnabled)
        {
            ToolTip.SetTip(deleteRows, UpdateCopyHint);
        }

        deleteRows.Click += (_, _) => DeleteRowsRequested?.Invoke();
        menu.Items.Add(deleteRows);

        var showDdl = new MenuItem
        {
            Header = "查看 DDL…",
            IsEnabled = UpdateCopyEnabled,
        };
        showDdl.Click += (_, _) => ShowDdlRequested?.Invoke();
        menu.Items.Add(showDdl);

        _fetchNextItem = new MenuItem { Header = "取下一批（服务端）", IsEnabled = false };
        _fetchNextItem.Click += (_, _) => FetchNextRequested?.Invoke();
        menu.Items.Add(_fetchNextItem);

        var copyValue = new MenuItem { Header = "复制值" };
        var copyCell = new MenuItem { Header = "单元格" };
        copyCell.Click += async (_, _) => await CopyCellAsync();
        copyValue.Items.Add(copyCell);
        var copyRow = new MenuItem { Header = "整行（制表符）" };
        copyRow.Click += async (_, _) => await CopyRowAsync();
        copyValue.Items.Add(copyRow);
        var copyColumn = new MenuItem { Header = "当前列全部值" };
        copyColumn.Click += async (_, _) => await CopyColumnAsync();
        copyValue.Items.Add(copyColumn);
        var copyNames = new MenuItem { Header = "列名（制表符）" };
        copyNames.Click += async (_, _) => await CopyTextAsync(string.Join("\t", ColumnNames));
        copyValue.Items.Add(copyNames);
        var copyMarkdown = new MenuItem { Header = "Markdown 表格" };
        copyMarkdown.Click += async (_, _) => await CopyTextAsync(MarkdownTable());
        copyValue.Items.Add(copyMarkdown);
        var copyTsv = new MenuItem { Header = "文本（含表头，制表符）" };
        copyTsv.Click += async (_, _) => await CopyTextAsync(TsvWithHeader());
        copyValue.Items.Add(copyTsv);
        var copyCsv = new MenuItem { Header = "CSV（含表头）" };
        copyCsv.Click += async (_, _) => await CopyTextAsync(CsvText());
        copyValue.Items.Add(copyCsv);
        var csvSettings = new MenuItem { Header = "CSV 导出设置…" };
        csvSettings.Click += (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is Window owner)
            {
                CsvExportOptionsWindow.ShowFor(owner, CsvOptions);
            }
        };
        copyValue.Items.Add(csvSettings);
        var csvHeader = new MenuItem
        {
            Header = (CsvOptions.IncludeHeader ? "✓ " : string.Empty) + "CSV 含表头",
        };
        csvHeader.Click += (_, _) =>
            SaveCsvOptions(CsvOptions with { IncludeHeader = !CsvOptions.IncludeHeader });
        copyValue.Items.Add(csvHeader);
        var copyHtml = new MenuItem { Header = "HTML 表格" };
        copyHtml.Click += async (_, _) => await CopyTextAsync(HtmlTable());
        copyValue.Items.Add(copyHtml);
        var copyJson = new MenuItem { Header = "JSON 数组" };
        copyJson.Click += async (_, _) => await CopyTextAsync(JsonArray());
        copyValue.Items.Add(copyJson);
        var copyJsonRow = new MenuItem { Header = "当前行 JSON" };
        copyJsonRow.Click += async (_, _) => await CopyTextAsync(JsonFirstRow());
        copyValue.Items.Add(copyJsonRow);
        var copyInList = new MenuItem { Header = "当前列 IN 列表" };
        copyInList.Click += async (_, _) => await CopyTextAsync(CurrentColumnInList());
        copyValue.Items.Add(copyInList);
        var copyColumnList = new MenuItem { Header = "列名（逗号分隔）" };
        copyColumnList.Click += async (_, _) => await CopyTextAsync(string.Join(", ", ColumnNames));
        copyValue.Items.Add(copyColumnList);
        var copyValues = new MenuItem { Header = "SQL VALUES 列表" };
        copyValues.Click += async (_, _) => await CopyTextAsync(ValuesList());
        copyValue.Items.Add(copyValues);
        var copyCoordinate = new MenuItem { Header = "单元格坐标（列[行]）" };
        copyCoordinate.Click += async (_, _) => await CopyTextAsync(CurrentCellCoordinate());
        copyValue.Items.Add(copyCoordinate);
        var copyType = new MenuItem { Header = "当前列定义（名 类型）" };
        copyType.Click += async (_, _) => await CopyTextAsync(CurrentColumnDefinition());
        copyValue.Items.Add(copyType);
        menu.Items.Add(copyValue);

        var extended = new MenuItem { Header = "复制为扩展格式" };
        foreach (var (title, format) in ExtendedFormats())
        {
            var captured = format;
            var item = new MenuItem { Header = title };
            item.Click += async (_, _) => await CopyTextAsync(captured());
            extended.Items.Add(item);
        }

        menu.Items.Add(extended);

        var copySort = new MenuItem { Header = "按当前列排序" };
        var ascending = new MenuItem { Header = "升序" };
        ascending.Click += (_, _) => SortCurrentColumn(descending: false);
        copySort.Items.Add(ascending);
        var descending = new MenuItem { Header = "降序" };
        descending.Click += (_, _) => SortCurrentColumn(descending: true);
        copySort.Items.Add(descending);
        menu.Items.Add(copySort);
        var filter = new MenuItem { Header = "筛选" };
        var keepValue = new MenuItem { Header = "只保留当前值" };
        keepValue.Click += (_, _) => FilterCurrentValue(exclude: false);
        filter.Items.Add(keepValue);
        var dropValue = new MenuItem { Header = "排除当前值" };
        dropValue.Click += (_, _) => FilterCurrentValue(exclude: true);
        filter.Items.Add(dropValue);
        var conditionItem = new MenuItem { Header = "按列条件筛选…" };
        conditionItem.Click += (_, _) =>
        {
            var index = CurrentOutputColumn;
            if (index >= 0)
            {
                ColumnConditionRequested?.Invoke(index);
            }
        };
        filter.Items.Add(conditionItem);
        var toggleFilterRow = new MenuItem
        {
            Header = FilterRowVisible ? "隐藏筛选行" : "显示筛选行",
        };
        toggleFilterRow.Click += (_, _) => FilterRowVisible = !FilterRowVisible;
        filter.Items.Add(toggleFilterRow);
        var toggleFiltersEnabled = new MenuItem
        {
            Header = FiltersEnabled ? "停用本地筛选" : "启用本地筛选",
        };
        toggleFiltersEnabled.Click += (_, _) => FiltersEnabled = !FiltersEnabled;
        filter.Items.Add(toggleFiltersEnabled);
        filter.Items.Add(new Separator());
        var clearColumn = new MenuItem { Header = "清除当前列筛选" };
        clearColumn.Click += (_, _) => ClearCurrentColumnFilter();
        filter.Items.Add(clearColumn);
        var clearAll = new MenuItem { Header = "清除全部筛选" };
        clearAll.Click += (_, _) => ClearAllFilters();
        filter.Items.Add(clearAll);
        menu.Items.Add(filter);
        var navigate = new MenuItem { Header = "导航" };
        var firstRow = new MenuItem { Header = "转到首行" };
        firstRow.Click += (_, _) => GoToEdgeRow(last: false);
        navigate.Items.Add(firstRow);
        var lastRow = new MenuItem { Header = "转到末行" };
        lastRow.Click += (_, _) => GoToEdgeRow(last: true);
        navigate.Items.Add(lastRow);
        var selectColumn = new MenuItem { Header = "选中当前列所有行" };
        selectColumn.Click += (_, _) => SelectCurrentColumn();
        navigate.Items.Add(selectColumn);
        menu.Items.Add(navigate);
        var inspect = new MenuItem { Header = "查看大对象…" };
        inspect.Click += (_, _) =>
        {
            if (TryGetCurrentCell(out var column, out var value))
            {
                InspectRequested?.Invoke(column, value);
            }
        };
        menu.Items.Add(inspect);
        var showInEditor = new MenuItem { Header = "在编辑器中打开" };
        showInEditor.Click += (_, _) =>
        {
            if (TryGetCurrentCellText(out var column, out var text))
            {
                EditInEditorRequested?.Invoke(column, text);
            }
        };
        menu.Items.Add(showInEditor);
        var openLink = new MenuItem { Header = "打开链接…" };
        openLink.Click += (_, _) => _ = OpenCurrentLinkAsync();
        menu.Items.Add(openLink);
        var openLocalFile = new MenuItem { Header = "打开本地文件…" };
        openLocalFile.Click += (_, _) => _ = OpenCurrentLocalFileAsync();
        menu.Items.Add(openLocalFile);

        var copyResultSetQuery = new MenuItem { Header = "复制结果查询" };
        copyResultSetQuery.Click += async (_, _) => await CopyResultSetQueryAsync();
        menu.Items.Add(copyResultSetQuery);
        var sendQueryToConsole = new MenuItem { Header = "发送查询到控制台（不执行）" };
        sendQueryToConsole.Click += async (_, _) => await CopyQueryToConsoleAsync();
        menu.Items.Add(sendQueryToConsole);

        var compareCell = new MenuItem { Header = "比较单元格…" };
        compareCell.Click += (_, _) =>
        {
            if (TryGetCurrentCellText(out var column, out var text))
            {
                CompareCellRequested?.Invoke(column, text);
            }
        };
        menu.Items.Add(compareCell);
        var editValue = new MenuItem { Header = "编辑值", IsEnabled = Editable };
        var setNull = new MenuItem { Header = "设为 NULL" };
        setNull.Click += (_, _) => SetCurrentCellValue(null, "已设为 NULL，待提交");
        editValue.Items.Add(setNull);
        var setEmpty = new MenuItem { Header = "设为空字符串" };
        setEmpty.Click += (_, _) => SetCurrentCellValue(string.Empty, "已设为空字符串，待提交");
        editValue.Items.Add(setEmpty);
        editValue.Items.Add(new Separator());
        var revertRow = new MenuItem { Header = "撤销当前行改动" };
        revertRow.Click += (_, _) => RevertCurrentRow();
        editValue.Items.Add(revertRow);
        var revertAll = new MenuItem { Header = "撤销所有单元格改动" };
        revertAll.Click += (_, _) => RevertAllEdits();
        editValue.Items.Add(revertAll);
        var insertUuid = new MenuItem { Header = "插入随机 UUID", IsEnabled = Editable };
        insertUuid.Click += (_, _) => InsertRandomUuid();
        editValue.Items.Add(insertUuid);
        var setDefault = new MenuItem { Header = "设为 DEFAULT", IsEnabled = Editable };
        setDefault.Click += (_, _) => SetCurrentCellValue(DefaultCellValue.Instance, "已设为列默认值，待提交");
        editValue.Items.Add(setDefault);
        var nowExpression = new MenuItem { Header = "插入 NOW() 表达式", IsEnabled = Editable };
        nowExpression.Click += (_, _) => InsertNowExpression();
        editValue.Items.Add(nowExpression);
        var loadFile = new MenuItem { Header = "从文件载入…", IsEnabled = Editable };
        loadFile.Click += (_, _) => _ = LoadFileAsync();
        editValue.Items.Add(loadFile);
        menu.Items.Add(editValue);
        var duplicate = new MenuItem { Header = "复制行…" };
        duplicate.Click += (_, _) => DuplicateRowRequested?.Invoke();
        menu.Items.Add(duplicate);
        var referencing = new MenuItem { Header = "查找引用当前行的表…" };
        referencing.Click += (_, _) => ReferencingRowsRequested?.Invoke();
        menu.Items.Add(referencing);

        menu.Items.Add(new Separator());
        var renameCurrent = new MenuItem { Header = "重命名列…" };
        renameCurrent.Click += (_, _) =>
        {
            var index = CurrentOutputColumn;
            if (index >= 0)
            {
                RenameColumnRequested?.Invoke(index, DisplayColumnNameAt(index));
            }
        };
        menu.Items.Add(renameCurrent);
        var cloneColumn = new MenuItem { Header = "克隆此列" };
        cloneColumn.Click += (_, _) => CloneCurrentColumn();
        menu.Items.Add(cloneColumn);
        var removeClone = new MenuItem { Header = "删除克隆列", IsEnabled = CurrentColumnIsClone };
        removeClone.Click += (_, _) => RemoveCurrentCloneColumn();
        menu.Items.Add(removeClone);

        var languageMenu = new MenuItem { Header = "列语言" };
        foreach (var language in ColumnMarkerMap.LanguageValues)
        {
            var captured = language;
            var active = ColumnLanguage(CurrentOutputColumn) == captured;
            var item = new MenuItem { Header = (active ? "✓ " : string.Empty) + captured };
            item.Click += (_, _) => SetColumnLanguage(CurrentOutputColumn, captured);
            languageMenu.Items.Add(item);
        }

        var clearLanguage = new MenuItem { Header = "清除语言标记" };
        clearLanguage.Click += (_, _) => SetColumnLanguage(CurrentOutputColumn, null);
        languageMenu.Items.Add(clearLanguage);
        menu.Items.Add(languageMenu);

        var encodingMenu = new MenuItem { Header = "列编码" };
        foreach (var encoding in ColumnMarkerMap.EncodingValues)
        {
            var captured = encoding;
            var active = ColumnEncoding(CurrentOutputColumn) == captured;
            var item = new MenuItem { Header = (active ? "✓ " : string.Empty) + captured };
            item.Click += (_, _) => SetColumnEncoding(CurrentOutputColumn, captured);
            encodingMenu.Items.Add(item);
        }

        var clearEncoding = new MenuItem { Header = "清除编码标记" };
        clearEncoding.Click += (_, _) => SetColumnEncoding(CurrentOutputColumn, null);
        encodingMenu.Items.Add(clearEncoding);
        menu.Items.Add(encodingMenu);
        var hideCurrent = new MenuItem { Header = "隐藏当前列" };
        hideCurrent.Click += (_, _) => HideCurrentColumn();
        menu.Items.Add(hideCurrent);
        var hideOthers = new MenuItem { Header = "隐藏其他列" };
        hideOthers.Click += (_, _) => HideOtherColumns();
        menu.Items.Add(hideOthers);
        var filterByCell = new MenuItem { Header = "只显示当前单元格值" };
        filterByCell.Click += (_, _) => FilterByCurrentCell();
        menu.Items.Add(filterByCell);
        var clearColumnFilter = new MenuItem { Header = "清除当前列筛选" };
        clearColumnFilter.Click += (_, _) =>
        {
            var index = CurrentOutputColumn;
            if (index >= 0 && HasValueFilter(index))
            {
                SetValueFilter(index, null);
                StatusRequested?.Invoke("已清除 " + ColumnNameAt(index) + " 的筛选");
            }
        };
        menu.Items.Add(clearColumnFilter);
        var groupSummary = new MenuItem { Header = "按当前列分组统计…" };
        groupSummary.Click += (_, _) => _ = ShowGroupSummaryAsync();
        menu.Items.Add(groupSummary);
        var autoFit = new MenuItem { Header = "自动列宽" };
        autoFit.Click += (_, _) => AutoFitColumns();
        menu.Items.Add(autoFit);
        var resetWidths = new MenuItem { Header = "恢复默认列宽" };
        resetWidths.Click += (_, _) => ResetColumnWidths();
        menu.Items.Add(resetWidths);
        var freeze = new MenuItem { Header = "冻结到当前列" };
        freeze.Click += (_, _) => FreezeThroughCurrent();
        menu.Items.Add(freeze);
        var unfreeze = new MenuItem { Header = "取消冻结" };
        unfreeze.Click += (_, _) => UnfreezeColumns();
        menu.Items.Add(unfreeze);
        var unpinAll = new MenuItem { Header = "取消全部固定" };
        unpinAll.Click += (_, _) => UnpinAllColumns();
        menu.Items.Add(unpinAll);
        var moveLeft = new MenuItem { Header = "当前列左移" };
        moveLeft.Click += (_, _) => MoveCurrentColumn(-1);
        menu.Items.Add(moveLeft);
        var moveRight = new MenuItem { Header = "当前列右移" };
        moveRight.Click += (_, _) => MoveCurrentColumn(1);
        menu.Items.Add(moveRight);
        var restoreOrder = new MenuItem { Header = "恢复列原始顺序" };
        restoreOrder.Click += (_, _) => RestoreOriginalOrder();
        menu.Items.Add(restoreOrder);
        var unpinSelected = new MenuItem { Header = "取消当前列固定" };
        unpinSelected.Click += (_, _) => UnpinSelectedColumn();
        menu.Items.Add(unpinSelected);
        var clearCell = new MenuItem { Header = "清空当前单元格改动" };
        clearCell.Click += (_, _) => ClearCurrentCellEdit();
        menu.Items.Add(clearCell);
        var clearSort = new MenuItem { Header = "清除本地排序" };
        clearSort.Click += (_, _) => ClearLocalSort();
        menu.Items.Add(clearSort);
        var clearServerSort = new MenuItem { Header = "清除全部排序（回库）" };
        clearServerSort.Click += (_, _) => ClearSortRequested?.Invoke();
        menu.Items.Add(clearServerSort);
        var countRows = new MenuItem { Header = "统计行数" };
        countRows.Click += (_, _) => ReportRowCount();
        menu.Items.Add(countRows);
        var pageStatus = new MenuItem { Header = "分页状态" };
        pageStatus.Click += (_, _) => StatusRequested?.Invoke(PageStatus());
        menu.Items.Add(pageStatus);
        var toggleAggregate = new MenuItem
        {
            Header = _aggregateBar?.IsVisible == true ? "隐藏聚合条" : "显示聚合条",
        };
        toggleAggregate.Click += (_, _) => ToggleAggregation();
        menu.Items.Add(toggleAggregate);
        var copyAggregate = new MenuItem { Header = "复制聚合结果" };
        copyAggregate.Click += (_, _) => _ = CopyAggregationAsync();
        menu.Items.Add(copyAggregate);
        var enableAllAggregators = new MenuItem { Header = "为全部列开启聚合" };
        enableAllAggregators.Click += (_, _) => EnableAllAggregators();
        menu.Items.Add(enableAllAggregators);
        var disableAllAggregators = new MenuItem { Header = "关闭全部列聚合" };
        disableAllAggregators.Click += (_, _) => DisableAllAggregators();
        menu.Items.Add(disableAllAggregators);
        var copyAggregatorSettings = new MenuItem { Header = "复制聚合设置" };
        copyAggregatorSettings.Click += (_, _) => _ = CopyAggregatorSettingsAsync();
        menu.Items.Add(copyAggregatorSettings);
        var closeChart = new MenuItem { Header = "关闭图表" };
        closeChart.Click += (_, _) => CloseChart();
        menu.Items.Add(closeChart);
        var copyRowValues = new MenuItem { Header = "复制当前行（制表分隔）" };
        copyRowValues.Click += (_, _) => _ = CopyCurrentRowAsync();
        menu.Items.Add(copyRowValues);
        var copyColumnValues = new MenuItem { Header = "复制当前列（每行一个值）" };
        copyColumnValues.Click += (_, _) => _ = CopyCurrentColumnAsync();
        menu.Items.Add(copyColumnValues);
        var copyCellSql = new MenuItem { Header = "复制为 SQL 表达式" };
        copyCellSql.Click += (_, _) => _ = CopyCurrentCellSqlAsync();
        menu.Items.Add(copyCellSql);
        var copyWhere = new MenuItem { Header = "复制为 WHERE 条件" };
        copyWhere.Click += (_, _) => _ = CopyCurrentCellWhereAsync();
        menu.Items.Add(copyWhere);
        var copyColumnNames = new MenuItem { Header = "复制列名清单" };
        copyColumnNames.Click += (_, _) => _ = CopyColumnNamesAsync();
        menu.Items.Add(copyColumnNames);
        menu.Items.Add(new Separator());
        var hideEmpty = new MenuItem { Header = "隐藏空列" };
        hideEmpty.Click += (_, _) => HideEmptyColumns();
        menu.Items.Add(hideEmpty);
        var showAll = new MenuItem { Header = "显示全部列" };
        showAll.Click += (_, _) => ShowAllColumns();
        menu.Items.Add(showAll);
        var resetView = new MenuItem { Header = "重置视图" };
        resetView.Click += (_, _) => ResetView();
        menu.Items.Add(resetView);
        var transpose = new MenuItem { Header = "转置视图…" };
        transpose.Click += (_, _) => TransposeRequested?.Invoke();
        menu.Items.Add(transpose);
        var treeTable = new MenuItem { Header = "树形表视图…" };
        treeTable.Click += (_, _) =>
        {
            var index = CurrentOutputColumn;
            if (index < 0)
            {
                StatusRequested?.Invoke("先选中要分组的列");
                return;
            }

            if (TopLevel.GetTopLevel(this) is Window owner)
            {
                GridTreeWindow.ShowFor(DisplayColumnNameAt(index), BuildTreeNodes(index), owner);
            }
        };
        menu.Items.Add(treeTable);

        var extractor = new MenuItem { Header = "以提取器查看…" };
        extractor.Click += (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is not Window owner)
            {
                return;
            }

            var (columns, rows, index) = BuildExtractor();
            if (columns.Length == 0)
            {
                StatusRequested?.Invoke("没有可展示的结果");
                return;
            }

            GridExtractorWindow.ShowFor(owner, "结果", columns, rows, index);
        };
        menu.Items.Add(extractor);

        AddGrid4MenuItems(menu);

        menu.Items.Add(new Separator());
        var formats = new[] { "CSV", "XLSX", "JSON", "INSERT" };
        var ordered = formats.OrderByDescending(format =>
            format.Equals(DefaultExportFormat, StringComparison.OrdinalIgnoreCase));
        foreach (var format in ordered)
        {
            var isDefault = format.Equals(DefaultExportFormat, StringComparison.OrdinalIgnoreCase);
            var item = new MenuItem { Header = "导出为 " + format + (isDefault ? "（默认）" : string.Empty) + "…" };
            var captured = format.ToLowerInvariant();
            item.Click += (_, _) => ExportRequested?.Invoke(captured);
            menu.Items.Add(item);
        }

        return menu;
    }

    public void GoToAdjacentNull(bool forward, bool nonNull)
    {
        var column = CurrentOutputColumn;
        if (column < 0 || _rows.Count == 0)
        {
            StatusRequested?.Invoke("先定位到有结果的列");
            return;
        }

        var start = Math.Clamp(_grid.SelectedIndex, 0, _rows.Count - 1);
        for (var step = 1; step <= _rows.Count; step++)
        {
            var index = forward
                ? (start + step) % _rows.Count
                : (start - step + _rows.Count * 2) % _rows.Count;
            var isNull = _rows[index].Current(column) is null or DBNull;
            if (isNull == !nonNull)
            {
                _grid.SelectedIndex = index;
                _grid.CurrentColumn = _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == column);
                _grid.ScrollIntoView(_rows[index], _grid.CurrentColumn!);
                StatusRequested?.Invoke((nonNull ? "非 NULL" : "NULL") + "：第 " + _rows[index].Number + " 行");
                return;
            }
        }

        StatusRequested?.Invoke(nonNull ? "当前列没有非 NULL 值" : "当前列没有 NULL 值");
    }

    public void GoToColumnEdge(bool last)
    {
        var column = CurrentOutputColumn;
        if (column < 0 || _rows.Count == 0)
        {
            StatusRequested?.Invoke("先定位到有结果的列");
            return;
        }

        var index = last ? _rows.Count - 1 : 0;
        _grid.SelectedIndex = index;
        _grid.CurrentColumn = _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == column);
        _grid.ScrollIntoView(_rows[index], _grid.CurrentColumn!);
        StatusRequested?.Invoke((last ? "当前列最后一个值" : "当前列第一个值") + "：第 " + _rows[index].Number + " 行");
    }

    private void GoToEdgeRow(bool last)
    {
        if (_rows.Count == 0)
        {
            return;
        }

        var index = last ? _rows.Count - 1 : 0;
        _grid.SelectedIndex = index;
        _grid.ScrollIntoView(_rows[index], null);
    }

    private void SelectCurrentColumn()
    {
        if (_rows.Count == 0 || CurrentColumnIndex < 0)
        {
            return;
        }

        _grid.SelectedItems.Clear();
        foreach (var row in _rows)
        {
            _grid.SelectedItems.Add(row);
        }

        _grid.CurrentColumn = _grid.Columns[CurrentColumnIndex];
        UpdateAggregation();
    }

    private string CurrentCellCoordinate()
    {
        if (!TryGetCurrentCell(out var column, out _) || CurrentRowNumber <= 0)
        {
            return string.Empty;
        }

        return column + "[" + CurrentRowNumber + "]";
    }

    /// <summary>清空当前单元格的待提交改动，回到原始值；不动其他单元格。</summary>
    public bool ClearCurrentCellEdit()
    {
        var rowIndex = _grid.SelectedIndex;
        var column = CurrentOutputColumn;
        if (rowIndex < 0 || rowIndex >= _rows.Count || column < 0)
        {
            StatusRequested?.Invoke("先选中一个单元格");
            return false;
        }

        var row = _rows[rowIndex];
        if (!row.Pending.Remove(column))
        {
            StatusRequested?.Invoke("当前单元格没有待提交改动");
            return false;
        }

        row.Cells[column].Refresh();
        EditsChanged?.Invoke();
        StatusRequested?.Invoke("已清空当前单元格改动");
        return true;
    }

    private void SetCurrentCellValue(object? value, string message)
    {
        if (!Editable)
        {
            StatusRequested?.Invoke("当前结果不可编辑");
            return;
        }

        var row = _grid.SelectedIndex;
        var column = CurrentColumnIndex;
        if (row < 0 || row >= _rows.Count || column < 0)
        {
            StatusRequested?.Invoke("先选中一个单元格");
            return;
        }

        SetCellValue(row, column, value);
        StatusRequested?.Invoke(message);
    }

    private void RevertCurrentRow()
    {
        var index = _grid.SelectedIndex;
        if (index < 0 || index >= _rows.Count)
        {
            StatusRequested?.Invoke("先选中一行");
            return;
        }

        var row = _rows[index];
        if (row.Pending.Count == 0)
        {
            StatusRequested?.Invoke("当前行没有待提交改动");
            return;
        }

        PushUndo();
        row.Pending.Clear();
        foreach (var cell in row.Cells)
        {
            cell.Refresh();
        }

        EditsChanged?.Invoke();
        StatusRequested?.Invoke("已撤销当前行的待提交改动");
    }

    internal void DebugSelectFirstCell()
    {
        if (_grid.Columns.Count > 0)
        {
            _grid.SelectedIndex = 0;
            _grid.CurrentColumn = _grid.Columns[0];
        }
    }

    internal void DebugOpenContextMenu()
    {
        DebugSelectFirstCell();
        _grid.ContextMenu?.Open(_grid);
    }

    internal string DebugCopySamples()
    {
        if (_result is null || _rows.Count == 0)
        {
            return "empty";
        }

        var row = _rows[0];
        var rowText = string.Join("\t", Enumerable.Range(0, _result.Columns.Count)
            .Select(column => Format(row.Current(column))));
        var columnText = string.Join(";", _rows.Select(item => Format(item.Current(0))));
        return "ROW=" + rowText.ReplaceLineEndings("<br>") +
               " NAMES=" + string.Join("\t", ColumnNames) +
               " COL0=" + columnText.ReplaceLineEndings("<br>") +
               " MD=" + MarkdownTable().ReplaceLineEndings("<br>") +
               " CSV=" + CsvText().ReplaceLineEndings("<br>") +
               " TSV=" + TsvWithHeader().ReplaceLineEndings("<br>") +
               " HTML=" + HtmlTable().ReplaceLineEndings("<br>") +
               " JSON=" + JsonArray().ReplaceLineEndings("<br>") +
               " JSONROW=" + JsonFirstRow().ReplaceLineEndings("<br>") +
               " IN=" + CurrentColumnInList() +
               " VALUES=" + ValuesList().ReplaceLineEndings("<br>");
    }

    private void OnLoadingRow(object? sender, DataGridRowEventArgs e)
    {
        // 行头只保留行号；DataGrip 没有把复选框塞进表格行头。
        if (e.Row.DataContext is DataRow row)
        {
            e.Row.Header = new TextBlock
            {
                Text = row.Number.ToString(CultureInfo.InvariantCulture),
                FontSize = 11,
                Foreground = Palette.RowNumber,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
            };
        }
    }

    private void OnCellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
    {
        if (_suppressEdit || e.EditAction != DataGridEditAction.Commit)
        {
            return;
        }

        if (e.Row.DataContext is not DataRow row || e.Column.Tag is not int column)
        {
            return;
        }

        var columns = _result?.Columns;
        var typeName = columns is not null && column < columns.Count ? columns[column].TypeName : null;
        var shape = ValueRules.Classify(typeName);
        var text = string.Empty;
        if (e.EditingElement is CellValueEditor editor)
        {
            text = editor.Text;
        }

        var problem = ValueRules.Validate(typeName, text);
        if (problem is null)
        {
            row.Invalid.Remove(column);
        }
        else
        {
            row.Invalid[column] = problem;
        }

        PushUndo();
        object? pending = shape == ValueShape.Binary ? text : Convert(text, row.Values[column]);
        if (ExpressionMode && !string.IsNullOrEmpty(text))
        {
            pending = SqlExpressionCellValue.Custom(text);
        }

        row.Pending[column] = pending;
        row.Cells[column].Refresh();
        EditsChanged?.Invoke();
    }
}
