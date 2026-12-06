using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 诊断跳转：基于 <see cref="Editors.SqlDiagnosticOverlay"/> 的诊断集，
/// 跳到下一处 / 上一处错误行并高亮选中；越过边界时循环回到另一端并在状态栏提示。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>GotoNextError：跳到下一处错误。</summary>
    private void GotoNextErrorAction() => GotoDiagnostic(forward: true);

    /// <summary>GotoPreviousError：跳到上一处错误。</summary>
    private void GotoPreviousErrorAction() => GotoDiagnostic(forward: false);

    private bool GotoDiagnostic(bool forward)
    {
        var errors = _overlay.CurrentDiagnostics
            .Where(static diagnostic => diagnostic.Severity == SqlDiagnosticSeverity.Error)
            .OrderBy(static diagnostic => diagnostic.Start)
            .ToArray();
        if (errors.Length == 0)
        {
            SetStatus("当前没有错误诊断");
            return false;
        }

        var caret = _editor.TextArea.Caret.Offset;
        SqlDiagnostic target;
        var wrapped = false;
        if (forward)
        {
            var next = errors.FirstOrDefault(diagnostic => diagnostic.Start > caret);
            if (next is null)
            {
                wrapped = true;
                target = errors[0];
            }
            else
            {
                target = next;
            }
        }
        else
        {
            var previous = errors.LastOrDefault(diagnostic => diagnostic.Start < caret);
            if (previous is null)
            {
                wrapped = true;
                target = errors[^1];
            }
            else
            {
                target = previous;
            }
        }

        var length = Math.Max(target.Length, 1);
        _editor.Select(target.Start, length);
        _editor.TextArea.Caret.Offset = target.Start + length;
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();

        var boundary = forward
            ? (wrapped ? "已到末尾，循环回到第一条错误" : "跳到下一处错误")
            : (wrapped ? "已到开头，循环回到最后一条错误" : "跳到上一处错误");
        SetStatus(boundary + "：" + target.Message);
        return true;
    }

    internal bool GotoNextErrorForTest() => GotoDiagnostic(forward: true);

    internal bool GotoPreviousErrorForTest() => GotoDiagnostic(forward: false);

    internal int ErrorDiagnosticCountForTest =>
        _overlay.CurrentDiagnostics.Count(static diagnostic => diagnostic.Severity == SqlDiagnosticSeverity.Error);
}
