namespace DataSurf.Core.Results.GridParity;

/// <summary>
/// 筛选 / 排序条件的会话内历史：环形缓冲，按设置容量截断，新条目排在最前。
/// 条目存的是完整条件串（列名 + 运算符 + 值，如 <c>amount &gt; 10</c>），
/// 不拆字段、不只存列名；历史只留在内存，不写偏好文件，也不设计落盘格式。
/// 依据：DataGrip 文档只规定 Alt+↓ 入口与容量（默认 10），未要求跨会话保留。
/// 去重口径对齐 DataGrip「最近使用优先、不重复」：同一条件再次提交时移到最前，
/// 不产生第二条；忽略大小写比较，避免 <c>Amount &gt; 10</c> 与 <c>amount &gt; 10</c> 重复入列。
/// </summary>
public sealed class FilterHistory
{
    private readonly List<string> _entries = new();

    /// <summary>历史条目，最新在前；每条都是完整条件串。</summary>
    public IReadOnlyList<string> Entries => _entries;

    /// <summary>
    /// 录入一条完整条件串；空串不入列；与既有条目忽略大小写重复时去重后置顶；超出容量截掉最旧条目。
    /// </summary>
    /// <param name="entry">提交时输入框里的完整条件串（含运算符与值）。</param>
    /// <param name="capacity">设置项「筛选历史大小」（默认 10，范围 1–100）。</param>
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

/// <summary>会话内历史分桶：ORDER BY、WHERE 与结构树本地过滤框各自一份；进程生命周期内共享，不落盘。</summary>
public static class FilterHistoryStore
{
    /// <summary>结果集筛选表达式历史条数上限：去重后只保留最近 20 条。</summary>
    public const int FilterExpressionHistoryLimit = 20;

    private static readonly FilterHistory OrderByBucket = new();
    private static readonly FilterHistory WhereBucket = new();
    private static readonly FilterHistory TreeFilterBucket = new();
    private static readonly FilterHistory FilterExpressionBucket = new();

    /// <summary>ORDER BY 字段历史。</summary>
    public static FilterHistory OrderBy => OrderByBucket;

    /// <summary>WHERE / 筛选字段历史。</summary>
    public static FilterHistory Where => WhereBucket;

    /// <summary>结构树本地过滤框历史。</summary>
    public static FilterHistory TreeFilter => TreeFilterBucket;

    /// <summary>结果集筛选表达式历史：全局筛选框与条件对话框共享同一份，会话内存、不落盘。</summary>
    public static FilterHistory FilterExpression => FilterExpressionBucket;
}
