namespace DataSurf.Core.Editor;

/// <summary>补全浮层参与判定的按键类别。</summary>
public enum CompletionKeyKind
{
    /// <summary>除回车、Tab、Esc 以外的按键。</summary>
    Other,

    /// <summary>回车。</summary>
    Enter,

    /// <summary>Tab。</summary>
    Tab,

    /// <summary>Esc。</summary>
    Escape,
}

/// <summary>补全浮层对一次按键的处置结论。</summary>
public enum CompletionOutcome
{
    /// <summary>有显式选中项（含默认高亮的第一项）：补全并关闭浮层。</summary>
    Accept,

    /// <summary>无浮层 / 无候选：交回编辑器按默认行为处理（换行、缩进等）。</summary>
    PassThrough,

    /// <summary>Esc：仅关闭浮层，不改文本、不切焦点。</summary>
    CloseOnly,
}

/// <summary>
/// 补全浮层的纯规则判定：与 UI 框架解耦。输入浮层是否打开、是否有选中项、候选数量与按键类别，
/// 输出处置结论。关键不变式：任何情况下都不返回「Accept 之后再提交」；接受补全不等于提交语句。
/// </summary>
public static class CompletionAcceptPolicy
{
    /// <summary>
    /// 判定一次按键应当如何处置补全浮层。
    /// </summary>
    /// <param name="isOpen">补全浮层当前是否打开。</param>
    /// <param name="hasSelection">浮层当前是否有选中项。</param>
    /// <param name="candidateCount">当前候选数量。</param>
    /// <param name="key">按键类别。</param>
    public static CompletionOutcome Decide(bool isOpen, bool hasSelection, int candidateCount, CompletionKeyKind key)
    {
        if (key == CompletionKeyKind.Escape)
        {
            return isOpen ? CompletionOutcome.CloseOnly : CompletionOutcome.PassThrough;
        }

        if (!isOpen || candidateCount <= 0)
        {
            return CompletionOutcome.PassThrough;
        }

        if ((key == CompletionKeyKind.Enter || key == CompletionKeyKind.Tab) && hasSelection)
        {
            return CompletionOutcome.Accept;
        }

        return CompletionOutcome.PassThrough;
    }
}
