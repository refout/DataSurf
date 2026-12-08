using Avalonia.Platform.Storage;
using DataSurf.Abstractions;
using DataSurf.Core.Editing;
using DataSurf.Core.Sql;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 单元格编辑、DML 预览与提交回滚的结果区协同。
/// </summary>
internal sealed partial class ShellWindow
{

    /// <summary>右键"生成 SELECT"：把限定表名的查询接在文档末尾，不执行。</summary>
    private void GenerateSelect(ObjectRef reference)
    {
        if (_session is null)
        {
            SetStatus(Ui.T("Not Connected"));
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
        SetStatus(Ui.T("Grid Query Generated", reference.Name));
    }

    /// <summary>右键"查看 DDL"：右侧对象详情直接切到 DDL 页。</summary>
    private async Task ShowDefinitionAsync(ObjectRef reference)
    {
        var session = _session;
        if (session is null)
        {
            SetStatus(Ui.T("Not Connected"));
            return;
        }

        try
        {
            _showObjectDetail.IsChecked = true;
            _objectPanel.IsVisible = true;
            await _objectPanel.ShowAsync(session, reference.Container, reference.Name, reference.Kind);
            await _objectPanel.ShowDdlAsync();
        }
        catch (Exception ex)
        {
            SetStatus(Ui.T("Grid Definition Open Failed", reference.Name, ex.Message), error: true);
        }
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

    /// <summary>按当前会话 provider 解析 DML 标识符引用方言；未连接退回 PostgreSQL 口径。</summary>
    private SqlDialect ActiveDialect =>
        _session is null ? SqlDialect.Postgres : CopyAsSql.FromProviderId(_session.Descriptor.Id);

    internal void ShowCellTextInEditor(string text) => ShowTextInEditor(Ui.T("Grid Cell Editor Label"), text);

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
        SetStatus(Ui.T("Grid Opened In Editor", column, text.Length));
    }

    private void ShowCurrentCell()
    {
        if (!ActiveGrid.TryGetCurrentCell(out var column, out var value))
        {
            SetStatus(Ui.T("Grid Select Cell First"), error: true);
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
            SetStatus(Ui.T("Grid No Open Cell Viewer"));
            return;
        }

        _cellTextViewer.Close();
        _cellTextViewer = null;
        SetStatus(Ui.T("Grid Cell Viewer Closed"));
    }




    /// <summary>自检：回读跟踪中的单元格最大化查看器实例。</summary>
    internal CellTextWindow? CellTextViewerForTest() => _cellTextViewer;

    private async Task SaveCurrentCellAsync()
    {
        if (!ActiveGrid.TryGetCurrentCell(out var column, out var value))
        {
            SetStatus(Ui.T("Grid Select Cell First"), error: true);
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
            SetStatus(Ui.T("Grid Lob Saved To", file.Name, binary.Length));
            return;
        }

        var text = value?.ToString() ?? string.Empty;
        await using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false));
        await writer.WriteAsync(text);
        SetStatus(Ui.T("Grid Cell Saved To", file.Name, text.Length));
    }


    /// <summary>重新执行产生当前结果的 SQL，重载后还原列顺序、别名、取值筛选与按列条件。</summary>
    private async Task ReloadCurrentResultAsync()
    {
        if (_session is null)
        {
            SetStatus(Ui.T("Connect A Data Source First"), error: true);
            return;
        }

        if (string.IsNullOrWhiteSpace(_lastSql))
        {
            SetStatus(Ui.T("Grid No Rerunnable Result Query"), error: true);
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
        SetStatus(Ui.T("Grid Result Query Rerun"));
    }

    /// <summary>弹输入框给当前列录本地包含条件；空串清除该列条件。</summary>
    private async Task PromptColumnConditionAsync(int index)
    {
        var grid = ActiveGrid;
        if (index < 0)
        {
            SetStatus(Ui.T("Grid Select Column First"), error: true);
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
            SetStatus(Ui.T("Grid Select Cell First"), error: true);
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
            SetStatus(Ui.T("Connect A Data Source First"), error: true);
            return;
        }

        if (_grid.HasEdits)
        {
            await CommitEditsAsync();
        }

        if (_session.InTransaction)
        {
            await RunTransactionAsync(Ui.T("Grid Transaction Commit Ended Label"), static (session, token) => session.CommitAsync(token));
            SetStatus(Ui.T("Grid Transaction Committed Ended"));
        }
        else
        {
            SetStatus(Ui.T("Grid No Transaction Committed Changes"));
        }
    }

    /// <summary>把结果集查询塞进编辑器并立即执行。</summary>
    private async Task OpenAndExecuteResultSetQueryAsync()
    {
        if (string.IsNullOrWhiteSpace(_lastSql))
        {
            SetStatus(Ui.T("Grid No Result Query"), error: true);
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
            SetStatus(Ui.T("Grid No Result Query"), error: true);
            return;
        }

        var text = _editor.Text ?? string.Empty;
        var target = _lastSql.Trim();
        var offset = text.IndexOf(target, StringComparison.OrdinalIgnoreCase);
        if (offset < 0)
        {
            SetStatus(Ui.T("Grid Result Query Not Found In Editor"), error: true);
            return;
        }

        _editor.Select(offset, target.Length);
        _editor.TextArea.Caret.Offset = offset;
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();
        SetStatus(Ui.T("Grid Result Query Highlighted"));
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
            SetStatus(Ui.T("Grid Not Large Field"), error: true);
            return;
        }

        var window = new LargeObjectWindow(column, bytes, value is string);
        _largeObjectWindow = window;
        window.Show(this);
    }



    /// <summary>自检：回读大对象查看器的强类型实例，便于回读字节/哈希/十六进制。</summary>
    internal LargeObjectWindow? LargeObjectViewerForTest() => _largeObjectWindow as LargeObjectWindow;

    private void UpdateEditBar()
    {
        var count = _grid.EditCount;
        _editSummary.Text = count == 0 ? string.Empty : Ui.T("Grid Pending Items Count", count);
        _editSummary.IsVisible = count > 0;
        _commitEditsButton.IsVisible = count > 0;
        _revertEditsButton.IsVisible = count > 0;

        // 「立即提交更改」开启后，改动落进待提交栏即走现有提交路径回库；校验未过的改动留给用户改，不自动提交。
        if (_settings.SubmitChangesImmediately && _grid.HasEdits && _grid.Issues.Count == 0 && !_committingImmediately)
        {
            _ = CommitImmediatelyAsync();
        }
    }

    private async Task CommitImmediatelyAsync()
    {
        if (_committingImmediately)
        {
            return;
        }

        _committingImmediately = true;
        try
        {
            await CommitEditsAsync();
        }
        finally
        {
            _committingImmediately = false;
        }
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
            SetStatus(Ui.T("Grid No Target Table Update"), error: true);
            return;
        }

        var result = _grid.Result;
        if (result is null)
        {
            return;
        }

        // 「提交带有 JOIN 子句的查询更改之前显示 DML 预览」开启时，联表改动先弹预览确认；
        // 用户取消则一条 UPDATE 都不发，改动保留在待提交栏。
        if (QueryJoinDetector.IsJoinQuery(_lastSql) && _settings.ShowDmlPreviewBeforeJoinCommit)
        {
            var previewText = BuildEditDmlPreview().Text;
            if (IsPreviewError(previewText))
            {
                SetStatus(TrimPreviewError(previewText), error: true);
                return;
            }

            var confirmed = await ConfirmWindow.ShowAsync(
                this,
                Ui.T("Preview DML…"),
                Ui.T("Dml Preview Before Join Commit Headline"),
                previewText,
                Ui.T("Dml Preview Before Join Commit Note"),
                Ui.T("Commit"));
            if (!confirmed)
            {
                SetStatus(Ui.T("Grid Join Commit Preview Cancelled"));
                return;
            }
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
                        exprAssignments.Add(UpdatePlanner.Quote(names[column], ActiveDialect) + " = " + ResolveExpression(expr));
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
                    var plan = UpdatePlanner.PlanWithDefaults(_targetSchema, _targetTable, _tableColumns, originals, normalChanges, defaultColumns, SqlParameterStyle.Named, ActiveDialect);
                    sql = MergeExpressionAssignments(plan.Sql, exprAssignments);
                    parameters = plan.Parameters;
                }
                else
                {
                    var assignments = defaultColumns
                        .Select(column => UpdatePlanner.Quote(column, ActiveDialect) + " = DEFAULT")
                        .Concat(exprAssignments)
                        .ToArray();
                    var defaultPlan = BuildDefaultUpdateSql(_targetSchema, _targetTable, _tableColumns, originals, assignments, ActiveDialect);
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
            SetStatus(Ui.T("Grid Rows Modified Committed", affected));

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
            SetStatus(Ui.T("Grid Rerun Failed Prefix", ex.Message), error: true);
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

        // 「为带有 JOIN 子句的查询启用编辑」关闭后，联表结果保持只读，不进入就地改链路。
        if (QueryJoinDetector.IsJoinQuery(sql) && !_settings.AllowEditJoinQueries)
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
            SetStatus(Ui.T("Connect A Data Source First"), error: true);
            return;
        }

        var columns = grid.TargetColumns.Count > 0 ? grid.TargetColumns : _tableColumns;
        var schema = grid.TargetColumns.Count > 0 ? grid.TargetSchema : _targetSchema;
        var table = grid.TargetColumns.Count > 0 ? grid.TargetTable : _targetTable;
        if (columns.Count == 0 || table.Length == 0)
        {
            SetStatus(Ui.T("Grid No Target Table Delete"), error: true);
            return;
        }

        var keys = columns.Where(static column => column.IsPrimaryKey).ToArray();
        if (keys.Length == 0)
        {
            SetStatus(Ui.T("Grid No Primary Key Delete"), error: true);
            return;
        }

        var result = grid.Result;
        if (result is null)
        {
            SetStatus(Ui.T("Grid Current No Result"), error: true);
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
            SetStatus(Ui.T("Grid Rows Deleted", affected));
        }
        catch (ProviderException ex)
        {
            SetStatus(Ui.T("Grid Delete Failed Prefix", ex.Message), error: true);
        }
    }

    /// <summary>Jdbc.OpenEditor.Grid.DDL：按当前结果定位到的目标表打开 DDL 预览窗。</summary>
    private async Task ShowResultGridDdlAsync()
    {
        var session = _session;
        if (session is null)
        {
            SetStatus(Ui.T("Connect A Data Source First"), error: true);
            return;
        }

        var grid = ActiveGrid;
        var schema = grid.TargetColumns.Count > 0 ? grid.TargetSchema : _targetSchema;
        var table = grid.TargetColumns.Count > 0 ? grid.TargetTable : _targetTable;
        if (table.Length == 0)
        {
            SetStatus(Ui.T("Grid Result No Target Table"), error: true);
            return;
        }

        string? ddl;
        try
        {
            ddl = await session.GetObjectDefinitionAsync(schema, table, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            SetStatus(Ui.T("Ddl Read Failed", ex.Message), error: true);
            return;
        }

        if (string.IsNullOrWhiteSpace(ddl))
        {
            SetStatus(Ui.T("Grid Server No Table Definition"));
            return;
        }

        var window = DdlPreviewWindow.ForDdl("DDL · " + table, schema + "." + table, ddl, OpenDdlInTab);
        window.Show(this);
    }
}
