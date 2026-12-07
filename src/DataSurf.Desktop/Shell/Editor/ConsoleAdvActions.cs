using DataSurf.Core.Console;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// CONSOLE-ADV 控制台高级能力的 Shell 侧接线：跨方言计划解析回读、参数清单、
/// 格式化与词法级重构动作。Core 算法在 <see cref="DataSurf.Core.Console"/>，这里只接编辑器与会话。
/// </summary>
internal sealed partial class ShellWindow
{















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
