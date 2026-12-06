namespace DataSurf.Desktop.Grid.Columns;
/// <summary>一张表数据页的列布局：隐藏哪些、顺序如何、首列是否固定。按连接+表名记住。</summary>
internal sealed record ColumnLayout(HashSet<string> Hidden, List<string> Order, bool FreezeFirst);

/// <summary>
/// 列布局的进程内存储。关掉页签再打开同一张表时还原，不写进配置文件。
/// 有界 LRU：容量上限 <see cref="Capacity"/>，超容量淘汰最久未访问的记录，避免长会话无限追加。
/// </summary>
internal static class TableColumnStates
{
    private const int Capacity = 256;

    private static readonly Dictionary<string, ColumnLayout> Layouts = new(StringComparer.OrdinalIgnoreCase);
    private static readonly LinkedList<string> AccessOrder = new();
    private static readonly object SyncRoot = new();

    /// <summary>取某张表的列布局；没有记录时返回默认布局。</summary>
    /// <param name="key">连接加表名的布局键。</param>
    /// <returns>对应的列布局。</returns>
    public static ColumnLayout Get(string key)
    {
        lock (SyncRoot)
        {
            if (Layouts.TryGetValue(key, out var layout))
            {
                AccessOrder.Remove(key);
                AccessOrder.AddLast(key);
                return layout;
            }

            return new ColumnLayout([], [], false);
        }
    }

    /// <summary>保存某张表的列布局；超容量时淘汰最久未访问的记录。</summary>
    /// <param name="key">连接加表名的布局键。</param>
    /// <param name="layout">要保存的列布局。</param>
    public static void Save(string key, ColumnLayout layout)
    {
        lock (SyncRoot)
        {
            if (Layouts.ContainsKey(key))
            {
                AccessOrder.Remove(key);
            }

            Layouts[key] = layout;
            AccessOrder.AddLast(key);

            while (Layouts.Count > Capacity && AccessOrder.First is { } oldestNode)
            {
                var oldest = oldestNode.Value;
                Layouts.Remove(oldest);
                AccessOrder.RemoveFirst();
            }
        }
    }
}
