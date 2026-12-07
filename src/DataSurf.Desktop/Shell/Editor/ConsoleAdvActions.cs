using DataSurf.Abstractions;
using DataSurf.Core.Console;
using DataSurf.Core.History;
using DataSurf.Core.Sql;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// CONSOLE-ADV 控制台高级能力的 Shell 侧接线：跨方言计划解析回读、参数清单、
/// 格式化与词法级重构动作。Core 算法在 <see cref="DataSurf.Core.Console"/>，这里只接编辑器与会话。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>自检：把最近一份计划交给跨方言解析器，回读解析口径与节点数。</summary>
    internal string ParseLastPlanForTest()
    {
        var raw = _lastPlan?.Text ?? string.Empty;
        var result = PlanTreeParser.Parse(ProviderId, raw);
        return "plan parsed=" + (result.Parsed ? 1 : 0) + " nodes=" + result.NodeCount
               + (result.Note is null ? string.Empty : " note=" + result.Note);
    }

    /// <summary>自检：当前语句识别出的占位符（:name / @name / $n / ?）。</summary>
    internal string ParameterKeysForTest()
    {
        var sql = CurrentStatement() ?? string.Empty;
        var keys = ParameterBinder.Describe(sql);
        return "params=" + keys.Count + " keys=" + string.Join(",", keys);
    }

    /// <summary>自检：给无别名表引入别名并回填当前语句。</summary>
    internal string RefactorIntroduceAliasForTest() =>
        ApplyStatementRefactor(SqlRefactor.IntroduceAlias);

    /// <summary>自检：去掉表引用后的别名并回填当前语句。</summary>
    internal string RefactorRemoveAliasForTest() =>
        ApplyStatementRefactor(SqlRefactor.RemoveAlias);

    /// <summary>自检：FROM 子查询提为 CTE 并回填当前语句。</summary>
    internal string RefactorLiftCteForTest() =>
        ApplyStatementRefactor(SqlRefactor.LiftSubqueryToCte);

    /// <summary>自检：展开星号；列清单由表结构提供，未接结构前保留星号并说明。</summary>
    internal string RefactorExpandStarForTest() =>
        ApplyStatementRefactor(sql => SqlRefactor.ExpandStar(sql, Array.Empty<string>()));

    /// <summary>
    /// 按当前活动会话的表结构真实展开光标语句里的 <c>*</c>：解析 FROM/JOIN 首表 →
    /// <see cref="IDbSession.GetColumnsAsync"/> 取列清单 → 原地替换。未连接 / 解析不到表 /
    /// 取列失败时保留 <c>*</c> 并在状态栏写明具体原因，不静默降级。
    /// </summary>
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
    internal int PlanViewNodeCountForTest => _planView.NodeCount;

    /// <summary>自检：把一份计划样例交给跨方言解析器并显示到计划页。</summary>
    internal void LoadPlanSampleForTest(string provider, string text)
    {
        var parsed = PlanTreeParser.Parse(provider, text);
        _planView.Show(parsed, text);
    }

    /// <summary>自检：把已经归一的计划结果回填计划页并切到计划页签。</summary>
    internal void LoadPlanResultForTest(PlanParseResult parsed, string raw)
    {
        _planView.Show(parsed, raw);
        ShowResultTab(ResultTab.Plan);
    }

    /// <summary>自检：代价图例是否随计划树显示。</summary>
    internal bool LegendVisibleForTest => _planView.LegendVisibleForTest;

    /// <summary>自检：对比窗三类标识在当前主题下的最低对比度比。</summary>
    internal double CompareMinContrastForTest => ResultCompareWindow.MinContrast;

    /// <summary>自检：清空全部历史记录。</summary>
    internal void ClearHistoryForTest() => _history.Clear();

    /// <summary>自检：在新页签重跑一条历史语句。</summary>
    internal void RerunHistoryEntryForTest(HistoryEntry entry) => RerunHistoryEntry(entry);

    /// <summary>自检：构造别名补全的 diff 预览，回读是否改动与增删行数（不回填、不弹窗）。</summary>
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

    private string ApplyStatementRefactor(Func<string, RefactorResult> action)
    {
        if (CurrentStatementRange() is not { } range)
        {
            SetStatus("光标不在可重构的语句上", error: true);
            return "refactor=none notes=0";
        }

        var original = _editor.Document.GetText(range.Start, range.Length);
        var result = action(original);
        _editor.Document.Replace(range.Start, range.Length, result.Sql);
        SetStatus(string.Join("；", result.Notes));
        var changed = string.Equals(result.Sql, original, StringComparison.Ordinal) ? 0 : 1;
        return "refactor=" + changed + " notes=" + result.Notes.Count;
    }

    /// <summary>别名补全：先出 diff 预览，接受后才回填编辑器。</summary>
    private Task RefactorAliasWithPreviewAsync() => ApplyWithPreviewAsync(SqlRefactor.IntroduceAlias);

    /// <summary>子查询提为 CTE：先出 diff 预览，接受后才回填编辑器。</summary>
    private Task RefactorCteWithPreviewAsync() => ApplyWithPreviewAsync(SqlRefactor.LiftSubqueryToCte);

    /// <summary>重构预览闭环：构造前后对照，弹窗等待接受 / 拒绝；拒绝保留原文，接受才回填。</summary>
    private async Task<bool> ApplyWithPreviewAsync(Func<string, RefactorResult> action)
    {
        if (CurrentStatementRange() is not { } range)
        {
            SetStatus("光标不在可重构的语句上", error: true);
            return false;
        }

        var original = _editor.Document.GetText(range.Start, range.Length);
        var result = action(original);
        var preview = RefactorPreview.Build(original, result);
        if (!preview.Changed)
        {
            SetStatus(string.Join("；", result.Notes));
            return false;
        }

        var accepted = await RefactorPreviewWindow.ShowAsync(this, preview);
        if (!accepted)
        {
            SetStatus("已拒绝重构");
            return false;
        }

        _editor.Document.Replace(range.Start, range.Length, preview.Rewritten);
        SetStatus(string.Join("；", result.Notes));
        return true;
    }
}
