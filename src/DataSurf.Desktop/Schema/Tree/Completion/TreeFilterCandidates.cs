using DataSurf.Editor;

namespace DataSurf.Desktop.Schema.Tree.Completion;

/// <summary>
/// 结构树本地过滤框的补全候选组装：已加载对象名在前，过滤历史紧随其后；
/// 只吃树上已经加载出来的节点与本框历史，不造死数据。
/// </summary>
internal static class TreeFilterCandidates
{
    /// <summary>按已加载对象与历史条目组装候选；同名忽略大小写去重。</summary>
    public static IReadOnlyList<CompletionItem> Build(IEnumerable<ObjectRef> objects, IReadOnlyList<string> history)
    {
        var items = new List<CompletionItem>(64);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var reference in objects)
        {
            if (seen.Add(reference.Name))
            {
                items.Add(new CompletionItem(reference.Name, reference.Kind, reference.Container, Rank: 0));
            }
        }

        foreach (var entry in history)
        {
            if (seen.Add(entry))
            {
                items.Add(new CompletionItem(entry, "history", "recent filter", Rank: 1));
            }
        }

        return items;
    }
}
