using DataSurf.Core.Console;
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
}
