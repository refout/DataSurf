namespace DataSurf.Desktop.Workspace.Switcher;

/// <summary>切换器选中项的环形步进计算：空列表返回 -1，越界按条数取模。</summary>
internal static class SwitcherSelection
{
    /// <summary>在候选列表上环形步进选中项；空列表返回 -1，越界按条数取模。</summary>
    /// <param name="count">候选条数。</param>
    /// <param name="index">当前选中项下标。</param>
    /// <param name="delta">步进偏移，可正可负。</param>
    /// <returns>步进后的下标；列表为空时返回 -1。</returns>
    public static int Wrap(int count, int index, int delta)
    {
        if (count <= 0)
        {
            return -1;
        }

        var current = index < 0 ? 0 : index;
        return (current + delta + count) % count;
    }
}
