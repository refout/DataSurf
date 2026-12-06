using Avalonia.Controls;
using Avalonia.Platform.Storage;
using DataSurf.Abstractions;
using DataSurf.Core.Editing;
using DataSurf.Core.Sql;

namespace DataSurf.Desktop.Shell;
/// <summary>
/// 单元格编辑、DML 预览与提交回滚的结果区协同。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>自检用：打印当前表数据页选中行还原出的 INSERT 或 UPDATE 文本，并写一次剪贴板。</summary>
    internal async Task CopyRowForTestAsync(bool asUpdate)
    {
        var document = CurrentTableDoc;
        if (document is null)
        {
            Console.WriteLine("COPY_SQL none");
            return;
        }

        var result = document.Result;
        if (result is null || result.Rows.Count == 0)
        {
            Console.WriteLine("COPY_SQL none");
            return;
        }

        var row = document.SelectedRowIndex < 0 ? 0 : document.SelectedRowIndex;
        var sql = asUpdate
            ? CopyAsSql.Update(document.Schema, document.Table, result, row, document.KeyColumns)
            : CopyAsSql.Insert(document.Schema, document.Table, result, row);
        Console.WriteLine("COPY_SQL " + sql);

        var (message, error) = await document.CopyAsync(asUpdate);
        Console.WriteLine("COPY_CLIP " + (error ? "FAIL " : "PASS ") + message);
    }

    /// <summary>右键"生成 SELECT"：把限定表名的查询接在文档末尾，不执行。</summary>
    private void GenerateSelect(ObjectRef reference)
    {
        if (_session is null)
        {
            SetStatus("尚未连接");
            return;
        }

        ShowQueryEditor();
        var dialect = _session?.Dialect ?? SqlDialects.For("postgres");
        var qualified = dialect.Quote(reference.Container) + "." + dialect.Quote(reference.Name);
        var sql = dialect.Page("select * from " + qualified, 500, 0) + ";";
        var document = _editor.Document;
        var offset = document.TextLength;
        var prefix = offset == 0 ? string.Empty : Environment.NewLine + Environment.NewLine;
        document.Insert(offset, prefix + sql);
        _editor.TextArea.Caret.Offset = document.TextLength;
        _editor.Focus();
        SetStatus("已生成查询：" + reference.Name);
    }

    /// <summary>右键"查看 DDL"：右侧对象详情直接切到 DDL 页。</summary>
    private async void ShowDefinition(ObjectRef reference)
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("尚未连接");
            return;
        }

        _showObjectDetail.IsChecked = true;
        _objectPanel.IsVisible = true;
        await _objectPanel.ShowAsync(session, reference.Container, reference.Name, reference.Kind);
        await _objectPanel.ShowDdlAsync();
    }

    /// <summary>列名只在当前语句提到的表里找，找不到不猜。</summary>
    private async Task<(ObjectRef Table, string Column)?> ResolveColumnAsync(IDbSession session, string word)
    {
        var tableHint = string.Empty;
        var column = word;
        if (word.Contains('.', StringComparison.Ordinal))
        {
            var parts = word.Split('.');
            tableHint = parts[^2].Trim('"');
            column = parts[^1];
        }

        var statement = StatementAtCaret(_editor.Text ?? string.Empty, _editor.TextArea.Caret.Offset);
        var mentioned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (System.Text.RegularExpressions.Match match in
                 System.Text.RegularExpressions.Regex.Matches(
                     statement,
                     @"\b(?:from|join)\s+([A-Za-z_][\w$]*(?:\.[A-Za-z_][\w$]*)?)",
                     System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            mentioned.Add(match.Groups[1].Value);
            var dot = match.Groups[1].Value.LastIndexOf('.');
            if (dot > 0)
            {
                mentioned.Add(match.Groups[1].Value[(dot + 1)..]);
            }
        }

        var candidates = _tree.LoadedObjects()
            .Where(item => item.Kind is "table" or "view")
            .Where(item => tableHint.Length > 0
                ? item.Name.Equals(tableHint, StringComparison.OrdinalIgnoreCase)
                : mentioned.Contains(item.Name))
            .Take(4)
            .ToArray();

        foreach (var table in candidates)
        {
            try
            {
                var columns = await session.GetColumnsAsync(table.Container, table.Name, CancellationToken.None);
                if (columns.Any(item => item.Name.Equals(column, StringComparison.OrdinalIgnoreCase)))
                {
                    return (table, column);
                }
            }
            catch (ProviderException)
            {
                // 单张表读不到列就换下一张
            }
        }

        return null;
    }

    /// <summary>无人值守复核用：打开表，改一格，返回可编辑状态。</summary>
    internal async Task TableEditForTestAsync(string schema, string table, int row, int column, string value)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("TABLE_EDIT=NO_DOC");
            return;
        }

        Console.WriteLine("TABLE_EDIT " + document.DebugEditCell(row, column, value));
    }

    /// <summary>无人值守复核用：表数据页的列冻结/移动/排序/设 NULL/撤销。</summary>
    internal async Task TableGridOpsForTestAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("TABLE_GRID=NO_DOC");
            return;
        }

        Console.WriteLine("TABLE_GRID " + document.DebugGridColumnOps());
        Console.WriteLine("TABLE_EDITOPS " + document.DebugEditableOps());
    }

    /// <summary>无人值守复核用：打开表数据页并翻一页。</summary>
    internal async Task PageForTestAsync(string schema, string table, int direction)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("PAGE=NO_DOC");
            return;
        }

        Console.WriteLine(await document.DebugPageAsync(direction));
    }

    /// <summary>无人值守复核用：打开表数据页并跳到指定页。</summary>
    internal async Task PageToForTestAsync(string schema, string table, int page)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("GOTOPAGE=NO_DOC");
            return;
        }

        Console.WriteLine(await document.DebugPageToAsync(page));
    }

    /// <summary>无人值守复核用：统计表数据页当前筛选下的总行数。</summary>
    internal async Task CountForTestAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("COUNT=NO_DOC");
            return;
        }

        Console.WriteLine(await document.DebugCountAsync());
    }

    /// <summary>无人值守复核用：跳到表数据页最后一页。</summary>
    internal async Task LastPageForTestAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("LASTPAGE=NO_DOC");
            return;
        }

        Console.WriteLine(await document.DebugLastPageAsync());
    }

    /// <summary>无人值守复核用：打印表数据页最近一次执行的 SQL。</summary>
    internal async Task TableSqlForTestAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("TABLESQL=NO_DOC");
            return;
        }

        Console.WriteLine("TABLESQL " + document.LastSqlForTest);
    }

    /// <summary>无人值守复核用：把表数据页的改动提交回库。</summary>
    internal async Task TableCommitForTestAsync()
    {
        var document = CurrentTableDoc;
        if (document is null)
        {
            Console.WriteLine("TABLE_COMMIT=NO_DOC");
            return;
        }

        var ok = await document.DebugCommitAsync();
        Console.WriteLine("TABLE_COMMIT=" + (ok ? "PASS" : "FAIL"));
    }

    /// <summary>无人值守复核用：打开表并套一个服务端 WHERE。</summary>
    internal async Task WhereForTestAsync(string schema, string table, string where)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("WHERE=NO_DOC");
            return;
        }

        await document.SetWhereForTestAsync(where);
    }

    /// <summary>无人值守复核用：打开表并把某一列当外键双击。</summary>
    internal async Task ForeignKeyForTestAsync(string schema, string table, string column)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("FK=NO_DOC");
            return;
        }

        var index = -1;
        var result = document.Result;
        if (result is not null)
        {
            for (var i = 0; i < result.Columns.Count; i++)
            {
                if (result.Columns[i].Name.Equals(column, StringComparison.OrdinalIgnoreCase))
                {
                    index = i;
                    break;
                }
            }
        }

        Console.WriteLine("FK_KEYS=" + document.ForeignKeysForTest.Count + " FK_COLUMN=" + index);
        if (index >= 0)
        {
            document.ActivateCellForTest(index);
        }

        await Task.Delay(600);
        Console.WriteLine("FK_STATUS=" + StatusText);
    }

    private ResultGridView ActiveGrid
    {
        get
        {
            var index = _docTabs.SelectedIndex;
            return index >= 0 && index < _docOrder.Count && _docOrder[index] is TableDocument table
                ? table.Grid
                : _grid;
        }
    }

    internal void ShowCellTextInEditor(string text) => ShowTextInEditor("单元格", text);

    internal string DebugShowInEditor(string column, string text)
    {
        ShowTextInEditor(column, text);
        return "EDITOROPEN tabs=" + _docOrder.Count + " len=" + _editor.Document.TextLength;
    }

    private async Task CompareCurrentCellAsync(string column, string text)
    {
        var clipboard = await ClipboardText.TryGetAsync(this) ?? string.Empty;
        CellCompareWindow.ShowFor(column, text, clipboard, this);
    }

    private async Task RenameGridColumnAsync(int index, string current)
    {
        var name = await PromptWindow.ShowAsync(
            this,
            "重命名列",
            "列头显示名称",
            current,
            "确定",
            "只改列头显示，不改结果列、排序与 SQL；留空恢复原名。");
        if (name is null)
        {
            return;
        }

        ActiveGrid.RenameColumn(index, name);
    }

    /// <summary>把单元格值放进一个新查询页，只做文本承载，不自动执行。</summary>
    private void ShowTextInEditor(string column, string text)
    {
        AddQueryTab();
        _editor.Document.Text = text;
        _editor.TextArea.Caret.Offset = 0;
        _editor.Focus();
        SetStatus("已在编辑器中打开 " + column + " · " + text.Length + " 字符");
    }

    private void ShowCurrentCell()
    {
        if (!ActiveGrid.TryGetCurrentCell(out var column, out var value))
        {
            SetStatus("先选中一个单元格", error: true);
            return;
        }

        _cellTextViewer = CellTextWindow.Create(column, ActiveGrid.CurrentRowNumber, value?.ToString() ?? string.Empty, this);
        _cellTextViewer.Closed += (_, _) => _cellTextViewer = null;
        _cellTextViewer.Show(this);
    }

    /// <summary>Console.TableResult.HideEditMaximized：关闭跟踪中的单元格最大化查看器。</summary>
    private void CloseCellTextViewer()
    {
        if (_cellTextViewer is null)
        {
            SetStatus("当前没有打开的单元格查看器");
            return;
        }

        _cellTextViewer.Close();
        _cellTextViewer = null;
        SetStatus("已关闭单元格查看器");
    }

    /// <summary>自检：打开/关闭最大化查看器并回读是否仍在打开。</summary>
    internal void ShowCurrentCellForTest() => ShowCurrentCell();

    internal void CloseCellTextViewerForTest() => CloseCellTextViewer();

    internal bool CellTextViewerOpenForTest() => _cellTextViewer is not null;

    private async Task SaveCurrentCellAsync()
    {
        if (!ActiveGrid.TryGetCurrentCell(out var column, out var value))
        {
            SetStatus("先选中一个单元格", error: true);
            return;
        }

        var binary = value as byte[];
        var safe = string.Concat(column.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = binary is null ? "单元格另存为" : "LOB 另存为",
            SuggestedFileName = (string.IsNullOrWhiteSpace(safe) ? "cell" : safe) + (binary is null ? ".txt" : ".bin"),
            DefaultExtension = binary is null ? "txt" : "bin",
            FileTypeChoices = binary is null
                ? new[]
                {
                    new FilePickerFileType("文本") { Patterns = new[] { "*.txt" } },
                    new FilePickerFileType("全部文件") { Patterns = new[] { "*" } },
                }
                : new[]
                {
                    new FilePickerFileType("二进制") { Patterns = new[] { "*.bin", "*.dat" } },
                    new FilePickerFileType("全部文件") { Patterns = new[] { "*" } },
                },
        });
        if (file is null)
        {
            return;
        }

        await using var stream = await file.OpenWriteAsync();
        if (binary is not null)
        {
            await stream.WriteAsync(binary);
            SetStatus("已保存 LOB 到 " + file.Name + " · " + binary.Length + " 字节");
            return;
        }

        var text = value?.ToString() ?? string.Empty;
        await using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false));
        await writer.WriteAsync(text);
        SetStatus("已保存单元格到 " + file.Name + " · " + text.Length + " 字符");
    }

    private void ShowEditDmlPreview()
    {
        var (count, text) = BuildEditDmlPreview();
        if (text.StartsWith("错误：", StringComparison.Ordinal))
        {
            SetStatus(text[3..], error: true);
            return;
        }

        new InfoWindow(
            "预览 DML",
            count + " 条 UPDATE · 尚未执行",
            count == 0 ? "没有待提交的修改" : text).ShowDialog(this);
    }

    private (int Count, string Text) BuildEditDmlPreview()
    {
        if (_session is null || !ActiveGrid.HasEdits)
        {
            return (0, "错误：没有待提交的修改");
        }

        if (_tableColumns.Count == 0 && ActiveGrid.TargetColumns.Count == 0)
        {
            return (0, "错误：没有读到目标表结构，无法生成 UPDATE");
        }

        var targetColumns = ActiveGrid.TargetColumns.Count > 0 ? ActiveGrid.TargetColumns : _tableColumns;
        var targetSchema = ActiveGrid.TargetColumns.Count > 0 ? ActiveGrid.TargetSchema : _targetSchema;
        var targetTable = ActiveGrid.TargetColumns.Count > 0 ? ActiveGrid.TargetTable : _targetTable;

        var result = ActiveGrid.Result;
        if (result is null)
        {
            return (0, "错误：当前没有结果");
        }

        var names = result.Columns.Select(static column => column.Name).ToArray();
        var lines = new List<string>();
        try
        {
            foreach (var (row, cells) in ActiveGrid.PendingEdits())
            {
                var normalChanges = new List<CellChange>();
                var defaultColumns = new List<string>();
                var exprAssignments = new List<string>();
                foreach (var (column, value) in cells)
                {
                    if (column < 0 || column >= names.Length)
                    {
                        continue;
                    }

                    if (value is DefaultCellValue)
                    {
                        defaultColumns.Add(names[column]);
                    }
                    else if (value is SqlExpressionCellValue expr)
                    {
                        exprAssignments.Add(UpdatePlanner.Quote(names[column]) + " = " + ResolveExpression(expr));
                    }
                    else
                    {
                        normalChanges.Add(new CellChange(names[column], value));
                    }
                }

                if (normalChanges.Count == 0 && defaultColumns.Count == 0 && exprAssignments.Count == 0)
                {
                    continue;
                }

                var originals = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < names.Length && i < row.Length; i++)
                {
                    originals[names[i]] = row[i];
                }

                var parameters = new List<object?>();
                string sql;
                if (normalChanges.Count > 0)
                {
                    var plan = UpdatePlanner.PlanWithDefaults(targetSchema, targetTable, targetColumns, originals, normalChanges, defaultColumns);
                    sql = MergeExpressionAssignments(plan.Sql, exprAssignments);
                    parameters = plan.Parameters.ToList();
                }
                else
                {
                    var assignments = defaultColumns
                        .Select(static column => UpdatePlanner.Quote(column) + " = DEFAULT")
                        .Concat(exprAssignments)
                        .ToArray();
                    var defaultPlan = BuildDefaultUpdateSql(targetSchema, targetTable, targetColumns, originals, assignments);
                    sql = defaultPlan.Sql;
                }

                lines.Add(sql);
                lines.Add("-- 参数：" + string.Join(", ", parameters.Select(static parameter => parameter?.ToString() ?? "NULL")));
            }
        }
        catch (ProviderException error)
        {
            return (0, "错误：" + error.Message);
        }

        return (lines.Count / 2, string.Join(Environment.NewLine + Environment.NewLine, lines));
    }

    /// <summary>整行都置默认值/表达式时的预览 UPDATE：标识符与主键条件复用 planner 方言口径；赋值项由调用方预渲染。</summary>
    private static (string Sql, IReadOnlyList<object?> Parameters) BuildDefaultUpdateSql(
        string schema,
        string table,
        IReadOnlyList<ColumnInfo> columns,
        IReadOnlyDictionary<string, object?> originals,
        IReadOnlyList<string> assignments)
    {
        var keys = columns.Where(static column => column.IsPrimaryKey).ToArray();
        var conditions = new List<string>();
        var parameters = new List<object?>();
        foreach (var key in keys)
        {
            if (!originals.TryGetValue(key.Name, out var keyValue) || keyValue is null)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "缺少主键值：" + key.Name + "，无法定位要修改的行");
            }

            parameters.Add(keyValue);
            conditions.Add(UpdatePlanner.Quote(key.Name) + " = @p" + parameters.Count);
        }

        var sql = "update " + UpdatePlanner.Qualified(schema, table)
            + " set " + string.Join(", ", assignments)
            + " where " + string.Join(" and ", conditions);
        return (sql, parameters);
    }

    /// <summary>把表达式赋值（不绑参数）并入 planner 生成的 UPDATE 的 SET 子句；无表达式时原样返回。</summary>
    private static string MergeExpressionAssignments(string sql, IReadOnlyList<string> exprAssignments)
    {
        if (exprAssignments.Count == 0)
        {
            return sql;
        }

        var merged = ", " + string.Join(", ", exprAssignments);
        return sql.Replace(" where ", merged + " where ", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>重新执行产生当前结果的 SQL，重载后还原列顺序、别名、取值筛选与按列条件。</summary>
    private async Task ReloadCurrentResultAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (string.IsNullOrWhiteSpace(_lastSql))
        {
            SetStatus("当前没有可重新执行的结果查询", error: true);
            return;
        }

        var grid = ActiveGrid;
        var order = grid.DisplayColumnNames.ToList();
        var aliases = grid.AliasEntries().ToList();
        var valueFilters = grid.SnapshotValueFilters();
        var conditions = grid.SnapshotColumnConditions();
        var filtersEnabled = grid.FiltersEnabled;

        await RerunAsync(_lastSql);

        grid.ReorderByNames(order);
        foreach (var (index, alias) in aliases)
        {
            grid.RenameColumn(index, alias);
        }

        foreach (var (index, allowed) in valueFilters)
        {
            grid.SetValueFilter(index, allowed);
        }

        foreach (var (index, condition) in conditions)
        {
            grid.SetColumnCondition(index, condition);
        }

        grid.FiltersEnabled = filtersEnabled;
        SetStatus("已重新执行结果查询，保留列顺序 / 别名 / 筛选");
    }

    /// <summary>弹输入框给当前列录本地包含条件；空串清除该列条件。</summary>
    private async Task PromptColumnConditionAsync(int index)
    {
        var grid = ActiveGrid;
        if (index < 0)
        {
            SetStatus("先选中一列", error: true);
            return;
        }

        var name = grid.ColumnNameAt(index);
        var current = grid.SnapshotColumnConditions().FirstOrDefault(pair => pair.Index == index).Condition;
        var text = await PromptWindow.ShowAsync(
            this,
            "按列条件筛选",
            "列 " + name + " 包含（忽略大小写）",
            current ?? string.Empty,
            "筛选",
            "留空则清除该列条件");
        grid.SetColumnCondition(index, text);
    }

    /// <summary>把当前单元格改成指定值后打开 DML 预览；不直接写库。</summary>
    private void PreviewSetCurrentCellAsync(object? value)
    {
        var grid = ActiveGrid;
        var row = grid.SelectedRowIndex;
        var column = grid.CurrentOutputColumn;
        if (row < 0 || row >= grid.LoadedRowCount || column < 0)
        {
            SetStatus("先选中一个单元格", error: true);
            return;
        }

        grid.SetCellValue(row, column, value);
        ShowEditDmlPreview();
    }

    /// <summary>先提交待保存的单元格修改，再在事务进行中时提交并结束事务态。</summary>
    private async Task SubmitAndCommitAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        if (_grid.HasEdits)
        {
            await CommitEditsAsync();
        }

        if (_session.InTransaction)
        {
            await RunTransactionAsync("已提交并结束事务", static (session, token) => session.CommitAsync(token));
            SetStatus("修改已提交，事务已结束");
        }
        else
        {
            SetStatus("没有进行中的事务，待保存的修改已提交");
        }
    }

    /// <summary>把结果集查询塞进编辑器并立即执行。</summary>
    private async Task OpenAndExecuteResultSetQueryAsync()
    {
        if (string.IsNullOrWhiteSpace(_lastSql))
        {
            SetStatus("当前没有结果查询", error: true);
            return;
        }

        SetSql(_lastSql);
        ShowQueryEditor();
        await ExecuteAsync();
    }

    /// <summary>在编辑器里定位并选中结果集对应的查询语句，滚动到可见位置。</summary>
    private void HighlightResultSetQuery()
    {
        if (string.IsNullOrWhiteSpace(_lastSql))
        {
            SetStatus("当前没有结果查询", error: true);
            return;
        }

        var text = _editor.Text ?? string.Empty;
        var target = _lastSql.Trim();
        var offset = text.IndexOf(target, StringComparison.OrdinalIgnoreCase);
        if (offset < 0)
        {
            SetStatus("编辑器里找不到对应的结果查询", error: true);
            return;
        }

        _editor.Select(offset, target.Length);
        _editor.TextArea.Caret.Offset = offset;
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();
        SetStatus("已高亮编辑器中的结果查询");
    }

    /// <summary>自检：重新执行结果查询。</summary>
    internal Task DebugReloadResultAsync() => ReloadCurrentResultAsync();

    /// <summary>自检：提交修改并结束事务。</summary>
    internal Task DebugSubmitAndCommitAsync() => SubmitAndCommitAsync();

    /// <summary>自检：在编辑器打开并执行结果查询。</summary>
    internal Task DebugOpenExecuteResultSetQueryAsync() => OpenAndExecuteResultSetQueryAsync();

    /// <summary>自检：高亮编辑器中的结果查询。</summary>
    internal void DebugHighlightResultSetQuery() => HighlightResultSetQuery();

    /// <summary>自检：取当前待提交改动的 DML 预览文本。</summary>
    internal string DebugBuildDmlPreview() => BuildEditDmlPreview().Text;

    internal string DebugDmlPreview(int row, int column, string value)
    {
        ActiveGrid.SetCellValue(row, column, value);
        var (count, text) = BuildEditDmlPreview();
        ActiveGrid.ClearEdits();
        var first = text.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
        return "COUNT=" + count + " HAS_SET=" + (first.Contains("SET", StringComparison.OrdinalIgnoreCase) ? "1" : "0") +
               " HAS_WHERE=" + (first.Contains("WHERE", StringComparison.OrdinalIgnoreCase) ? "1" : "0") +
               " LEN=" + text.Length;
    }

    /// <summary>打开大对象查看器；不是大字段就提示，不硬撑。</summary>
    internal void ShowLargeObject(string column, object? value)
    {
        byte[]? bytes = value switch
        {
            byte[] raw => raw,
            string text when text.Length > 64 * 1024 => System.Text.Encoding.UTF8.GetBytes(text),
            _ => null,
        };

        if (bytes is null)
        {
            SetStatus("这个单元格不是大字段（超过 64 KB 或二进制才有查看器）", error: true);
            return;
        }

        var window = new LargeObjectWindow(column, bytes, value is string);
        _largeObjectWindow = window;
        window.Show(this);
    }

    /// <summary>自检：造一段大文本打开查看器。</summary>
    internal void ShowLargeObjectForTest()
    {
        var text = new string('a', 200) + "\n" + new string('b', 100);
        ShowLargeObject("note", System.Text.Encoding.UTF8.GetBytes(text));
    }

    internal Window? LargeObjectWindowForTest() => _largeObjectWindow;

    private void UpdateEditBar()
    {
        var count = _grid.EditCount;
        _editSummary.Text = count == 0 ? string.Empty : count + " 项待提交";
        _editSummary.IsVisible = count > 0;
        _commitEditsButton.IsVisible = count > 0;
        _revertEditsButton.IsVisible = count > 0;
    }

    /// <summary>
    /// 提交所有改动。每一行一条参数化 UPDATE，值不拼进 SQL；
    /// 主键从表结构里取，没有主键的表压根不会进入可编辑状态。
    /// </summary>
    private async Task CommitEditsAsync()
    {
        if (_session is null || !_grid.HasEdits)
        {
            return;
        }

        if (_tableColumns.Count == 0)
        {
            SetStatus("没有读到目标表结构，无法生成 UPDATE", error: true);
            return;
        }

        var result = _grid.Result;
        if (result is null)
        {
            return;
        }

        var names = result.Columns.Select(static column => column.Name).ToArray();
        var affected = 0;
        try
        {
            var sqlite = _session.Descriptor.Id.Equals("sqlite", StringComparison.OrdinalIgnoreCase);
            // 提交前先预检：SQLite 不支持 UPDATE ... SET col = DEFAULT。先扫一遍全部待提交改动，
            // 只要含默认列就直接拒绝，保证一条 UPDATE 都不发，避免前面行已落库的半提交。
            if (sqlite)
            {
                foreach (var (_, cells) in _grid.PendingEdits())
                {
                    if (cells.Any(static pair => pair.Value is DefaultCellValue))
                    {
                        throw new ProviderException(
                            ProviderErrorKind.Unknown,
                            "SQLite 不支持把列置为 DEFAULT，已保留待提交改动");
                    }
                }
            }

            foreach (var (row, cells) in _grid.PendingEdits())
            {
                var normalChanges = new List<CellChange>();
                var defaultColumns = new List<string>();
                var exprAssignments = new List<string>();
                foreach (var (column, value) in cells)
                {
                    if (column < 0 || column >= names.Length)
                    {
                        continue;
                    }

                    if (value is DefaultCellValue)
                    {
                        defaultColumns.Add(names[column]);
                    }
                    else if (value is SqlExpressionCellValue expr)
                    {
                        exprAssignments.Add(UpdatePlanner.Quote(names[column]) + " = " + ResolveExpression(expr));
                    }
                    else
                    {
                        normalChanges.Add(new CellChange(names[column], value));
                    }
                }

                if (normalChanges.Count == 0 && defaultColumns.Count == 0 && exprAssignments.Count == 0)
                {
                    continue;
                }

                var originals = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < names.Length && i < row.Length; i++)
                {
                    originals[names[i]] = row[i];
                }

                string sql;
                IReadOnlyList<object?> parameters;
                if (normalChanges.Count > 0)
                {
                    var plan = UpdatePlanner.PlanWithDefaults(_targetSchema, _targetTable, _tableColumns, originals, normalChanges, defaultColumns);
                    sql = MergeExpressionAssignments(plan.Sql, exprAssignments);
                    parameters = plan.Parameters;
                }
                else
                {
                    var assignments = defaultColumns
                        .Select(static column => UpdatePlanner.Quote(column) + " = DEFAULT")
                        .Concat(exprAssignments)
                        .ToArray();
                    var defaultPlan = BuildDefaultUpdateSql(_targetSchema, _targetTable, _tableColumns, originals, assignments);
                    sql = defaultPlan.Sql;
                    parameters = defaultPlan.Parameters;
                }

                var outcome = await _session.ExecuteWithParametersAsync(
                    sql,
                    parameters,
                    DataSurf.Abstractions.SqlParameterStyle.Named,
                    CancellationToken.None);
                affected += Math.Max(0, outcome.AffectedRows);
                AppendOutput("UPDATE：" + Preview(sql));
            }

            _grid.ClearEdits();
            UpdateEditBar();
            SetStatus("已提交 " + affected + " 行修改");

            if (!string.IsNullOrWhiteSpace(_lastSql))
            {
                await RerunAsync(_lastSql);
            }
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("提交失败：" + ex.Message);
        }
    }

    /// <summary>提交之后按原语句重跑一遍，界面上的值就是库里的值。</summary>
    private async Task RerunAsync(string sql)
    {
        if (_session is null)
        {
            return;
        }

        try
        {
            var outcome = await _pipeline.RunAsync(_session, sql, CancellationToken.None);
            ApplyResult(outcome.Result);
        }
        catch (ProviderException ex)
        {
            SetStatus("重新查询失败：" + ex.Message, error: true);
        }
    }

    /// <summary>
    /// 结果是不是某张表、这张表有没有主键：两个条件都满足才允许就地改。
    /// 目标表从刚执行的 from 子句里取，取不到就用左树双击进来的那张。
    /// </summary>
    private async Task RefreshEditabilityAsync(string sql)
    {
        _grid.Editable = false;
        _tableColumns = Array.Empty<ColumnInfo>();

        var session = _session;
        if (session is null)
        {
            return;
        }

        var (schema, table) = ResolveTargetTable(sql);
        if (table.Length == 0)
        {
            return;
        }

        try
        {
            var columns = await session.GetColumnsAsync(schema, table, CancellationToken.None);
            var keys = columns.Where(static column => column.IsPrimaryKey).ToArray();
            var result = _grid.Result;
            if (keys.Length == 0 || result is null)
            {
                return;
            }

            var visible = result.Columns.Select(static column => column.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (keys.Any(key => !visible.Contains(key.Name)))
            {
                // 结果里没有主键列，就没法定位行；这种查询保持只读
                return;
            }

            _tableColumns = columns;
            _targetSchema = schema;
            _targetTable = table;
            _grid.Editable = !session.ReadOnly;
        }
        catch (ProviderException)
        {
            // 结构读不到就是不可编辑，不是错误路径
        }
    }

    /// <summary>从 from 子句取第一张表；没有 from 就退回左树里最后打开的那张。</summary>
    private (string Schema, string Table) ResolveTargetTable(string sql)
    {
        var match = System.Text.RegularExpressions.Regex.Match(
            sql,
            @"\bfrom\s+(""?[\w$]+""?(?:\s*\.\s*""?[\w$]+""?)?)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        if (match.Success)
        {
            var parts = match.Groups[1].Value.Replace("\"", string.Empty)
                .Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return parts.Length == 2 ? (parts[0], parts[1]) : (GuessSchema(), parts[0]);
        }

        return (_targetSchema.Length > 0 ? _targetSchema : GuessSchema(), _targetTable);
    }

    /// <summary>自检：假装改了一格，检查绿色角标与待提交条。</summary>
    internal void DebugEditCell(int row, int column, string value)
    {
        _grid.SetCellValue(row, column, value);
        UpdateEditBar();
    }

    /// <summary>自检：把待提交的改动真的写回库，验证 UpdatePlanner 这条路能跑通。</summary>
    internal async Task<bool> DebugCommitAsync()
    {
        if (!_grid.HasEdits)
        {
            return false;
        }

        await CommitEditsAsync();
        return !_grid.HasEdits;
    }

    /// <summary>
    /// Console.TableResult.DeleteRows：结果网格右键“删除选中行”，复用表数据页的
    /// DeletePlanner 链路——确认后逐行按主键定位执行 DELETE，再重跑当前结果查询。
    /// </summary>
    private async Task DeleteSelectedResultRowsAsync()
    {
        var session = _session;
        var grid = ActiveGrid;
        if (session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        var columns = grid.TargetColumns.Count > 0 ? grid.TargetColumns : _tableColumns;
        var schema = grid.TargetColumns.Count > 0 ? grid.TargetSchema : _targetSchema;
        var table = grid.TargetColumns.Count > 0 ? grid.TargetTable : _targetTable;
        if (columns.Count == 0 || table.Length == 0)
        {
            SetStatus("没有读到目标表结构，无法删除行", error: true);
            return;
        }

        var result = grid.Result;
        if (result is null)
        {
            SetStatus("当前没有结果", error: true);
            return;
        }

        var indexes = grid.SelectedRowIndexes;
        var confirmed = await DropConfirmWindow.ShowAsync(
            this,
            "删除行",
            "确认删除选中的 " + indexes.Count + " 行？",
            schema + "." + table + " · 按主键定位，删除后不能撤销",
            "这次删除会直接执行，不进入待提交栏。");
        if (!confirmed)
        {
            return;
        }

        var names = result.Columns.Select(static column => column.Name).ToArray();
        var affected = 0;
        try
        {
            foreach (var index in indexes)
            {
                var originals = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                var values = grid.RowValuesAt(index);
                for (var i = 0; i < names.Length && i < values.Length; i++)
                {
                    originals[names[i]] = values[i];
                }

                var plan = DeletePlanner.Plan(schema, table, columns, originals);
                var outcome = await session.ExecuteWithParametersAsync(
                    plan.Sql,
                    plan.Parameters,
                    SqlParameterStyle.Named,
                    CancellationToken.None);
                affected += Math.Max(0, outcome.AffectedRows);
            }

            await ReloadCurrentResultAsync();
            SetStatus("已删除 " + affected + " 行");
        }
        catch (ProviderException ex)
        {
            SetStatus("删除失败：" + ex.Message, error: true);
        }
    }

    /// <summary>Jdbc.OpenEditor.Grid.DDL：按当前结果定位到的目标表打开 DDL 预览窗。</summary>
    private async Task ShowResultGridDdlAsync()
    {
        var session = _session;
        if (session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        var grid = ActiveGrid;
        var schema = grid.TargetColumns.Count > 0 ? grid.TargetSchema : _targetSchema;
        var table = grid.TargetColumns.Count > 0 ? grid.TargetTable : _targetTable;
        if (table.Length == 0)
        {
            SetStatus("当前结果定位不到目标表", error: true);
            return;
        }

        string? ddl;
        try
        {
            ddl = await session.GetObjectDefinitionAsync(schema, table, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            SetStatus("读取 DDL 失败：" + ex.Message, error: true);
            return;
        }

        if (string.IsNullOrWhiteSpace(ddl))
        {
            SetStatus("服务器未返回该表定义");
            return;
        }

        var window = DdlPreviewWindow.ForDdl("DDL · " + table, schema + "." + table, ddl, OpenDdlInTab);
        window.Show(this);
    }
}
