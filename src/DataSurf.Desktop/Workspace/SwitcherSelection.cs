namespace DataSurf.Desktop.Workspace;

/// <summary>切换器选中项的环形步进计算：空列表返回 -1，越界按条数取模。</summary>
internal static class SwitcherSelection
{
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
