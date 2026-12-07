namespace DataSurf.Desktop.Workspace.Search;

/// <summary>
/// 命令面板候选按 Kind 分组后的边界计算：纯函数，不碰界面状态。
/// </summary>
internal static class PaletteGroupNavigator
{
    /// <summary>返回每个分组首项的下标，保持候选原序，Kind 首次出现处入列。</summary>
    public static IReadOnlyList<int> GroupStarts(IReadOnlyList<string> kinds)
    {
        var starts = new List<int>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < kinds.Count; i++)
        {
            if (seen.Add(kinds[i]))
            {
                starts.Add(i);
            }
        }

        return starts;
    }

    /// <summary>从当前选中项跳到下一个 / 上一个分组的首项；单分组或越界返回原下标。</summary>
    public static int MoveToGroup(IReadOnlyList<string> kinds, int index, bool forward)
    {
        if (kinds.Count == 0)
        {
            return -1;
        }

        var starts = GroupStarts(kinds);
        if (starts.Count <= 1)
        {
            return Math.Clamp(index, 0, kinds.Count - 1);
        }

        var current = Math.Clamp(index, 0, kinds.Count - 1);
        if (forward)
        {
            return starts.FirstOrDefault(start => start > current, starts[0]);
        }

        return starts.LastOrDefault(start => start < current, starts[^1]);
    }
}
