namespace DataSurf.Desktop.Grid;
/// <summary>一张表数据页的列布局：隐藏哪些、顺序如何、首列是否固定。按连接+表名记住。</summary>
internal sealed record ColumnLayout(HashSet<string> Hidden, List<string> Order, bool FreezeFirst);

/// <summary>列布局的进程内存储。关掉页签再打开同一张表时还原，不写进配置文件。</summary>
internal static class TableColumnStates
{
    private static readonly Dictionary<string, ColumnLayout> Layouts = new(StringComparer.OrdinalIgnoreCase);

    public static ColumnLayout Get(string key) =>
        Layouts.TryGetValue(key, out var layout) ? layout : new ColumnLayout([], [], false);

    public static void Save(string key, ColumnLayout layout) => Layouts[key] = layout;
}
