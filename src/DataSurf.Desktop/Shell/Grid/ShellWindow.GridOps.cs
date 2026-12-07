using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Sql;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 结果网格的弹窗动作、右键菜单与网格自检入口。
/// </summary>
internal sealed partial class ShellWindow
{
    private MenuItem BuildGridMoreMenu()
    {
        var root = new MenuItem { Header = "网格高级操作" };
        var width = new MenuItem { Header = "列宽" };
        foreach (var value in new double[] { 60, 80, 100, 120, 150, 180, 220, 300 })
        {
            var captured = value;
            width.Items.Add(Item(captured.ToString("0") + " px", () => { ActiveGrid.SetColumnWidth(captured); return Task.CompletedTask; }));
        }

        root.Items.Add(width);

        var height = new MenuItem { Header = "行高" };
        foreach (var value in new double[] { 20, 22, 24, 26, 30, 34 })
        {
            var captured = value;
            height.Items.Add(Item(captured.ToString("0") + " px", () => { ActiveGrid.SetRowHeight(captured); return Task.CompletedTask; }));
        }

        root.Items.Add(height);

        var visibility = new MenuItem { Header = "列可见性" };
        visibility.Items.Add(Item("显示全部列", () => { ActiveGrid.ShowAllColumns(); return Task.CompletedTask; }));
        visibility.Items.Add(Item("隐藏空列", () => { SetStatus("已隐藏 " + ActiveGrid.HideEmptyColumns() + " 个空列"); return Task.CompletedTask; }));
        visibility.Items.Add(Item("隐藏当前列", () => { ActiveGrid.SetColumnVisible(ActiveGrid.CurrentOutputColumn, false); return Task.CompletedTask; }));
        visibility.Items.Add(Item("显示当前列", () => { ActiveGrid.SetColumnVisible(ActiveGrid.CurrentOutputColumn, true); return Task.CompletedTask; }));
        root.Items.Add(visibility);

        var data = new MenuItem { Header = "数据处理" };
        data.Items.Add(Item("清除本地过滤", () => { ActiveGrid.ClearLocalView(); return Task.CompletedTask; }));
        data.Items.Add(Item("清除本地排序", () => { ActiveGrid.ClearLocalSort(); return Task.CompletedTask; }));
        data.Items.Add(Item("刷新聚合条", () => { ActiveGrid.RefreshAggregation(); return Task.CompletedTask; }));
        data.Items.Add(Item("撤销单元格编辑", () => { ActiveGrid.Undo(); return Task.CompletedTask; }));
        data.Items.Add(Item("重做单元格编辑", () => { ActiveGrid.Redo(); return Task.CompletedTask; }));
        data.Items.Add(Item("选中当前列", () => { ActiveGrid.SelectAllInColumn(ActiveGrid.CurrentOutputColumn); return Task.CompletedTask; }));
        data.Items.Add(Item("只保留当前值", () =>
        {
            if (ActiveGrid.TryGetCurrentCell(out var column, out var value))
            {
                ActiveGrid.FilterToValue(column, value);
            }

            return Task.CompletedTask;
        }));
        data.Items.Add(Item("清除当前列值过滤", () =>
        {
            ActiveGrid.SetValueFilter(ActiveGrid.CurrentOutputColumn, null);
            return Task.CompletedTask;
        }));
        root.Items.Add(data);

        var navigation = new MenuItem { Header = "定位" };
        navigation.Items.Add(Item("第一行", () => { ActiveGrid.GoToFirstRow(); return Task.CompletedTask; }));
        navigation.Items.Add(Item("最后一行", () => { ActiveGrid.GoToLastRow(); return Task.CompletedTask; }));
        navigation.Items.Add(Item("下一行", () => { ActiveGrid.GoToNextRow(); return Task.CompletedTask; }));
        navigation.Items.Add(Item("上一行", () => { ActiveGrid.GoToPreviousRow(); return Task.CompletedTask; }));
        navigation.Items.Add(Item("第一列", () => { ActiveGrid.GoToFirstColumn(); return Task.CompletedTask; }));
        navigation.Items.Add(Item("最后一列", () => { ActiveGrid.GoToLastColumn(); return Task.CompletedTask; }));
        navigation.Items.Add(Item("下一列", () => { ActiveGrid.GoToNextColumn(); return Task.CompletedTask; }));
        navigation.Items.Add(Item("上一列", () => { ActiveGrid.GoToPreviousColumn(); return Task.CompletedTask; }));
        root.Items.Add(navigation);

        var copy = new MenuItem { Header = "复制" };
        copy.Items.Add(Item("当前单元格", () => { _ = CopyGridTextAsync(ActiveGrid.CurrentCellText(), "已复制单元格"); return Task.CompletedTask; }));
        copy.Items.Add(Item("当前行", () => { _ = CopyGridTextAsync(ActiveGrid.CurrentRowText(), "已复制当前行"); return Task.CompletedTask; }));
        copy.Items.Add(Item("当前列", () => { _ = CopyGridTextAsync(ActiveGrid.CurrentColumnText(), "已复制当前列"); return Task.CompletedTask; }));
        copy.Items.Add(Item("列名", () => { _ = CopyGridTextAsync(ActiveGrid.ColumnNamesText(), "已复制列名"); return Task.CompletedTask; }));
        copy.Items.Add(Item("选中行号", () => { _ = CopyGridTextAsync(ActiveGrid.SelectedRowNumbersText(), "已复制行号"); return Task.CompletedTask; }));
        copy.Items.Add(Item("单元格坐标", () => { _ = CopyGridTextAsync(ActiveGrid.CurrentCoordinateText(), "已复制坐标"); return Task.CompletedTask; }));
        root.Items.Add(copy);
        return root;
    }

    private MenuItem BuildGridBulkMenu()
    {
        var root = new MenuItem { Header = "网格批量操作" };
        var position = new MenuItem { Header = "列位置" };
        position.Items.Add(Item("当前列移到最前", () => { ActiveGrid.MoveColumnToEdge(false); return Task.CompletedTask; }));
        position.Items.Add(Item("当前列移到最后", () => { ActiveGrid.MoveColumnToEdge(true); return Task.CompletedTask; }));
        root.Items.Add(position);

        var freeze = new MenuItem { Header = "冻结列" };
        for (var count = 1; count <= 5; count++)
        {
            var captured = count;
            freeze.Items.Add(Item("冻结前 " + count + " 列", () => { ActiveGrid.FreezeColumns(captured); return Task.CompletedTask; }));
        }

        freeze.Items.Add(Item("取消冻结", () => { ActiveGrid.FreezeColumns(0); return Task.CompletedTask; }));
        root.Items.Add(freeze);

        var width = new MenuItem { Header = "列宽" };
        width.Items.Add(Item("窄（90）", () => { ActiveGrid.SetColumnWidth(90); return Task.CompletedTask; }));
        width.Items.Add(Item("中（160）", () => { ActiveGrid.SetColumnWidth(160); return Task.CompletedTask; }));
        width.Items.Add(Item("宽（260）", () => { ActiveGrid.SetColumnWidth(260); return Task.CompletedTask; }));
        root.Items.Add(width);

        var height = new MenuItem { Header = "行高" };
        height.Items.Add(Item("紧凑（22）", () => { ActiveGrid.SetRowHeight(22); return Task.CompletedTask; }));
        height.Items.Add(Item("默认（28）", () => { ActiveGrid.SetRowHeight(28); return Task.CompletedTask; }));
        height.Items.Add(Item("舒适（34）", () => { ActiveGrid.SetRowHeight(34); return Task.CompletedTask; }));
        root.Items.Add(height);

        var visibility = new MenuItem { Header = "列可见" };
        visibility.Items.Add(Item("只显示当前列", () => { ActiveGrid.ShowOnlyCurrentColumn(); return Task.CompletedTask; }));
        visibility.Items.Add(Item("隐藏左侧列", () => { ActiveGrid.HideColumnsBeforeCurrent(); return Task.CompletedTask; }));
        visibility.Items.Add(Item("隐藏右侧列", () => { ActiveGrid.HideColumnsAfterCurrent(); return Task.CompletedTask; }));
        root.Items.Add(visibility);

        var select = new MenuItem { Header = "选择行" };
        select.Items.Add(Item("反向选择", () => { ActiveGrid.InvertSelection(); return Task.CompletedTask; }));
        select.Items.Add(Item("选择奇数行", () => { ActiveGrid.SelectRowsByParity(false); return Task.CompletedTask; }));
        select.Items.Add(Item("选择偶数行", () => { ActiveGrid.SelectRowsByParity(true); return Task.CompletedTask; }));
        select.Items.Add(Item("选择前 10 行", () => { ActiveGrid.SelectEdgeRows(false, 10); return Task.CompletedTask; }));
        select.Items.Add(Item("选择后 10 行", () => { ActiveGrid.SelectEdgeRows(true, 10); return Task.CompletedTask; }));
        root.Items.Add(select);

        var extreme = new MenuItem { Header = "极值" };
        extreme.Items.Add(Item("跳到最大值行", () => { ActiveGrid.GoToExtremeValue(true); return Task.CompletedTask; }));
        extreme.Items.Add(Item("跳到最小值行", () => { ActiveGrid.GoToExtremeValue(false); return Task.CompletedTask; }));
        extreme.Items.Add(Item("复制最大值", () => { _ = CopyGridTextAsync(ActiveGrid.ExtremeValueText(true), "已复制最大值"); return Task.CompletedTask; }));
        extreme.Items.Add(Item("复制最小值", () => { _ = CopyGridTextAsync(ActiveGrid.ExtremeValueText(false), "已复制最小值"); return Task.CompletedTask; }));
        root.Items.Add(extreme);

        root.Items.Add(Item("显示可见/总行数", () =>
        {
            SetStatus(ActiveGrid.DimensionStatus());
            return Task.CompletedTask;
        }));
        return root;
    }

    /// <summary>
    /// 结果区：页签在左（结果 / 输出），统计信息在右。
    /// 数据页签自己画网格，输出页签只是一段可选中的纯文本日志。
    /// </summary>
    private Control BuildResultPanel()
    {
        _resultSummary.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _resultSummary.FontSize = 12;
        _resultSummary.Foreground = Palette.Muted;
        _resultSummary.VerticalAlignment = VerticalAlignment.Center;

        _resultFlags.FontSize = 12;
        _resultFlags.Foreground = Palette.Warning;
        _resultFlags.VerticalAlignment = VerticalAlignment.Center;

        // 有待提交的单元格修改时才出现的三个小件，平时不占位置
        _editSummary.FontSize = 11;
        _editSummary.Foreground = Palette.Edit;
        _editSummary.VerticalAlignment = VerticalAlignment.Center;
        _editSummary.IsVisible = false;

        _commitEditsButton.Content = "提交";
        _commitEditsButton.IsVisible = false;
        _commitEditsButton.Click += async (_, _) => await CommitEditsAsync();

        _revertEditsButton.Content = "放弃";
        _revertEditsButton.IsVisible = false;
        _revertEditsButton.Click += (_, _) =>
        {
            _grid.ClearEdits();
            UpdateEditBar();
        };

        var stats = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
            Children = { _editSummary, _commitEditsButton, _revertEditsButton, _resultSummary, _resultFlags },
        };

        _resultCollapseButton = IconButton("chevron-down", "收起结果", () =>
        {
            ToggleResultCollapsed();
            return Task.CompletedTask;
        });
        _aggregateButton = IconButton("aggregate", "显示聚合", () =>
        {
            ToggleAggregation();
            return Task.CompletedTask;
        });
        stats.Children.Add(_aggregateButton);
        stats.Children.Add(_resultCollapseButton);

        var tabs = _resultTabs;
        tabs.VerticalAlignment = VerticalAlignment.Bottom;
        _grid.SortRequested += (index, append) =>
        {
            var names = _grid.ColumnNames;
            if (index < 0 || index >= names.Count)
            {
                return;
            }

            // 三态循环在视图的排序列表上计算：升序 → 降序 → 不排序；Shift 追加多列。
            var next = GridQueryBuilder.NextOrder(_grid.SortOrders, names[index], append);
            _ = PushOrderingAsync(next);
            UpdateResultSummary();
        };
        _grid.SortDirectionRequested += (index, descending) =>
        {
            var names = _grid.ColumnNames;
            if (index < 0 || index >= names.Count)
            {
                return;
            }

            var name = names[index];
            var current = _grid.SortOrders.ToList();
            var existing = current.FindIndex(order =>
                order.Column.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0)
            {
                current[existing] = (name, descending);
            }
            else
            {
                current.Add((name, descending));
            }

            _ = PushOrderingAsync(current);
            UpdateResultSummary();
        };
        _grid.ClearSortRequested += () =>
        {
            _ = PushOrderingAsync(Array.Empty<(string Column, bool Descending)>());
            UpdateResultSummary();
        };

        var header = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(tabs, Dock.Left);
        header.Children.Add(tabs);
        DockPanel.SetDock(stats, Dock.Right);
        header.Children.Add(stats);

        tabs.Add(TabLabel("结果"));
        tabs.Add(TabLabel("输出"));
        tabs.Add(TabLabel("执行计划"));
        tabs.SelectedIndexChanged += index => ShowResultTab((ResultTab)index);

        // 结果区标题行：细线垫在页签底下，选中页签盖住它
        var headerLine = new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            VerticalAlignment = VerticalAlignment.Bottom,
            IsHitTestVisible = false,
        };
        var headerHost = new Panel { Background = Palette.SurfaceAlt, Children = { headerLine, header } };

        _outputLog.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _outputLog.FontSize = 12;
        _outputLog.Foreground = Palette.Muted;
        _outputLog.Margin = new Thickness(10, 6);
        _outputLog.TextWrapping = TextWrapping.NoWrap;

        _outputScroll.Content = _outputLog;
        _outputScroll.IsVisible = false;

        var body = new Panel { Children = { _grid, _outputScroll, _planView } };
        _resultBody = body;

        _resultSetStripHost = new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = _resultSetStrip,
            IsVisible = false,
        };

        var bodyHost = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_resultSetStripHost, Dock.Top);
        bodyHost.Children.Add(_resultSetStripHost);
        bodyHost.Children.Add(body);

        var panel = new DockPanel { Background = Palette.Background, Children = { headerHost, bodyHost } };
        DockPanel.SetDock(headerHost, Dock.Top);

        ShowResultTab(ResultTab.Data);
        return panel;
    }

    /// <summary>自检用：切到结果区的某一页，截图核对页签选中态。</summary>
    internal void ShowResultTabForTest(string tab) =>
        ShowResultTab(tab.Equals("output", StringComparison.OrdinalIgnoreCase)
            ? ResultTab.Output
            : tab.Equals("plan", StringComparison.OrdinalIgnoreCase)
                ? ResultTab.Plan
                : ResultTab.Data);

    private void ShowFrequencyWindow()
    {
        var text = ActiveGrid.FrequencyText();
        if (text.Length == 0)
        {
            SetStatus("先定位到有结果的列");
            return;
        }

        var column = ActiveGrid.CurrentOutputColumn;
        var result = ActiveGrid.Result;
        var name = result is not null && column >= 0 && column < result.Columns.Count
            ? result.Columns[column].Name
            : "当前列";
        _ = new InfoWindow("值分布 · " + name, "按出现次数排序", text).ShowDialog(this);
    }

    private async Task CopyFrequencyAsync()
    {
        var text = ActiveGrid.FrequencyText();
        if (text.Length == 0)
        {
            SetStatus("先定位到有结果的列");
            return;
        }

        var copied = await ClipboardText.SetAsync(this, text);
        SetStatus(copied ? "已复制值分布" : "复制失败：剪贴板不可用", error: !copied);
    }

    private void ShowTransposeWindow()
    {
        var text = ActiveGrid.TransposeText();
        if (text.Length == 0)
        {
            SetStatus("没有可转置的结果");
            return;
        }

        _ = new InfoWindow("转置结果", "列变成行，最多 200 行", text).ShowDialog(this);
    }

    private async Task CopyTransposeAsync()
    {
        var text = ActiveGrid.TransposeText();
        if (text.Length == 0)
        {
            SetStatus("没有可转置的结果");
            return;
        }

        var copied = await ClipboardText.SetAsync(this, text);
        SetStatus(copied ? "已复制转置 TSV" : "复制失败：剪贴板不可用", error: !copied);
    }

    private async Task CopyGridTextAsync(string text, string success)
    {
        if (text.Length == 0)
        {
            SetStatus("当前列没有可复制的内容");
            return;
        }

        var copied = await ClipboardText.SetAsync(this, text);
        SetStatus(copied ? success : "复制失败：剪贴板不可用", error: !copied);
    }

    private async Task FindInGridAsync()
    {
        if (ActiveGrid.TotalRowCount == 0)
        {
            SetStatus("当前没有结果可查找", error: true);
            return;
        }

        var needle = await PromptWindow.ShowAsync(
            this,
            "在结果中查找",
            "按单元格文本查找，不区分大小写",
            _lastGridFind,
            "查找",
            "从当前单元格之后开始，命中即选中；不会过滤结果。");
        if (needle is null)
        {
            return;
        }

        _lastGridFind = needle;
        FindNextInGrid();
    }

    private void FindNextInGrid()
    {
        if (_lastGridFind.Length == 0)
        {
            SetStatus("先输入要查找的文本", error: true);
            return;
        }

        SetStatus(ActiveGrid.FindNext(_lastGridFind, forward: true)
            ? "已定位：" + _lastGridFind
            : "未找到：" + _lastGridFind, error: false);
    }

    internal string DebugRenameColumn(string alias)
    {
        ActiveGrid.RenameColumn(0, alias);
        return "RENAMECOL " + ActiveGrid.DisplayColumnNameAt(0) + " RAW=" + ActiveGrid.ColumnNameAt(0);
    }

    internal string DebugGroupSummary() => ActiveGrid.DebugGroupSummary();

    internal string DebugMultiSort() => ActiveGrid.DebugMultiSort();

    internal string DebugTreeTable() => ActiveGrid.DebugTreeTable();

    internal string DebugGridActions() => ActiveGrid.DebugGridActions();

    internal string DebugRenameTab(string name)
    {
        if (_activeQuery is null)
        {
            return "RENAMETAB no_query";
        }

        _activeQuery.Title = name;
        if (_activeQuery.HeaderText is { } label)
        {
            label.Text = name;
        }

        return "RENAMETAB " + _activeQuery.Title + " header=" + (_activeQuery.HeaderText?.Text ?? "-");
    }

    internal string DebugHideOtherColumns() => ActiveGrid.DebugHideOtherColumns();

    internal async Task<string> DebugUsagesAsync(string schema, string table)
    {
        if (_session is null)
        {
            return "USAGE 尚未连接";
        }

        var result = await _session.ExecuteAsync(
            DataSurf.Core.Schema.Usage.SchemaUsage.FindingsSql(schema, table),
            CancellationToken.None);
        var rows = result.Rows
            .Select(static row => (
                Kind: Convert.ToString(row.Length > 0 ? row[0] : null) ?? string.Empty,
                Name: Convert.ToString(row.Length > 1 ? row[1] : null) ?? string.Empty))
            .ToArray();
        return "USAGE count=" + rows.Length + " first=" + (rows.Length == 0 ? "-" : rows[0].Name);
    }

    internal async Task<string> DebugInsertTemplateAsync(string schema, string table)
    {
        if (_session is null)
        {
            return "INSERT 尚未连接";
        }

        var columns = await _session.GetColumnsAsync(schema, table, CancellationToken.None);
        var sql = DataSurf.Core.Schema.Ddl.InsertTemplateGenerator.Create(schema, table, columns);
        return "INSERT len=" + sql.Length + " head=" + sql.Split('\n')[0];
    }

    internal async Task<string> DebugDdlAsync(string schema, string table)
    {
        if (_session is null)
        {
            return "DDL 尚未连接";
        }

        var columns = await _session.GetColumnsAsync(schema, table, CancellationToken.None);
        var ddl = DataSurf.Core.Schema.Ddl.TableDdlGenerator.CreateTable(schema, table, columns, _session.Dialect);
        return "DDL lines=" + ddl.Split('\n').Length
                             + " columns=" + columns.Count
                             + " pk=" + columns.Count(static column => column.IsPrimaryKey)
                             + " head=" + ddl.Split('\n')[0];
    }

    internal async Task<string> DebugTransactionAsync()
    {
        if (_session is null)
        {
            return "TX 尚未连接";
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token = timeout.Token;
        await _session.ExecuteAsync("create table if not exists ds_tx_probe(v int)", token);
        await _session.ExecuteAsync("delete from ds_tx_probe", token);
        await _session.BeginAsync(token);
        var began = _session.InTransaction;
        await _session.ExecuteAsync("insert into ds_tx_probe values (1)", token);
        await _session.RollbackAsync(token);
        var afterRollback = _session.InTransaction;
        var rows = await _session.ExecuteAsync("select count(*) from ds_tx_probe", token);
        var remaining = rows.Rows.Count > 0 && rows.Rows[0].Length > 0
            ? System.Convert.ToString(rows.Rows[0][0], System.Globalization.CultureInfo.InvariantCulture)
            : "?";
        await _session.ExecuteAsync("drop table if exists ds_tx_probe", token);
        return "TX began=" + (began ? 1 : 0) + " after=" + (afterRollback ? 1 : 0) + " remaining=" + remaining;
    }

    /// <summary>自检：网格高级操作 40 项。</summary>
    internal async Task<string> DebugGridMoreAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            return "NO_DOC";
        }

        var grid = document.Grid;
        grid.SelectCell(0, 0);
        foreach (var width in new double[] { 60, 80, 100, 120, 150, 180, 220, 300 })
        {
            grid.SetColumnWidth(width);
        }

        foreach (var height in new double[] { 20, 22, 24, 26, 30, 34 })
        {
            grid.SetRowHeight(height);
        }

        var hidden = grid.HideEmptyColumns();
        grid.ShowAllColumns();
        grid.SetColumnVisible(grid.CurrentOutputColumn, false);
        grid.SetColumnVisible(grid.CurrentOutputColumn, true);
        grid.ClearLocalView();
        grid.ClearLocalSort();
        grid.RefreshAggregation();
        grid.Undo();
        grid.Redo();
        grid.SelectAllInColumn(grid.CurrentOutputColumn);
        if (grid.TryGetCurrentCell(out var column, out var value))
        {
            grid.FilterToValue(column, value);
        }

        for (var index = 0; index < 32; index++)
        {
            grid.SetValueFilter(index, null);
        }

        grid.ClearLocalView();
        grid.GoToFirstRow();
        var first = grid.CurrentCoordinateText();
        grid.GoToLastRow();
        grid.GoToPreviousRow();
        grid.GoToNextRow();
        grid.GoToFirstColumn();
        grid.GoToLastColumn();
        grid.GoToPreviousColumn();
        grid.GoToNextColumn();
        var cell = grid.CurrentCellText();
        var row = grid.CurrentRowText();
        var col = grid.CurrentColumnText();
        var names = grid.ColumnNamesText();
        var selected = grid.SelectedRowNumbersText();
        var coordinate = grid.CurrentCoordinateText();
        return "WIDTH=8 HEIGHT=6 HIDDEN=" + hidden +
               " NAV=" + first + "/" + coordinate +
               " COPY=" + cell.Length + "/" + row.Length + "/" + col.Length + "/" + names.Length + "/" + selected.Length;
    }

    /// <summary>自检：结果查找、记录视图取值、列名与类型复制。</summary>
    internal async Task<string> DebugReferencingAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            return "REFERENCING NO_DOC";
        }

        document.Grid.SelectCell(0, 0);
        return await document.DebugReferencingAsync();
    }

    internal async Task<string> DebugGridViewAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            return "NO_DOC";
        }

        var grid = document.Grid;
        grid.SelectCell(0, 0);
        var needle = grid.CurrentCellText();
        var found = grid.FindNext(needle, forward: true);
        var values = grid.CurrentRowValues();
        var typed = grid.ColumnNamesAndTypesText().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        var missing = grid.FindNext("__datasurf_no_such_value__", forward: true);
        grid.GoToPage(1);
        var page = grid.PageStatus();
        var pin = grid.PinCurrentColumn();
        grid.UnpinAllColumns();
        var cellText = grid.CurrentCellText();
        return "GRIDVIEW FIND=" + (found ? "1" : "0") +
               " ROW=" + values.Count + "/" + grid.ColumnCount +
               " TYPES=" + typed.Length +
               " HEAD=" + (values.Count > 0 ? values[0].Column : "-") +
               " MISS=" + (missing ? "1" : "0") +
               " PAGE=" + grid.CurrentPage + "/" + grid.PageCount +
               " PIN=" + (pin ? "1" : "0") +
               " CELL=" + cellText.Length +
               " STATUS=" + page;
    }

    /// <summary>自检：网格批量操作。</summary>
    internal async Task<string> DebugGridBulkAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            return "NO_DOC";
        }

        document.Grid.SelectCell(0, 0);
        return document.Grid.DebugBulkGrid();
    }

    /// <summary>自检：当前列值分布、转置与唯一值。</summary>
    internal async Task<string> DebugGridAnalyticsAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            return "NO_DOC";
        }

        var grid = document.Grid;
        grid.SelectCell(0, 0);
        var frequency = grid.CurrentColumnFrequency();
        var transpose = grid.TransposeText().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var unique = grid.UniqueValuesText().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return "FREQ=" + frequency.Count + " TOP=" + frequency[0].Value + ":" + frequency[0].Count +
               " TRANS=" + transpose.Length + " HEAD=" + transpose[0].Trim() +
               " UNIQUE=" + unique.Length;
    }

    /// <summary>自检：造两份计划打开对比窗口。</summary>
    internal void ShowPlanCompareForTest()
    {
        _previousPlan = ("select * from users where status='active'",
            "Seq Scan on users  (cost=0.00..1.10 rows=10 width=40)\n  Filter: (status = 'active'::text)\n  Buffers: shared hit=1");
        _lastPlan = ("select * from users where id=1",
            "Index Scan using users_pkey on users  (cost=0.00..8.30 rows=1 width=40)\n  Index Cond: (id = 1)\n  Buffers: shared hit=3");
        ComparePlans();
    }

    internal string PlanCompareSummaryForTest()
    {
        if (_previousPlan is not { } left || _lastPlan is not { } right)
        {
            return "none";
        }

        var lines = PlanCompareWindow.Build(left.Text, right.Text);
        return "both=" + lines.Count(line => line.Side == PlanSide.Both)
               + " left=" + lines.Count(line => line.Side == PlanSide.Left)
               + " right=" + lines.Count(line => line.Side == PlanSide.Right);
    }

    internal Window? PlanCompareWindowForTest() => _planCompareWindow;

    /// <summary>自检：造两个结果集比较，验证差异分类与只读窗口。</summary>
    internal Task RunCompareForTestAsync()
    {
        ColumnInfo[] columns =
        [
            new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true),
            new ColumnInfo("name", "text", true, 1),
        ];
        var left = new QueryResult(
            columns,
            new List<object?[]>
            {
                new object?[] { 1L, "alice" },
                new object?[] { 2L, "bob" },
                new object?[] { 3L, "carol" },
            },
            3,
            TimeSpan.Zero,
            null);
        var right = new QueryResult(
            columns,
            new List<object?[]>
            {
                new object?[] { 1L, "alice2" },
                new object?[] { 3L, "carol" },
                new object?[] { 4L, "dave" },
            },
            3,
            TimeSpan.Zero,
            null);

        _lastCompare = DataSurf.Core.Results.ResultSetDiff.Compare(left, right, new[] { "id" });
        _compareWindow = new ResultCompareWindow(_lastCompare, "基准 3 行", "当前 3 行");
        _compareWindow.Show(this);
        return Task.CompletedTask;
    }

    /// <summary>自检：比较窗口本身，供渲染截图。</summary>
    internal Window? CompareWindowForTest() => _compareWindow;

    internal string CompareSummaryForTest()
    {
        if (_lastCompare is null)
        {
            return "none";
        }

        var counts = Enum.GetValues<DataSurf.Core.Results.DiffKind>()
            .Select(kind => kind + "=" + _lastCompare.Rows.Count(row => row.Kind == kind));
        return _lastCompare.Strategy + " rows=" + _lastCompare.Rows.Count + " " + string.Join(",", counts);
    }

    /// <summary>自检：隐藏全空列。</summary>
    internal int DebugHideEmptyColumns() => _grid.HideEmptyColumns();

    internal bool DebugGoToRow(int number) => _grid.GoToRow(number);

    internal Task RunVisibleAsync() => ExecuteAsync();

    /// <summary>自检：执行整段脚本，检查多结果集切换。</summary>
    internal Task DebugExecuteScriptAsync() => ExecuteScriptAsync();

    /// <summary>自检：在查询结果上方输入本页过滤词并回读命中数。</summary>
    internal void DebugFilterResult(string text)
    {
        _grid.SetFilter(text);
        UpdateResultSummary();
        Console.WriteLine("RFILTER=" + _grid.VisibleRowCount + "/" + _grid.TotalRowCount + " SUMMARY=" + _resultSummary.Text);
    }

    /// <summary>自检：点结果列头做本页排序。</summary>
    internal void DebugSortResult(int index)
    {
        _querySortIndex = index;
        _querySortDesc = false;
        _grid.SortLocal(index, false);
        UpdateResultSummary();
        Console.WriteLine("RSORT=" + _resultSummary.Text);
    }
}
