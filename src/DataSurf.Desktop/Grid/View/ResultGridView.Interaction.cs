using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.VisualTree;
using DataSurf.Core.Values;
using DataSurf.Desktop.Localization;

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
            text = text[..100_000] + Environment.NewLine + Ui.T("Grid Truncated Prefix Note", 100_000);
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
            var text = Format(_rows[candidateRow].Current(candidateColumn),
                _rows[candidateRow].TypeNameAt(candidateColumn));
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

        var x = e.GetPosition(_grid).X - _grid.RowHeaderWidth +
            (_grid.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault()?.Offset.X ?? 0);
        if (ColumnAt(x) is { } column)
        {
            _grid.CurrentColumn = column;
        }

        // 表头右键走列头专用菜单；单元格/行右键才进旧菜单。
        if (TryOpenHeaderContextMenu(source, e))
        {
            return;
        }

        if (source.FindAncestorOfType<DataGridRow>(includeSelf: true) is { } row)
        {
            _grid.SelectedIndex = row.Index;
        }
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
        if (TryHandleBooleanQuickKey(e))
        {
            return;
        }

        if (TryHandleHeaderMenuKeys(e))
        {
            return;
        }

        var modifiers = e.KeyModifiers;
        if (e.Key == Key.D && modifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            DuplicateRowRequested?.Invoke();
        }
        else if (e.Key == Key.G && modifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            GoToRowRequested?.Invoke();
        }
    }

    private ContextMenu BuildContextMenu()
    {
        var menu = new ContextMenu();

        var copy = new MenuItem { Header = Ui.T("Grid Copy As") };

        var insertAll = new MenuItem { Header = Ui.T("Grid Copy Insert All Columns") };
        insertAll.Click += (_, _) => CopySqlRequested?.Invoke("insert-all", SelectedRowIndexes, Array.Empty<string>());
        copy.Items.Add(insertAll);

        var insertSelected = new MenuItem { Header = Ui.T("Grid Copy Insert Current Columns") };
        insertSelected.Click += (_, _) => CopySqlRequested?.Invoke("insert-selected", SelectedRowIndexes, SelectedColumnNames);
        copy.Items.Add(insertSelected);

        var update = new MenuItem
        {
            Header = Ui.T("Grid Copy Update By Primary Key"),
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
            Header = Ui.T("Grid Copy Delete By Primary Key"),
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
            Header = Ui.T("Grid Delete Selected Rows…"),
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
            Header = Ui.T("View DDL…"),
            IsEnabled = UpdateCopyEnabled,
        };
        showDdl.Click += (_, _) => ShowDdlRequested?.Invoke();
        menu.Items.Add(showDdl);

        _fetchNextItem = new MenuItem { Header = Ui.T("Grid Fetch Next Server Batch"), IsEnabled = false };
        _fetchNextItem.Click += (_, _) => FetchNextRequested?.Invoke();
        menu.Items.Add(_fetchNextItem);

        var copyValue = new MenuItem { Header = Ui.T("Grid Copy Value") };
        var copyCell = new MenuItem { Header = Ui.T("Grid Copy Cell") };
        copyCell.Click += async (_, _) => await CopyCellAsync();
        copyValue.Items.Add(copyCell);
        var copyRow = new MenuItem { Header = Ui.T("Grid Copy Row Tabs") };
        copyRow.Click += async (_, _) => await CopyRowAsync();
        copyValue.Items.Add(copyRow);
        var copyColumn = new MenuItem { Header = Ui.T("Grid Copy Column Values") };
        copyColumn.Click += async (_, _) => await CopyColumnAsync();
        copyValue.Items.Add(copyColumn);
        var copyNames = new MenuItem { Header = Ui.T("Grid Copy Column Names Tabs") };
        copyNames.Click += async (_, _) => await CopyTextAsync(string.Join("\t", ColumnNames));
        copyValue.Items.Add(copyNames);
        var copyMarkdown = new MenuItem { Header = Ui.T("Grid Copy Markdown Table") };
        copyMarkdown.Click += async (_, _) => await CopyTextAsync(MarkdownTable());
        copyValue.Items.Add(copyMarkdown);
        var copyTsv = new MenuItem { Header = Ui.T("Grid Copy Tsv With Header") };
        copyTsv.Click += async (_, _) => await CopyTextAsync(TsvWithHeader());
        copyValue.Items.Add(copyTsv);
        var copyCsv = new MenuItem { Header = Ui.T("Grid Copy Csv With Header") };
        copyCsv.Click += async (_, _) => await CopyTextAsync(CsvText());
        copyValue.Items.Add(copyCsv);
        var csvSettings = new MenuItem { Header = Ui.T("Grid Csv Export Options…") };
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
            Header = (CsvOptions.IncludeHeader ? "✓ " : string.Empty) + Ui.T("Grid Csv Include Header"),
        };
        csvHeader.Click += (_, _) =>
            SaveCsvOptions(CsvOptions with { IncludeHeader = !CsvOptions.IncludeHeader });
        copyValue.Items.Add(csvHeader);
        var copyHtml = new MenuItem { Header = Ui.T("Grid Copy Html Table") };
        copyHtml.Click += async (_, _) => await CopyTextAsync(HtmlTable());
        copyValue.Items.Add(copyHtml);
        var copyJson = new MenuItem { Header = Ui.T("Grid Copy Json Array") };
        copyJson.Click += async (_, _) => await CopyTextAsync(JsonArray());
        copyValue.Items.Add(copyJson);
        var copyJsonRow = new MenuItem { Header = Ui.T("Grid Copy Current Row Json") };
        copyJsonRow.Click += async (_, _) => await CopyTextAsync(JsonFirstRow());
        copyValue.Items.Add(copyJsonRow);
        var copyInList = new MenuItem { Header = Ui.T("Grid Copy Current Column In List") };
        copyInList.Click += async (_, _) => await CopyTextAsync(CurrentColumnInList());
        copyValue.Items.Add(copyInList);
        var copyColumnList = new MenuItem { Header = Ui.T("Grid Copy Column Names Comma") };
        copyColumnList.Click += async (_, _) => await CopyTextAsync(string.Join(", ", ColumnNames));
        copyValue.Items.Add(copyColumnList);
        var copyValues = new MenuItem { Header = Ui.T("Grid Copy Sql Values List") };
        copyValues.Click += async (_, _) => await CopyTextAsync(ValuesList());
        copyValue.Items.Add(copyValues);
        var copyCoordinate = new MenuItem { Header = Ui.T("Grid Copy Cell Coordinate") };
        copyCoordinate.Click += async (_, _) => await CopyTextAsync(CurrentCellCoordinate());
        copyValue.Items.Add(copyCoordinate);
        var copyType = new MenuItem { Header = Ui.T("Grid Copy Column Definition") };
        copyType.Click += async (_, _) => await CopyTextAsync(CurrentColumnDefinition());
        copyValue.Items.Add(copyType);
        menu.Items.Add(copyValue);

        var extended = new MenuItem { Header = Ui.T("Grid Copy Extended Formats") };
        foreach (var (title, format) in ExtendedFormats())
        {
            var captured = format;
            var item = new MenuItem { Header = title };
            item.Click += async (_, _) => await CopyTextAsync(captured());
            extended.Items.Add(item);
        }

        menu.Items.Add(extended);

        var copySort = new MenuItem { Header = Ui.T("Grid Sort By Current Column") };
        var ascending = new MenuItem { Header = Ui.T("Grid Sort Ascending") };
        ascending.Click += (_, _) => SortCurrentColumn(descending: false);
        copySort.Items.Add(ascending);
        var descending = new MenuItem { Header = Ui.T("Grid Sort Descending") };
        descending.Click += (_, _) => SortCurrentColumn(descending: true);
        copySort.Items.Add(descending);
        menu.Items.Add(copySort);
        var filter = new MenuItem { Header = Ui.T("Filter") };
        var keepValue = new MenuItem { Header = Ui.T("Grid Filter Keep Current Value") };
        keepValue.Click += (_, _) => FilterCurrentValue(exclude: false);
        filter.Items.Add(keepValue);
        var dropValue = new MenuItem { Header = Ui.T("Grid Filter Exclude Current Value") };
        dropValue.Click += (_, _) => FilterCurrentValue(exclude: true);
        filter.Items.Add(dropValue);
        var conditionItem = new MenuItem { Header = Ui.T("Filter by Column…") };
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
            Header = FilterRowVisible ? Ui.T("Grid Filter Hide Row") : Ui.T("Grid Filter Show Row"),
        };
        toggleFilterRow.Click += (_, _) => FilterRowVisible = !FilterRowVisible;
        filter.Items.Add(toggleFilterRow);
        var toggleFiltersEnabled = new MenuItem
        {
            Header = FiltersEnabled ? Ui.T("Grid Filters Disable") : Ui.T("Grid Filters Enable"),
        };
        toggleFiltersEnabled.Click += (_, _) => FiltersEnabled = !FiltersEnabled;
        filter.Items.Add(toggleFiltersEnabled);
        filter.Items.Add(new Separator());
        var clearColumn = new MenuItem { Header = Ui.T("Grid Filter Clear Current Column") };
        clearColumn.Click += (_, _) => ClearCurrentColumnFilter();
        filter.Items.Add(clearColumn);
        var clearAll = new MenuItem { Header = Ui.T("Grid Filter Clear All") };
        clearAll.Click += (_, _) => ClearAllFilters();
        filter.Items.Add(clearAll);
        menu.Items.Add(filter);
        var navigate = new MenuItem { Header = Ui.T("Keymap Group Navigation") };
        var firstRow = new MenuItem { Header = Ui.T("Grid Go To First Row") };
        firstRow.Click += (_, _) => GoToEdgeRow(last: false);
        navigate.Items.Add(firstRow);
        var lastRow = new MenuItem { Header = Ui.T("Grid Go To Last Row") };
        lastRow.Click += (_, _) => GoToEdgeRow(last: true);
        navigate.Items.Add(lastRow);
        var selectColumn = new MenuItem { Header = Ui.T("Grid Select All Rows In Column") };
        selectColumn.Click += (_, _) => SelectCurrentColumn();
        navigate.Items.Add(selectColumn);
        menu.Items.Add(navigate);
        var inspect = new MenuItem { Header = Ui.T("Grid Inspect Large Object…") };
        inspect.Click += (_, _) =>
        {
            if (TryGetCurrentCell(out var column, out var value))
            {
                InspectRequested?.Invoke(column, value);
            }
        };
        menu.Items.Add(inspect);
        var showInEditor = new MenuItem { Header = Ui.T("Grid Open In Editor") };
        showInEditor.Click += (_, _) =>
        {
            if (TryGetCurrentCellText(out var column, out var text))
            {
                EditInEditorRequested?.Invoke(column, text);
            }
        };
        menu.Items.Add(showInEditor);
        var openLink = new MenuItem { Header = Ui.T("Grid Open Link…") };
        openLink.Click += (_, _) => _ = OpenCurrentLinkAsync();
        menu.Items.Add(openLink);
        var openLocalFile = new MenuItem { Header = Ui.T("Grid Open Local File…") };
        openLocalFile.Click += (_, _) => _ = OpenCurrentLocalFileAsync();
        menu.Items.Add(openLocalFile);

        var copyResultSetQuery = new MenuItem { Header = Ui.T("Copy Result Query") };
        copyResultSetQuery.Click += async (_, _) => await CopyResultSetQueryAsync();
        menu.Items.Add(copyResultSetQuery);
        var sendQueryToConsole = new MenuItem { Header = Ui.T("Grid Send Query To Console") };
        sendQueryToConsole.Click += async (_, _) => await CopyQueryToConsoleAsync();
        menu.Items.Add(sendQueryToConsole);

        var compareCell = new MenuItem { Header = Ui.T("Grid Compare Cells…") };
        compareCell.Click += (_, _) =>
        {
            if (TryGetCurrentCellText(out var column, out var text))
            {
                CompareCellRequested?.Invoke(column, text);
            }
        };
        menu.Items.Add(compareCell);
        var editValue = new MenuItem { Header = Ui.T("Grid Edit Value"), IsEnabled = Editable };
        var setNull = new MenuItem { Header = Ui.T("Grid Set Null") };
        setNull.Click += (_, _) => SetCurrentCellValue(null, Ui.T("Grid Set Null Pending"));
        editValue.Items.Add(setNull);
        var setEmpty = new MenuItem { Header = Ui.T("Grid Set Empty String") };
        setEmpty.Click += (_, _) => SetCurrentCellValue(string.Empty, Ui.T("Grid Set Empty String Pending"));
        editValue.Items.Add(setEmpty);
        editValue.Items.Add(new Separator());
        var revertRow = new MenuItem { Header = Ui.T("Grid Revert Row Edit") };
        revertRow.Click += (_, _) => RevertCurrentRow();
        editValue.Items.Add(revertRow);
        var revertAll = new MenuItem { Header = Ui.T("Grid Revert All Edits") };
        revertAll.Click += (_, _) => RevertAllEdits();
        editValue.Items.Add(revertAll);
        var insertUuid = new MenuItem { Header = Ui.T("Grid Insert Random Uuid"), IsEnabled = Editable };
        insertUuid.Click += (_, _) => InsertRandomUuid();
        editValue.Items.Add(insertUuid);
        var setDefault = new MenuItem { Header = Ui.T("Grid Set Default"), IsEnabled = Editable };
        setDefault.Click += (_, _) => SetCurrentCellValue(DefaultCellValue.Instance, Ui.T("Grid Set Default Pending"));
        editValue.Items.Add(setDefault);
        var nowExpression = new MenuItem { Header = Ui.T("Grid Insert Now Expression"), IsEnabled = Editable };
        nowExpression.Click += (_, _) => InsertNowExpression();
        editValue.Items.Add(nowExpression);
        var loadFile = new MenuItem { Header = Ui.T("Grid Load From File…"), IsEnabled = Editable };
        loadFile.Click += (_, _) => _ = LoadFileAsync();
        editValue.Items.Add(loadFile);
        menu.Items.Add(editValue);
        var duplicate = new MenuItem { Header = Ui.T("Grid Duplicate Row…") };
        duplicate.Click += (_, _) => DuplicateRowRequested?.Invoke();
        menu.Items.Add(duplicate);
        var referencing = new MenuItem { Header = Ui.T("Grid Find Referencing Tables…") };
        referencing.Click += (_, _) => ReferencingRowsRequested?.Invoke();
        menu.Items.Add(referencing);

        menu.Items.Add(new Separator());
        var renameCurrent = new MenuItem { Header = Ui.T("Grid Rename Column…") };
        renameCurrent.Click += (_, _) =>
        {
            var index = CurrentOutputColumn;
            if (index >= 0)
            {
                RenameColumnRequested?.Invoke(index, DisplayColumnNameAt(index));
            }
        };
        menu.Items.Add(renameCurrent);
        var cloneColumn = new MenuItem { Header = Ui.T("Grid Clone Column") };
        cloneColumn.Click += (_, _) => CloneCurrentColumn();
        menu.Items.Add(cloneColumn);
        var removeClone = new MenuItem { Header = Ui.T("Grid Remove Clone Column"), IsEnabled = CurrentColumnIsClone };
        removeClone.Click += (_, _) => RemoveCurrentCloneColumn();
        menu.Items.Add(removeClone);

        var languageMenu = new MenuItem { Header = Ui.T("Grid Column Language") };
        foreach (var language in ColumnMarkerMap.LanguageValues)
        {
            var captured = language;
            var active = ColumnLanguage(CurrentOutputColumn) == captured;
            var item = new MenuItem { Header = (active ? "✓ " : string.Empty) + captured };
            item.Click += (_, _) => SetColumnLanguage(CurrentOutputColumn, captured);
            languageMenu.Items.Add(item);
        }

        var clearLanguage = new MenuItem { Header = Ui.T("Grid Clear Language Marker") };
        clearLanguage.Click += (_, _) => SetColumnLanguage(CurrentOutputColumn, null);
        languageMenu.Items.Add(clearLanguage);
        menu.Items.Add(languageMenu);

        var encodingMenu = new MenuItem { Header = Ui.T("Grid Column Encoding") };
        foreach (var encoding in ColumnMarkerMap.EncodingValues)
        {
            var captured = encoding;
            var active = ColumnEncoding(CurrentOutputColumn) == captured;
            var item = new MenuItem { Header = (active ? "✓ " : string.Empty) + captured };
            item.Click += (_, _) => SetColumnEncoding(CurrentOutputColumn, captured);
            encodingMenu.Items.Add(item);
        }

        var clearEncoding = new MenuItem { Header = Ui.T("Grid Clear Encoding Marker") };
        clearEncoding.Click += (_, _) => SetColumnEncoding(CurrentOutputColumn, null);
        encodingMenu.Items.Add(clearEncoding);
        menu.Items.Add(encodingMenu);
        var hideCurrent = new MenuItem { Header = Ui.T("Grid Hide Current Column") };
        hideCurrent.Click += (_, _) => HideCurrentColumn();
        menu.Items.Add(hideCurrent);
        var hideOthers = new MenuItem { Header = Ui.T("Grid Column Hide Others") };
        hideOthers.Click += (_, _) => HideOtherColumns();
        menu.Items.Add(hideOthers);
        var filterByCell = new MenuItem { Header = Ui.T("Grid Filter By Current Cell Value") };
        filterByCell.Click += (_, _) => FilterByCurrentCell();
        menu.Items.Add(filterByCell);
        var clearColumnFilter = new MenuItem { Header = Ui.T("Grid Filter Clear Current Column") };
        clearColumnFilter.Click += (_, _) =>
        {
            var index = CurrentOutputColumn;
            if (index >= 0 && HasValueFilter(index))
            {
                SetValueFilter(index, null);
                StatusRequested?.Invoke(Ui.T("Grid Filter Column Cleared", ColumnNameAt(index)));
            }
        };
        menu.Items.Add(clearColumnFilter);
        var groupSummary = new MenuItem { Header = Ui.T("Grid Group Summary By Column…") };
        groupSummary.Click += (_, _) => _ = ShowGroupSummaryAsync();
        menu.Items.Add(groupSummary);
        var autoFit = new MenuItem { Header = Ui.T("Grid Auto Fit Column Width") };
        autoFit.Click += (_, _) => AutoFitColumns();
        menu.Items.Add(autoFit);
        var resetWidths = new MenuItem { Header = Ui.T("Grid Reset Default Column Width") };
        resetWidths.Click += (_, _) => ResetColumnWidths();
        menu.Items.Add(resetWidths);
        var freeze = new MenuItem { Header = Ui.T("Grid Freeze Through Current") };
        freeze.Click += (_, _) => FreezeThroughCurrent();
        menu.Items.Add(freeze);
        var unfreeze = new MenuItem { Header = Ui.T("Grid Unfreeze Columns") };
        unfreeze.Click += (_, _) => UnfreezeColumns();
        menu.Items.Add(unfreeze);
        var unpinAll = new MenuItem { Header = Ui.T("Unpin All Columns") };
        unpinAll.Click += (_, _) => UnpinAllColumns();
        menu.Items.Add(unpinAll);
        var moveLeft = new MenuItem { Header = Ui.T("Grid Move Column Left") };
        moveLeft.Click += (_, _) => MoveCurrentColumn(-1);
        menu.Items.Add(moveLeft);
        var moveRight = new MenuItem { Header = Ui.T("Grid Move Column Right") };
        moveRight.Click += (_, _) => MoveCurrentColumn(1);
        menu.Items.Add(moveRight);
        var restoreOrder = new MenuItem { Header = Ui.T("Restore Original Column Order") };
        restoreOrder.Click += (_, _) => RestoreOriginalOrder();
        menu.Items.Add(restoreOrder);
        var unpinSelected = new MenuItem { Header = Ui.T("Unpin Current Column") };
        unpinSelected.Click += (_, _) => UnpinSelectedColumn();
        menu.Items.Add(unpinSelected);
        var clearCell = new MenuItem { Header = Ui.T("Clear Current Cell Edits") };
        clearCell.Click += (_, _) => ClearCurrentCellEdit();
        menu.Items.Add(clearCell);
        var clearSort = new MenuItem { Header = Ui.T("Grid Clear Local Sort") };
        clearSort.Click += (_, _) => ClearLocalSort();
        menu.Items.Add(clearSort);
        var clearServerSort = new MenuItem { Header = Ui.T("Grid Clear All Sorting") };
        clearServerSort.Click += (_, _) => ClearSortRequested?.Invoke();
        menu.Items.Add(clearServerSort);
        var countRows = new MenuItem { Header = Ui.T("Grid Count Rows") };
        countRows.Click += (_, _) => ReportRowCount();
        menu.Items.Add(countRows);
        var pageStatus = new MenuItem { Header = Ui.T("Paging Status") };
        pageStatus.Click += (_, _) => StatusRequested?.Invoke(PageStatus());
        menu.Items.Add(pageStatus);
        var toggleAggregate = new MenuItem
        {
            Header = _aggregateBar?.IsVisible == true ? Ui.T("Grid Aggregate Hide Bar") : Ui.T("Grid Aggregate Show Bar"),
        };
        toggleAggregate.Click += (_, _) => ToggleAggregation();
        menu.Items.Add(toggleAggregate);
        var copyAggregate = new MenuItem { Header = Ui.T("Grid Copy Aggregate Result") };
        copyAggregate.Click += (_, _) => _ = CopyAggregationAsync();
        menu.Items.Add(copyAggregate);
        var enableAllAggregators = new MenuItem { Header = Ui.T("Grid Aggregate Enable All") };
        enableAllAggregators.Click += (_, _) => EnableAllAggregators();
        menu.Items.Add(enableAllAggregators);
        var disableAllAggregators = new MenuItem { Header = Ui.T("Grid Aggregate Disable All") };
        disableAllAggregators.Click += (_, _) => DisableAllAggregators();
        menu.Items.Add(disableAllAggregators);
        var copyAggregatorSettings = new MenuItem { Header = Ui.T("Grid Copy Aggregate Settings") };
        copyAggregatorSettings.Click += (_, _) => _ = CopyAggregatorSettingsAsync();
        menu.Items.Add(copyAggregatorSettings);
        var closeChart = new MenuItem { Header = Ui.T("Grid Close Chart") };
        closeChart.Click += (_, _) => CloseChart();
        menu.Items.Add(closeChart);
        var copyRowValues = new MenuItem { Header = Ui.T("Grid Copy Current Row Tabs") };
        copyRowValues.Click += (_, _) => _ = CopyCurrentRowAsync();
        menu.Items.Add(copyRowValues);
        var copyColumnValues = new MenuItem { Header = Ui.T("Grid Copy Current Column One Per Line") };
        copyColumnValues.Click += (_, _) => _ = CopyCurrentColumnAsync();
        menu.Items.Add(copyColumnValues);
        var copyCellSql = new MenuItem { Header = Ui.T("Grid Copy As Sql Expression") };
        copyCellSql.Click += (_, _) => _ = CopyCurrentCellSqlAsync();
        menu.Items.Add(copyCellSql);
        var copyWhere = new MenuItem { Header = Ui.T("Grid Copy As Where Condition") };
        copyWhere.Click += (_, _) => _ = CopyCurrentCellWhereAsync();
        menu.Items.Add(copyWhere);
        var copyColumnNames = new MenuItem { Header = Ui.T("Grid Copy Column Names List") };
        copyColumnNames.Click += (_, _) => _ = CopyColumnNamesAsync();
        menu.Items.Add(copyColumnNames);
        menu.Items.Add(new Separator());
        var hideEmpty = new MenuItem { Header = Ui.T("Grid Hide Empty Columns") };
        hideEmpty.Click += (_, _) => HideEmptyColumns();
        menu.Items.Add(hideEmpty);
        var showAll = new MenuItem { Header = Ui.T("Grid Show All Columns") };
        showAll.Click += (_, _) => ShowAllColumns();
        menu.Items.Add(showAll);
        var resetView = new MenuItem { Header = Ui.T("Reset View") };
        resetView.Click += (_, _) => ResetView();
        menu.Items.Add(resetView);
        var transpose = new MenuItem { Header = Ui.T("Transpose View…") };
        transpose.Click += (_, _) => TransposeRequested?.Invoke();
        menu.Items.Add(transpose);
        var treeTable = new MenuItem { Header = Ui.T("Grid Tree Table View…") };
        treeTable.Click += (_, _) =>
        {
            var index = CurrentOutputColumn;
            if (index < 0)
            {
                StatusRequested?.Invoke(Ui.T("Grid Select Column Before Group"));
                return;
            }

            if (TopLevel.GetTopLevel(this) is Window owner)
            {
                GridTreeWindow.ShowFor(DisplayColumnNameAt(index), BuildTreeNodes(index), owner);
            }
        };
        menu.Items.Add(treeTable);

        var extractor = new MenuItem { Header = Ui.T("Grid View In Extractor…") };
        extractor.Click += (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is not Window owner)
            {
                return;
            }

            var (columns, rows, index) = BuildExtractor();
            if (columns.Length == 0)
            {
                StatusRequested?.Invoke(Ui.T("Grid No Results To Show"));
                return;
            }

            GridExtractorWindow.ShowFor(owner, Ui.T("Grid Extractor Window Title"), columns, rows, index);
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
            var item = new MenuItem { Header = Ui.T("Grid Export Format Menu", format, isDefault ? Ui.T("Grid Export Format Default Suffix") : string.Empty) };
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
            StatusRequested?.Invoke(Ui.T("Grid Locate Result Column First"));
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
                StatusRequested?.Invoke(Ui.T("Grid Row Number At", nonNull ? Ui.T("Grid Non Null Label") : "NULL", _rows[index].Number));
                return;
            }
        }

        StatusRequested?.Invoke(nonNull ? Ui.T("Grid No Non Null Values") : Ui.T("Grid No Null Values"));
    }

    public void GoToColumnEdge(bool last)
    {
        var column = CurrentOutputColumn;
        if (column < 0 || _rows.Count == 0)
        {
            StatusRequested?.Invoke(Ui.T("Grid Locate Result Column First"));
            return;
        }

        var index = last ? _rows.Count - 1 : 0;
        _grid.SelectedIndex = index;
        _grid.CurrentColumn = _grid.Columns.FirstOrDefault(item => item.Tag is int tag && tag == column);
        _grid.ScrollIntoView(_rows[index], _grid.CurrentColumn!);
        StatusRequested?.Invoke(Ui.T("Grid Row Number At", last ? Ui.T("Last Value in Column") : Ui.T("First Value in Column"), _rows[index].Number));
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
            StatusRequested?.Invoke(Ui.T("Grid Select Cell First"));
            return false;
        }

        var row = _rows[rowIndex];
        if (!row.Pending.Remove(column))
        {
            StatusRequested?.Invoke(Ui.T("Grid Cell No Pending Edit"));
            return false;
        }

        row.Cells[column].Refresh();
        EditsChanged?.Invoke();
        StatusRequested?.Invoke(Ui.T("Grid Cell Edit Cleared"));
        return true;
    }

    private void SetCurrentCellValue(object? value, string message)
    {
        if (!Editable)
        {
            StatusRequested?.Invoke(Ui.T("Grid Result Not Editable"));
            return;
        }

        var row = _grid.SelectedIndex;
        var column = CurrentColumnIndex;
        if (row < 0 || row >= _rows.Count || column < 0)
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Cell First"));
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
            StatusRequested?.Invoke(Ui.T("Grid Select Row First"));
            return;
        }

        var row = _rows[index];
        if (row.Pending.Count == 0)
        {
            StatusRequested?.Invoke(Ui.T("Grid Row No Pending Edit"));
            return;
        }

        PushUndo();
        row.Pending.Clear();
        foreach (var cell in row.Cells)
        {
            cell.Refresh();
        }

        EditsChanged?.Invoke();
        StatusRequested?.Invoke(Ui.T("Grid Row Edit Reverted"));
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
            .Select(column => Format(row.Current(column), row.TypeNameAt(column))));
        var columnText = string.Join(";", _rows.Select(item => Format(item.Current(0), item.TypeNameAt(0))));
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
        // 带偏移的纯时间不参与就地往返；提交事件也不写 Pending，避免偏移被截断后落库。
        if (shape == ValueShape.TimeWithZone)
        {
            return;
        }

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
