using Avalonia.Platform.Storage;
using DataSurf.Abstractions;
using DataSurf.Editor;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 控制台打开、语句执行变体、历史与工作区提示动作。方法挂在主窗口分部类上，
/// 直接复用既有会话、管道与输出面板，不另起假会话。
/// </summary>
internal sealed partial class ShellWindow
{
    #region 控制台打开

    /// <summary>Console.Open：确保编辑器可见并落到当前查询页。</summary>
    private void OpenConsole()
    {
        if (_activeQuery is null)
        {
            AddQueryTab();
        }

        ShowQueryEditor();
        _editor.Focus();
    }

    /// <summary>Jdbc.OpenConsole.New：新建一个空白控制台页。</summary>
    private int OpenConsoleNew() => AddQueryTab();

    /// <summary>Jdbc.OpenConsole.New.Generate：新页里生成当前目标表的 SELECT。</summary>
    private void OpenConsoleNewGenerate()
    {
        var dialect = _session?.Dialect ?? SqlDialects.For(ProviderId);
        var schema = GuessSchema();
        var table = GuessTable();
        AddQueryTab();
        var qualified = dialect.Quote(schema) + "." + dialect.Quote(table);
        var sql = dialect.Page("select * from " + qualified, 500, 0) + ";";
        SetSql(sql);
        SetStatus("已生成查询：" + qualified);
    }

    /// <summary>Jdbc.OpenConsole.New.InPath：按文件路径新建控制台并载入脚本。</summary>
    private void OpenConsoleInPath(string? path)
    {
        AddQueryTab();
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return;
        }

        try
        {
            var text = File.ReadAllText(path);
            SetSql(text);
            _filePath = path;
            _savedText = text;
            _fileStamp = File.GetLastWriteTimeUtc(path);
            UpdateFileTitle();
            SetStatus("已从路径打开 " + Path.GetFileName(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus("打开失败：" + ex.Message, error: true);
        }
    }

    private async Task OpenConsoleInPathPickerAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "打开 SQL 文件到新控制台",
            AllowMultiple = false,
            FileTypeFilter = new[] { SqlFileType() },
        });
        if (files.Count == 0)
        {
            return;
        }

        var path = files[0].TryGetLocalPath();
        OpenConsoleInPath(path);
    }

    /// <summary>Console.File.Duplicate：复制当前查询页（包装既有页签复制）。</summary>
    private void DuplicateQueryDocument() => DuplicateCurrentDocument();

    /// <summary>Console.SplitLine：光标处断行（包装既有断行动作）。</summary>
    private void ConsoleSplitLine() => SplitLine();

    #endregion

    #region 历史与工作区提示

    /// <summary>Console.Jdbc.BrowseHistory：展开历史面板并回读条数。</summary>
    private void BrowseQueryHistory()
    {
        _showHistory.IsChecked = true;
        ToggleHistoryPanel();
        SetStatus("查询历史：" + _history.Count + " 条");
    }

    /// <summary>Console.Jdbc.WorkspaceHint：把当前工作区上下文写进输出面板。</summary>
    private void ShowWorkspaceHint()
    {
        var hint = _session is null
            ? "工作区：尚未连接数据源"
            : "工作区：" + ConnectionName + " · " + _currentSchema + " · " + _breadcrumb.Text;
        AppendOutput(hint);
        SetStatus(hint);
    }

    #endregion

    #region 执行变体

    /// <summary>Console.Execute.Multiline：优先跑选中块（可跨多行），没有选中跑光标语句。</summary>
    private async Task ExecuteMultilineAsync()
    {
        var selection = _editor.TextArea.Selection;
        var sql = selection.IsEmpty ? CurrentStatement() : selection.GetText();
        await RunConsoleStatementAsync(sql, "执行多行语句");
    }

    /// <summary>Console.Jdbc.Execute.2：光标语句绕过执行管道（风险预检、审计留痕），会话原样直跑并标注。</summary>
    private async Task ExecuteCaretPlainAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        var document = _editor.Text ?? string.Empty;
        var sql = StatementAtCaret(document, _editor.TextArea.Caret.Offset);
        if (string.IsNullOrWhiteSpace(sql))
        {
            SetStatus("没有可执行的语句", error: true);
            return;
        }

        _busy = true;
        SetRunning(true);
        ShowQueryEditor();
        AppendOutput("直跑光标语句：" + Preview(sql));
        try
        {
            var result = await _session.ExecuteAsync(sql, CancellationToken.None);
            ApplyResult(result);
            _lastSql = sql;
            RecordHistory(sql, result.Elapsed, ResultRowCount(result));
            SetStatus("直跑完成 · " + result.Elapsed.TotalMilliseconds.ToString("F1") + " ms");
            AppendOutput(_resultSummary.Text ?? string.Empty);
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("失败：" + ex.Message);
            RecordHistoryFailure(sql, ex.Message);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("失败：" + ex.Message);
            RecordHistoryFailure(sql, ex.Message);
        }
        finally
        {
            _busy = false;
            SetRunning(false);
            UpdateTransactionBar();
        }
    }

    /// <summary>
    /// Console.Jdbc.Execute.Selection：有选中时只跑选中片段，前面的脏语句不执行；
    /// 没有选中时回退到光标所在语句（与 DataGrip 的 Ctrl+Alt+Enter 一致）。
    /// </summary>
    private async Task ExecuteSelectionAsync()
    {
        var selection = _editor.TextArea.Selection;
        if (selection.IsEmpty)
        {
            var caret = CurrentStatement();
            if (string.IsNullOrWhiteSpace(caret))
            {
                SetStatus("光标处没有可执行的语句", error: true);
                return;
            }

            await RunConsoleStatementAsync(caret, "执行光标语句");
            return;
        }

        await RunConsoleStatementAsync(selection.GetText(), "执行选中语句");
    }

    /// <summary>Console.Jdbc.Execute.Snippet：选中片段；没有选中取当前行作为片段。</summary>
    private async Task ExecuteSnippetAsync()
    {
        var selection = _editor.TextArea.Selection;
        string sql;
        if (selection.IsEmpty)
        {
            var line = _editor.Document.GetLineByOffset(_editor.CaretOffset);
            sql = _editor.Document.GetText(line.Offset, line.Length);
        }
        else
        {
            sql = selection.GetText();
        }

        await RunConsoleStatementAsync(sql.Trim(), "执行片段");
    }

    private async Task<QueryResult?> RunConsoleStatementAsync(string sql, string label)
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return null;
        }

        if (_busy)
        {
            SetStatus("已有语句在执行", error: true);
            return null;
        }

        if (string.IsNullOrWhiteSpace(sql))
        {
            SetStatus("没有可执行的语句", error: true);
            return null;
        }

        _busy = true;
        SetRunning(true);
        ShowQueryEditor();
        AppendOutput(label + "：" + Preview(sql));
        try
        {
            var outcome = await _pipeline.RunAsync(_session, sql, CancellationToken.None);
            ApplyResult(outcome.Result);
            _lastSql = outcome.Statement;
            RecordHistory(outcome.Statement, outcome.Total, ResultRowCount(outcome.Result));
            SetStatus("执行完成 · " + outcome.Result.Elapsed.TotalMilliseconds.ToString("F1") + " ms");
            AppendOutput(_resultSummary.Text ?? string.Empty);
            return outcome.Result;
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("失败：" + ex.Message);
            RecordHistoryFailure(sql, ex.Message);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("失败：" + ex.Message);
            RecordHistoryFailure(sql, ex.Message);
        }
        finally
        {
            _busy = false;
            SetRunning(false);
            UpdateTransactionBar();
        }

        return null;
    }

    #endregion

    #region 执行计划

    /// <summary>Console.Jdbc.ExplainAnalyse.Raw：Analyze 计划取文本原文；方言不支持时明确提示，不发错 SQL。</summary>
    private async Task ExplainAnalyzeRawAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        var document = _editor.Text ?? string.Empty;
        var sql = StatementAtCaret(document, _editor.TextArea.Caret.Offset);
        if (string.IsNullOrWhiteSpace(sql))
        {
            SetStatus("光标处没有可分析的语句", error: true);
            return;
        }

        var plain = sql.Trim().TrimEnd(';');
        try
        {
            var plan = await _session.ExplainAnalyzeAsync(plain, CancellationToken.None);
            ShowPlan(sql, plan);
            KeepPlan(sql, plan);
            SetStatus("执行计划（Analyze 原文）· " + plan.Elapsed.TotalMilliseconds.ToString("F1") + " ms");
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("执行计划失败：" + ex.Message);
        }
    }

    /// <summary>
    /// Console.Jdbc.ExplainPlan.Raw：估算计划原文（PG TEXT / MySQL TRADITIONAL / MSSQL
    /// SHOWPLAN_ALL），不真跑语句，原文行进结果网格。
    /// </summary>
    private async Task ExplainPlanRawAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        var document = _editor.Text ?? string.Empty;
        var sql = StatementAtCaret(document, _editor.TextArea.Caret.Offset);
        if (string.IsNullOrWhiteSpace(sql))
        {
            SetStatus("光标处没有可解释的语句", error: true);
            return;
        }

        try
        {
            var plan = await _session.ExplainPlanRawAsync(sql.Trim().TrimEnd(';'), CancellationToken.None);
            ApplyResult(plan);
            ShowResultTab(ResultTab.Data);
            KeepPlan(sql, plan);
            SetStatus("估算计划原文 · " + plan.Elapsed.TotalMilliseconds.ToString("F1") + " ms");
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("估算计划失败：" + ex.Message);
        }
    }

    /// <summary>
    /// 角色 / 仓库选择器入口。仅 Snowflake 类方言提供；其它方言在状态栏与输出区给出
    /// 方言级明示，不允许静默隐藏入口。
    /// </summary>
    private void ShowRoleWarehouseChooser()
    {
        var dialect = _session?.Dialect ?? SqlDialects.For(ProviderId);
        if (dialect.SupportsRoleWarehouse)
        {
            SetStatus("当前方言支持角色与仓库选择：" + dialect.Id);
            AppendOutput("角色 / 仓库选择器（" + dialect.Id + "）已就位。");
            return;
        }

        var message = "当前方言（" + dialect.Id + "）不提供角色与仓库选择；角色 / 仓库选择仅 Snowflake 类方言可用。";
        SetStatus(message, error: true);
        AppendOutput(message);
    }

    /// <summary>Jdbc.OpenConsole.Any：弹任意数据源选择器，选中后连接并开出对应控制台。</summary>
    private Task OpenConsoleAnyAsync() => OpenConsoleAnyAsync(null);

    private async Task OpenConsoleAnyAsync(string? savedName)
    {
        var saved = SavedConnections();
        if (saved.Count == 0)
        {
            SetStatus("没有已保存的数据源，先新建连接再打开控制台", error: true);
            return;
        }

        var picked = savedName is null
            ? await Connections.Profiles.DataSourcePickerWindow.ShowAsync(this, saved)
            : saved.FirstOrDefault(connection => connection.Name.Equals(savedName, StringComparison.OrdinalIgnoreCase));
        if (picked is null)
        {
            SetStatus("已取消选择数据源");
            return;
        }

        await ConnectSavedAsync(picked, null);
        AddQueryTab();
        ShowQueryEditor();
    }

    /// <summary>Console.Jdbc.ExplainPlan.ShowMissing：真实取计划，仅当结果为空时标缺失。</summary>
    private async Task ShowMissingPlanAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        var document = _editor.Text ?? string.Empty;
        var sql = StatementAtCaret(document, _editor.TextArea.Caret.Offset);
        QueryResult plan;
        try
        {
            plan = await _session.ExplainAsync(sql, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("执行计划失败：" + ex.Message);
            return;
        }

        ShowMissingPlan(plan, sql);
    }

    private void ShowMissingPlan(QueryResult plan, string sql)
    {
        if (!PlanIsMissing(plan))
        {
            ShowPlan(sql, plan);
            return;
        }

        var note = "未生成执行计划：该数据源未返回计划文本（" + Preview(sql) + "）";
        _planView.Show(note, null);
        ShowResultTab(ResultTab.Plan);
        AppendOutput(note);
    }

    private static bool PlanIsMissing(QueryResult plan) =>
        plan.Columns.Count == 0 && plan.Rows.Count == 0 && string.IsNullOrWhiteSpace(plan.Message);

    #endregion

    #region 事务

    /// <summary>Console.Transaction.RevertAndRollback：先放弃网格待提交改动，再回滚事务。</summary>
    private async Task RevertAndRollbackAsync()
    {
        _grid.ClearEdits();
        UpdateEditBar();
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        try
        {
            await _session.RollbackAsync(CancellationToken.None);
            SetStatus("已放弃改动并回滚事务");
            AppendOutput("放弃待提交改动并回滚事务");
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
            AppendOutput("回滚失败：" + ex.Message);
        }
        finally
        {
            UpdateTransactionBar();
        }
    }

    #endregion

    #region 自检回读

    internal int QueryDocumentCountForTest => _queryDocs.Count;

    internal int HistoryCountForTest => _history.Count;

    internal string EditorTextForTest => _editor.Text ?? string.Empty;

    internal void SetEditorTextForTest(string text)
    {
        ClearSnippetStateForTest();
        SetSql(text);
    }

    internal void OpenConsoleInPathForTest(string? path) => OpenConsoleInPath(path);

    internal void OpenConsoleForTest() => OpenConsole();

    internal int OpenConsoleNewForTest() => OpenConsoleNew();

    internal void OpenConsoleNewGenerateForTest() => OpenConsoleNewGenerate();

    internal void DuplicateQueryDocumentForTest() => DuplicateQueryDocument();

    internal void ConsoleSplitLineForTest() => ConsoleSplitLine();

    internal void BrowseQueryHistoryForTest() => BrowseQueryHistory();

    internal void ShowWorkspaceHintForTest() => ShowWorkspaceHint();

    internal Task ExecuteMultilineForTestAsync() => ExecuteMultilineAsync();

    internal Task ExecuteCaretPlainForTestAsync() => ExecuteCaretPlainAsync();

    internal Task ExecuteSelectionForTestAsync() => ExecuteSelectionAsync();

    internal Task ExecuteSnippetForTestAsync() => ExecuteSnippetAsync();

    internal Task ExplainAnalyzeRawForTestAsync() => ExplainAnalyzeRawAsync();

    internal Task ExplainPlanRawForTestAsync() => ExplainPlanRawAsync();

    internal void ShowRoleWarehouseChooserForTest() => ShowRoleWarehouseChooser();

    internal Task OpenConsoleAnyForTestAsync(string? savedName = null) => OpenConsoleAnyAsync(savedName);

    internal Task ShowMissingPlanForTestAsync() => ShowMissingPlanAsync();

    internal int QueryDocCountForTest => _queryDocs.Count;

    internal string QueryDocTitleForTest(int index) => _queryDocs[index].Title;

    internal string QueryDocTextForTest(int index) => _queryDocs[index].Text;

    internal void ShowQueryDocForTest(int index) => ShowDocument(index);

    internal void SelectRangeForTest(int start, int length)
    {
        _editor.SelectionStart = start;
        _editor.SelectionLength = length;
    }

    /// <summary>自检：按语句切分当前控制台，回传条数与各片段，便于核对字符串 / 注释 / GO 边界。</summary>
    internal string SplitConsoleStatementsForTest()
    {
        var text = _editor.Text ?? string.Empty;
        var ranges = StatementSplitter.Split(text);
        var slices = ranges.Select(range => text.Substring(range.Start, range.Length).Trim());
        return "STMT=" + ranges.Count + "|" + string.Join(" ;; ", slices);
    }

    internal int GridRowCountForTest => _grid.TotalRowCount;

    internal string GridFirstRowForTest()
    {
        if (_grid.TotalRowCount == 0)
        {
            return string.Empty;
        }

        var values = _grid.RowValuesAt(0);
        return string.Join("  ", values.Select(static value => value?.ToString() ?? "NULL"));
    }

    internal string LastPlanTextForTest => _lastPlan?.Text ?? string.Empty;

    /// <summary>自检：按表 / 列 / 关键字归类当前光标处的补全候选数。</summary>
    internal async Task<string> CompletionBreakdownForTest()
    {
        var text = _editor.Text ?? string.Empty;
        var items = await new SqlCompletionProvider(_schema.Tables, _session?.Descriptor.Id)
            .GetAsync(new CompletionRequest(text, _editor.TextArea.Caret.Offset, null, null), CancellationToken.None);
        var byKind = items.GroupBy(item => item.Kind).ToDictionary(group => group.Key, group => group.Count());
        return "total=" + items.Count +
               " table=" + byKind.GetValueOrDefault("table") +
               " column=" + byKind.GetValueOrDefault("column") +
               " keyword=" + byKind.GetValueOrDefault("keyword");
    }

    internal Task RevertAndRollbackForTestAsync() => RevertAndRollbackAsync();

    #endregion
}
