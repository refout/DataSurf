namespace DataSurf.Desktop.Workspace.Search;

/// <summary>文件内匹配定位：纯文本扫描，行号由外壳按文档偏移回填。</summary>
internal static class OccurrenceFinder
{
    /// <summary>
    /// 收集 <paramref name="text"/> 中 <paramref name="needle"/> 的全部出现偏移。
    /// </summary>
    /// <param name="text">当前文档全文。</param>
    /// <param name="needle">要查找的单词或选中文本。</param>
    /// <returns>按文档顺序排列的偏移列表。</returns>
    public static IReadOnlyList<int> FindOffsets(string text, string needle)
    {
        var offsets = new List<int>();
        if (string.IsNullOrEmpty(needle))
        {
            return offsets;
        }

        var search = 0;
        while (search <= text.Length - needle.Length)
        {
            var index = text.IndexOf(needle, search, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                break;
            }

            offsets.Add(index);
            search = index + needle.Length;
        }

        return offsets;
    }
}
