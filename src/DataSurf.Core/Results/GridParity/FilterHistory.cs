namespace DataSurf.Core.Results.GridParity;

/// <summary>
/// 筛选 / 排序字段的会话内历史：环形缓冲，按设置容量截断，新条目排在最前。
/// 依据：DataGrip 文档只规定 Alt+↓ 入口与容量（默认 10），未要求跨会话保留；
/// 因此历史只留在内存，不写偏好文件，也不设计落盘格式。
/// </summary>
public sealed class FilterHistory
{
    private readonly List<string> _entries = new();

    /// <summary>历史条目，最新在前。</summary>
    public IReadOnlyList<string> Entries => _entries;

    /// <summary>
    /// 录入一条；空串不入列；与既有条目忽略大小写重复时去重后置顶；超出容量截掉最旧条目。
    /// </summary>
    /// <param name="entry">字段当前文本。</param>
    /// <param name="capacity">设置项「筛选历史大小」。</param>
    public void Add(string entry, int capacity)
    {
        var text = (entry ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return;
        }

        var limit = Math.Max(1, capacity);
        _entries.RemoveAll(item => item.Equals(text, StringComparison.OrdinalIgnoreCase));
        _entries.Insert(0, text);
        while (_entries.Count > limit)
        {
            _entries.RemoveAt(_entries.Count - 1);
        }
    }

    /// <summary>清空本字段历史。</summary>
    public void Clear() => _entries.Clear();
}

/// <summary>会话内历史分桶：ORDER BY 与 WHERE 各自一份；进程生命周期内共享，不落盘。</summary>
public static class FilterHistoryStore
{
    private static readonly FilterHistory OrderByBucket = new();
    private static readonly FilterHistory WhereBucket = new();

    /// <summary>ORDER BY 字段历史。</summary>
    public static FilterHistory OrderBy => OrderByBucket;

    /// <summary>WHERE / 筛选字段历史。</summary>
    public static FilterHistory Where => WhereBucket;
}
