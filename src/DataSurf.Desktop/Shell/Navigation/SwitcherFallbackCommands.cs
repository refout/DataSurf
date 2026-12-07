using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 切换器回退遍历与问题项之间切换：回退清单由页签 + 树里已加载对象构成，
/// 问题项来自编辑器上一轮真实跑出来的 <see cref="SqlDiagnostic"/>。没有诊断时如实提示“无问题项”，
/// 不做空转占位。
/// </summary>
internal sealed partial class ShellWindow
{
    private int _switcherFallbackCount;
    private int _switcherIterateCount;
    private int _problemNavigatedCount;
    private bool _recentEditedChangedOnly;

    /// <summary>SwitcherFallback：按回退清单打开切换器（页签 + 已加载对象）。</summary>
    internal void SwitcherFallbackAction()
    {
        _switcherFallbackCount++;
        OpenSwitcher();
    }

    /// <summary>SwitcherForwardFallback：回退清单里前进一项；浮层未开则先按回退清单打开。</summary>
    internal void SwitcherForwardFallbackAction() => SwitcherMove(1);

    /// <summary>SwitcherBackwardFallback：回退清单里后退一项；浮层未开则先按回退清单打开。</summary>
    internal void SwitcherBackwardFallbackAction() => SwitcherMove(-1);

    /// <summary>SwitcherIterateItemsFallback：迭代到下一项并直接激活，不保持浮层停留。</summary>
    internal void SwitcherIterateItemsFallbackAction()
    {
        if (!_switcher.IsOpen)
        {
            OpenSwitcher();
        }

        _switcherIterateCount++;
        _switcher.ActivateNext();
    }

    /// <summary>SwitcherNextProblem：跳到编辑器诊断的下一个问题项。</summary>
    internal void SwitcherNextProblemAction() => MoveProblem(forward: true, fallback: false);

    /// <summary>SwitcherNextProblemFallback：浮层关闭时回退到编辑器诊断列表，跳到下一个问题项。</summary>
    internal void SwitcherNextProblemFallbackAction() => MoveProblem(forward: true, fallback: true);

    /// <summary>SwitcherPreviousProblem：跳到编辑器诊断的上一个问题项。</summary>
    internal void SwitcherPreviousProblemAction() => MoveProblem(forward: false, fallback: false);

    /// <summary>SwitcherPreviousProblemFallback：浮层关闭时回退到编辑器诊断列表，跳到上一个问题项。</summary>
    internal void SwitcherPreviousProblemFallbackAction() => MoveProblem(forward: false, fallback: true);

    /// <summary>SwitcherRecentEditedChangedToggleCheckBoxFallback：切换“仅最近编辑 / 有未保存修改”过滤。</summary>
    internal void SwitcherRecentEditedChangedToggleAction()
    {
        _recentEditedChangedOnly = !_switcher.ChangedOnly;
        _switcher.ChangedOnly = _recentEditedChangedOnly;
        SetStatus(_recentEditedChangedOnly ? "切换器：仅显示有未保存修改的页签" : "切换器：显示全部候选项");
    }

    private void MoveProblem(bool forward, bool fallback)
    {
        var diagnostics = _overlay.CurrentDiagnostics;
        if (diagnostics.Count == 0)
        {
            SetStatus("无问题项");
            return;
        }

        var caret = _editor.CaretOffset;
        var ordered = diagnostics.OrderBy(static diagnostic => diagnostic.Start).ToArray();

        int target;
        if (forward)
        {
            var next = ordered.FirstOrDefault(diagnostic => diagnostic.Start > caret);
            target = next is null ? ordered[0].Start : next.Start;
        }
        else
        {
            var previous = ordered.LastOrDefault(diagnostic => diagnostic.Start < caret);
            target = previous is null ? ordered[^1].Start : previous.Start;
        }

        var hit = ordered.First(diagnostic => diagnostic.Start == target);
        _editor.CaretOffset = target;
        _editor.Focus();
        _problemNavigatedCount++;
        var scope = fallback ? "（回退到编辑器诊断）" : string.Empty;
        SetStatus((forward ? "下一个" : "上一个") + "问题：" + hit.Message + scope);
    }

    /// <summary>自检：回退清单打开次数。</summary>
    internal int SwitcherFallbackCountForTest => _switcherFallbackCount;

    /// <summary>自检：迭代激活次数。</summary>
    internal int SwitcherIterateCountForTest => _switcherIterateCount;

    /// <summary>自检：问题项跳转次数。</summary>
    internal int ProblemNavigatedCountForTest => _problemNavigatedCount;

    /// <summary>自检：当前是否处于“仅未保存修改”过滤。</summary>
    internal bool RecentEditedChangedOnlyForTest => _switcher.ChangedOnly;
}
