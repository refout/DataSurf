namespace DataSurf.Desktop.Grid.Columns;
/// <summary>一张表数据页的列布局：隐藏哪些、顺序如何、首列是否固定。按连接+表名记住。</summary>
internal sealed record ColumnLayout(HashSet<string> Hidden, List<string> Order, bool FreezeFirst);

/// <summary>列布局的进程内存储。关掉页签再打开同一张表时还原，不写进配置文件。</summary>
internal static class TableColumnStates
{
    private static readonly Dictionary<string, ColumnLayout> Layouts = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>取某张表的列布局；没有记录时返回默认布局。</summary>
    /// <param name="key">连接加表名的布局键。</param>
    /// <returns>对应的列布局。</returns>
    public static ColumnLayout Get(string key) =>
        Layouts.TryGetValue(key, out var layout) ? layout : new ColumnLayout([], [], false);

    /// <summary>保存某张表的列布局。</summary>
    /// <param name="key">连接加表名的布局键。</param>
    /// <param name="layout">要保存的列布局。</param>
    public static void Save(string key, ColumnLayout layout) => Layouts[key] = layout;
}
