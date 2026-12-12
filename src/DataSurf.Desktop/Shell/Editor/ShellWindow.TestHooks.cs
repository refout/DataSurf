using DataSurf.Abstractions;
using DataSurf.Editor;
using DataSurf.Sql.Structure;
using DataSurf.Core.Console;
using DataSurf.Core.History;
using DataSurf.Core.Sql;
using DataSurf.Core.Actions;
using DataSurf.Core.Bookmarks;
using Avalonia.Media;
using AvaloniaEdit.CodeCompletion;

namespace DataSurf.Desktop.Shell.Chrome;

internal sealed partial class ShellWindow
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal int QueryDocumentCountForTest => _queryDocs.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int HistoryCountForTest => _history.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string EditorTextForTest => _editor.Text ?? string.Empty;

    // 仅供测试/自检使用：产品代码不得调用。
    internal IBrush? CaretBrushForTest => _editor.TextArea.Caret.CaretBrush;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetEditorTextForTest(string text)
    {
        ClearSnippetStateForTest();
        SetSql(text);
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal void OpenConsoleInPathForTest(string? path) => OpenConsoleInPath(path);

    // 仅供测试/自检使用：产品代码不得调用。
    internal void OpenConsoleForTest() => OpenConsole();

    // 仅供测试/自检使用：产品代码不得调用。
    internal int OpenConsoleNewForTest() => OpenConsoleNew();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void OpenConsoleNewGenerateForTest() => OpenConsoleNewGenerate();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void DuplicateQueryDocumentForTest() => DuplicateQueryDocument();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ConsoleSplitLineForTest() => ConsoleSplitLine();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void BrowseQueryHistoryForTest() => BrowseQueryHistory();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowWorkspaceHintForTest() => ShowWorkspaceHint();

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task ExecuteMultilineForTestAsync() => ExecuteMultilineAsync();

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task ExecuteCaretPlainForTestAsync() => ExecuteCaretPlainAsync();

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task ExecuteSelectionForTestAsync() => ExecuteSelectionAsync();

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task ExecuteSnippetForTestAsync() => ExecuteSnippetAsync();

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task ExplainAnalyzeRawForTestAsync() => ExplainAnalyzeRawAsync();

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task ExplainPlanRawForTestAsync() => ExplainPlanRawAsync();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowRoleWarehouseChooserForTest() => ShowRoleWarehouseChooser();

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task OpenConsoleAnyForTestAsync(string? savedName = null) => OpenConsoleAnyAsync(savedName);

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task ShowMissingPlanForTestAsync() => ShowMissingPlanAsync();

    // 仅供测试/自检使用：产品代码不得调用。
    internal int QueryDocCountForTest => _queryDocs.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string QueryDocTitleForTest(int index) => _queryDocs[index].Title;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string QueryDocTextForTest(int index) => _queryDocs[index].Text;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowQueryDocForTest(int index) => ShowDocument(index);

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SelectRangeForTest(int start, int length)
    {
        _editor.SelectionStart = start;
        _editor.SelectionLength = length;
    }

    /// <summary>自检：按语句切分当前控制台，回传条数与各片段，便于核对字符串 / 注释 / GO 边界。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string SplitConsoleStatementsForTest()
    {
        var text = _editor.Text ?? string.Empty;
        var ranges = StatementSplitter.Split(text);
        var slices = ranges.Select(range => text.Substring(range.Start, range.Length).Trim());
        return "STMT=" + ranges.Count + "|" + string.Join(" ;; ", slices);
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal int GridRowCountForTest => _grid.TotalRowCount;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string GridFirstRowForTest()
    {
        if (_grid.TotalRowCount == 0)
        {
            return string.Empty;
        }

        var values = _grid.RowValuesAt(0);
        return string.Join("  ", values.Select(static value => value?.ToString() ?? "NULL"));
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal string LastPlanTextForTest => _lastPlan?.Text ?? string.Empty;

    /// <summary>自检：按表 / 列 / 关键字归类当前光标处的补全候选数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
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

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task RevertAndRollbackForTestAsync() => RevertAndRollbackAsync();

    /// <summary>自检：把最近一份计划交给跨方言解析器，回读解析口径与节点数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string ParseLastPlanForTest()
    {
        var raw = _lastPlan?.Text ?? string.Empty;
        var result = PlanTreeParser.Parse(ProviderId, raw);
        return "plan parsed=" + (result.Parsed ? 1 : 0) + " nodes=" + result.NodeCount
               + (result.Note is null ? string.Empty : " note=" + result.Note);
    }

    /// <summary>自检：当前语句识别出的占位符（:name / @name / $n / ?）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string ParameterKeysForTest()
    {
        var sql = CurrentStatement() ?? string.Empty;
        var keys = ParameterBinder.Describe(sql);
        return "params=" + keys.Count + " keys=" + string.Join(",", keys);
    }

    /// <summary>自检：给无别名表引入别名并回填当前语句。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string RefactorIntroduceAliasForTest() =>
        ApplyStatementRefactor(SqlRefactor.IntroduceAlias);

    /// <summary>自检：去掉表引用后的别名并回填当前语句。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string RefactorRemoveAliasForTest() =>
        ApplyStatementRefactor(SqlRefactor.RemoveAlias);

    /// <summary>自检：FROM 子查询提为 CTE 并回填当前语句。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string RefactorLiftCteForTest() =>
        ApplyStatementRefactor(SqlRefactor.LiftSubqueryToCte);

    /// <summary>自检：展开星号；列清单由表结构提供，未接结构前保留星号并说明。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string RefactorExpandStarForTest() =>
        ApplyStatementRefactor(sql => SqlRefactor.ExpandStar(sql, Array.Empty<string>()));

    /// <summary>
    /// 按当前活动会话的表结构真实展开光标语句里的 <c>*</c>：解析 FROM/JOIN 首表 →
    /// <see cref="IDbSession.GetColumnsAsync"/> 取列清单 → 原地替换。未连接 / 解析不到表 /
    /// 取列失败时保留 <c>*</c> 并在状态栏写明具体原因，不静默降级。
    /// </summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task<string> RefactorExpandStarFromSchemaForTestAsync()
    {
        if (CurrentStatementRange() is not { } range)
        {
            SetStatus("不支持该语法：未识别到当前语句", error: true);
            return "star=unsupported reason=no-statement";
        }

        var original = _editor.Document.GetText(range.Start, range.Length);
        if (!original.Contains('*'))
        {
            SetStatus("语句里没有 *", error: true);
            return "star=no-star before=" + original;
        }

        if (_session is null)
        {
            SetStatus("未连接数据源，保留 *", error: true);
            return "star=disconnected before=" + original;
        }

        var references = TableReferenceExtractor.Extract(original);
        if (references.Count == 0)
        {
            SetStatus("不支持该语法：未解析到 FROM / JOIN 表，保留 *", error: true);
            return "star=unsupported reason=no-table before=" + original;
        }

        var reference = references[0];
        var schema = reference.Schema ?? _tree.SelectedObject?.Container ?? _currentSchema;
        var qualified = string.IsNullOrWhiteSpace(schema) ? reference.Table : schema + "." + reference.Table;

        IReadOnlyList<ColumnInfo> columns;
        try
        {
            columns = await _session.GetColumnsAsync(schema, reference.Table, CancellationToken.None);
        }
        catch (Exception ex)
        {
            SetStatus("找不到表 " + qualified + "：" + ex.Message, error: true);
            return "star=lookup-fail table=" + qualified + " reason=" + ex.Message;
        }

        if (columns.Count == 0)
        {
            SetStatus("找不到表 " + qualified + "：没有可读列，保留 *", error: true);
            return "star=empty table=" + qualified;
        }

        var names = columns.Select(static column => column.Name).ToArray();
        var result = SqlRefactor.ExpandStar(original, names);
        if (string.Equals(result.Sql, original, StringComparison.Ordinal))
        {
            SetStatus("不支持该语法：星号位置未匹配，保留 *", error: true);
            return "star=degrade before=" + original;
        }

        _editor.Document.Replace(range.Start, range.Length, result.Sql);
        SetStatus("已展开 " + names.Length + " 列：" + qualified);
        return "star=ok columns=" + names.Length + " before=" + original + " after=" + result.Sql;
    }

    /// <summary>自检：当前计划树解析出的节点总数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int PlanViewNodeCountForTest => _planView.NodeCount;

    /// <summary>自检：把一份计划样例交给跨方言解析器并显示到计划页。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void LoadPlanSampleForTest(string provider, string text)
    {
        var parsed = PlanTreeParser.Parse(provider, text);
        _planView.Show(parsed, text);
    }

    /// <summary>自检：把已经归一的计划结果回填计划页并切到计划页签。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void LoadPlanResultForTest(PlanParseResult parsed, string raw)
    {
        _planView.Show(parsed, raw);
        ShowResultTab(ResultTab.Plan);
    }

    /// <summary>自检：代价图例是否随计划树显示。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool LegendVisibleForTest => _planView.LegendVisibleForTest;

    /// <summary>自检：对比窗三类标识在当前主题下的最低对比度比。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal double CompareMinContrastForTest => ResultCompareWindow.MinContrast;

    /// <summary>自检：清空全部历史记录。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ClearHistoryForTest() => _history.Clear();

    /// <summary>自检：在新页签重跑一条历史语句。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void RerunHistoryEntryForTest(HistoryEntry entry) => RerunHistoryEntry(entry);

    /// <summary>自检：构造别名补全的 diff 预览，回读是否改动与增删行数（不回填、不弹窗）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string RefactorPreviewForTest()
    {
        if (CurrentStatementRange() is not { } range)
        {
            return "preview=none";
        }

        var original = _editor.Document.GetText(range.Start, range.Length);
        var result = SqlRefactor.IntroduceAlias(original);
        var preview = RefactorPreview.Build(original, result);
        return "preview=" + (preview.Changed ? 1 : 0)
               + " removed=" + preview.RemovedLines.Count
               + " added=" + preview.AddedLines.Count;
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal string OutputTextForTest => _outputLog.Text ?? string.Empty;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool ShortenTitlesForTest => _shortenTabTitles;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int FoldedRangeCountForTest => _foldedRangeCount;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string? LastJsonLiteralForTest => _lastJsonLiteral;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowDbmsOutputForTest() => ShowDbmsOutput();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ClearConsoleOutputForTest() => ClearConsoleOutput();

    // 仅供测试/自检使用：产品代码不得调用。
    internal string? ShowSelectionAsJsonForTest() => ShowSelectionAsJson();

    // 仅供测试/自检使用：产品代码不得调用。
    internal int FoldLinesLikeThisForTest() => FoldLinesLikeThis();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ToggleShortenTabTitlesForTest() => ToggleShortenTabTitles();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SelectAllEditorForTest() => _editor.SelectAll();

    /// <summary>自检：按指定 provider 把编辑器当前语句参数化并回填，返回改写文本。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string DialectParamForTest(string providerId)
    {
        var rewritten = SqlParameterRewrite.Parameterize(_editor.Text ?? string.Empty, providerId);
        SetSql(rewritten.Sql);
        return rewritten.Sql;
    }

    /// <summary>自检：绕开模态弹窗，直接按所选客户端投递；可选顺带重命名新页签。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task OutputChannelForTestAsync(string clientKey, string payload, string? renameTo)
    {
        _outputClientChoice = clientKey;
        RouteToOutputClient(clientKey, payload);
        if (renameTo is not null && _activeQuery is not null)
        {
            _activeQuery.Title = renameTo;
            if (_activeQuery.HeaderText is { } label)
            {
                label.Text = renameTo;
            }

            _outputTabRenameCount++;
        }

        await Task.CompletedTask;
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyDictionary<string, BookmarkSlotEntry> LetterSlotsForTest() => ActiveBookmarkSlots();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetBookmarkLetterForTest(char letter) => ToggleBookmarkSlot(letter.ToString());

    // 仅供测试/自检使用：产品代码不得调用。
    internal void GoToBookmarkLetterForTest(char letter) => GoToBookmarkSlot(letter.ToString());

    // 仅供测试/自检使用：产品代码不得调用。
    internal void AssignMnemonicForTest(char letter) => ToggleBookmarkSlot(letter.ToString());

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool ToggleBookmarkSlotForTest(string slot) => ToggleBookmarkSlot(slot);

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool GoToBookmarkSlotForTest(string slot) => GoToBookmarkSlot(slot);

    // 仅供测试/自检使用：产品代码不得调用。
    internal string? BookmarkDescriptionForTest(string slot) =>
        ActiveBookmarkSlots().TryGetValue(slot, out var entry) ? entry.DescriptionOrEmpty : null;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetBookmarkDescriptionForTest(string slot, string description)
    {
        var slots = ActiveBookmarkSlots();
        if (!slots.TryGetValue(slot, out var entry))
        {
            return;
        }

        slots[slot] = entry with { Description = description };
        PersistActiveSlots();
        RefreshBookmarks();
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool GotoNextErrorForTest() => GotoDiagnostic(forward: true);

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool GotoPreviousErrorForTest() => GotoDiagnostic(forward: false);

    // 仅供测试/自检使用：产品代码不得调用。
    internal int ErrorDiagnosticCountForTest =>
        _overlay.CurrentDiagnostics.Count(static diagnostic => diagnostic.Severity == SqlDiagnosticSeverity.Error);

    /// <summary>自检用：显示第一条诊断提示气泡，便于编辑器错误态入帧。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowFirstDiagnosticTipForTest() => _overlay.ShowFirst();

    /// <summary>自检用：返回第一条错误诊断文案（无则为空串）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string FirstErrorDiagnosticMessageForTest()
    {
        var first = _overlay.CurrentDiagnostics
            .FirstOrDefault(static diagnostic => diagnostic.Severity == SqlDiagnosticSeverity.Error);
        return first?.Message ?? string.Empty;
    }

    /// <summary>自检用：把第一条带建议的诊断就地改掉，返回改完的 SQL。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string ApplyFirstSuggestionForTest()
    {
        var text = _editor.Text ?? string.Empty;
        var first = SqlDiagnostics.Run(text, _schema.Tables)
            .FirstOrDefault(static diagnostic => diagnostic.Suggestion is not null);
        if (first is null)
        {
            return text;
        }

        _editor.CaretOffset = first.Start + 1;
        ApplySuggestionAtCaret();
        return _editor.Text ?? string.Empty;
    }

    /// <summary>自检用：关掉第一条提示，返回还剩几条。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string DismissFirstHintForTest()
    {
        var first = SqlDiagnostics.Run(_editor.Text ?? string.Empty, _schema.Tables)
            .FirstOrDefault(diagnostic => !IsDismissed(diagnostic));
        if (first is null)
        {
            return "none";
        }

        _editor.CaretOffset = first.Start + 1;
        DismissHintAtCaret();
        return SqlDiagnostics.Run(_editor.Text ?? string.Empty, _schema.Tables)
            .Count(diagnostic => !IsDismissed(diagnostic))
            .ToString();
    }

    /// <summary>自检用：跑一遍停顿诊断并返回当前问题数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void RunDiagnosticsForTest() => RunDiagnostics(silent: true);

    // 仅供测试/自检使用：产品代码不得调用。
    internal int CurrentDiagnosticCountForTest => _overlay.CurrentDiagnostics.Count;

    /// <summary>自检用：光标移到文本末尾。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void MoveCaretToEndForTest() =>
        _editor.TextArea.Caret.Offset = (_editor.Text ?? string.Empty).Length;

    /// <summary>自检用：把光标放到指定偏移。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetCaretOffsetForTest(int offset) => _editor.TextArea.Caret.Offset = offset;

    /// <summary>自检用：打开当前光标处的补全浮层。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Task OpenCompletionForTestAsync() => CompleteAsync(quiet: false);

    /// <summary>自检用：取当前已打开的补全浮层（顶层窗口，主窗位图不包含它）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal CompletionWindow? CompletionWindowForTest => _completion;

    /// <summary>自检用：关闭补全浮层。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void CloseCompletionForTest() => _completion?.Close();

    /// <summary>自检用：当前折叠区数量。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int EditorFoldingCountForTest => _foldingManager is null ? 0 : _foldingManager.AllFoldings.Count();

    /// <summary>自检用：按当前编辑器内容与光标位置刷新配对高亮。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void RefreshPairHighlightForTest() => RefreshPairHighlight();

    /// <summary>自检/外部改文用：清掉上一次模板留下的占位符区间，避免旧偏移落到新文档上。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ClearSnippetStateForTest() => ClearPlaceholders();

    /// <summary>自检用：当前占位符数量。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int SnippetPlaceholderCountForTest => _snippetPlaceholders.Count;

    /// <summary>自检用：打开查找（可带替换行）浮层。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowFindForTest(bool replace) => ShowFind(replace);

    /// <summary>自检用：关闭查找浮层。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void CloseFindBarForTest() => CloseFindBar();

    /// <summary>自检用：填充查找/替换框并刷新命中。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void PopulateFindForTest(string find, string? replace)
    {
        _findBox.Text = find;
        if (replace is not null)
        {
            _replaceBox.Text = replace;
        }

        RefreshFindMatches();
    }

    /// <summary>自检钩子：格式化当前编辑器文本，等价菜单「格式化 SQL」。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void FormatSqlForTest() => FormatSql();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SnapshotEditorHistoryForTest(string source, string content) =>
        _editorHistory.Snapshot(source, content);

    // 仅供测试/自检使用：产品代码不得调用。
    internal int LocalHistoryCountForTest(string source) => _editorHistory.List(source).Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string? LocalHistoryContentForTest(string source, string id) =>
        _editorHistory.Read(source, id);

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowLocalHistoryForTest() => ShowLocalHistory();

    // 仅供测试/自检使用：产品代码不得调用。
    internal EditorHistoryStore EditorHistoryForTest => _editorHistory;

    /// <summary>自检回读：折叠边栏当前是否已装到编辑器上。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool IsFoldingInstalledForTest => IsFoldingInstalled;

    /// <summary>自检回读：当前折叠区数量。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int FoldingCountForTest => InstalledFoldingCount;
}
