using Avalonia.Platform.Storage;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Shell;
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

    /// <summary>Console.Jdbc.Execute.3：只跑选中语句；没有选中不回退整段脚本。</summary>
    private async Task ExecuteSelectionAsync()
    {
        var selection = _editor.TextArea.Selection;
        if (selection.IsEmpty)
        {
            SetStatus("没有选中语句", error: true);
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
        var analyzeSql = _session.Dialect.ExplainAnalyze(plain);
        if (analyzeSql is null)
        {
            SetStatus("该数据源不提供 Analyze 原文", error: true);
            AppendOutput("该数据源不提供 Analyze 原文：" + Preview(sql));
            return;
        }

        try
        {
            var plan = await _session.ExecuteAsync(analyzeSql, CancellationToken.None);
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

    internal void SetEditorTextForTest(string text) => SetSql(text);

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

    internal Task ShowMissingPlanForTestAsync() => ShowMissingPlanAsync();

    internal Task RevertAndRollbackForTestAsync() => RevertAndRollbackAsync();

    #endregion
}
