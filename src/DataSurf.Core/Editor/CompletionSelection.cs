namespace DataSurf.Core.Editor;

/// <summary>补全列表选中项的纯规则：打开与重新过滤后回到第一项；方向键、Home / End 在候选间移动。</summary>
public static class CompletionSelection
{
    /// <summary>初始 / 重新过滤后的选中下标（第一项）。</summary>
    public const int FirstIndex = 0;

    /// <summary>按方向键移动选中项；无候选时返回 -1。</summary>
    public static int Move(int current, int delta, int count)
    {
        if (count <= 0)
        {
            return -1;
        }

        return Math.Clamp(current + delta, 0, count - 1);
    }

    /// <summary>Home 键：回到第一项。</summary>
    public static int Home(int count) => count > 0 ? FirstIndex : -1;

    /// <summary>End 键：跳到最后一项。</summary>
    public static int End(int count) => count > 0 ? count - 1 : -1;
}
