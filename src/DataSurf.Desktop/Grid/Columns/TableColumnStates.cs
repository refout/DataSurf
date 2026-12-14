using DataSurf.Core.Results.GridParity;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Grid.Columns;
/// <summary>一张表数据页的列布局：隐藏哪些、顺序如何、首列是否固定。按连接+表名记住。</summary>
internal sealed record ColumnLayout(HashSet<string> Hidden, List<string> Order, bool FreezeFirst);

/// <summary>
/// 列布局存储。内存里保留有界 LRU（容量上限 <see cref="Capacity"/>，超容量淘汰最久未访问的记录），
/// 绑定 <see cref="UiSettings"/> 后同时读写 ui.json，跨重启仍在；落盘编码见 <see cref="ColumnLayoutCodec"/>。
/// DataGrip 对表编辑器按 <c>TableFileEditorState$Column</c> 的 enabled / position 持久化，本类对齐这两项加首列固定。
/// </summary>
internal static class TableColumnStates
{
    private const int Capacity = 256;

    private static readonly Dictionary<string, ColumnLayout> Layouts = new(StringComparer.OrdinalIgnoreCase);
    private static readonly LinkedList<string> AccessOrder = new();
    private static readonly object SyncRoot = new();
    private static UiSettings? _settings;

    /// <summary>接入偏好文件；应用启动时调用一次，之后读写都带落盘。</summary>
    public static void Bind(UiSettings settings)
    {
        lock (SyncRoot)
        {
            _settings = settings;
        }
    }

    /// <summary>取某张表的列布局；内存没有时回落到 ui.json，仍是默认布局则返回空布局。</summary>
    /// <param name="key">连接名加表名的布局键。</param>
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

            if (_settings is not null && _settings.TableColumnLayouts.TryGetValue(key, out var encoded))
            {
                var snapshot = ColumnLayoutCodec.Decode(encoded);
                var restored = new ColumnLayout(
                    new HashSet<string>(snapshot.Hidden, StringComparer.OrdinalIgnoreCase),
                    snapshot.Order.ToList(),
                    snapshot.FreezeFirst);
                Remember(key, restored);
                return restored;
            }

            return new ColumnLayout([], [], false);
        }
    }

    /// <summary>保存某张表的列布局；绑定过设置就一并写 ui.json。超容量时淘汰最久未访问的记录。</summary>
    /// <param name="key">连接名加表名的布局键。</param>
    /// <param name="layout">要保存的列布局。</param>
    public static void Save(string key, ColumnLayout layout)
    {
        UiSettings? settings;
        lock (SyncRoot)
        {
            Remember(key, layout);
            settings = _settings;
            settings?.TableColumnLayouts[key] = ColumnLayoutCodec.Encode(
                new ColumnLayoutSnapshot(layout.Hidden.ToArray(), layout.Order, layout.FreezeFirst));
        }

        settings?.Save();
    }

    /// <summary>清掉某张表的记录，连同偏好文件里那一行。</summary>
    public static void Forget(string key)
    {
        UiSettings? settings;
        lock (SyncRoot)
        {
            Layouts.Remove(key);
            AccessOrder.Remove(key);
            settings = _settings;
            settings?.TableColumnLayouts.Remove(key);
        }

        settings?.Save();
    }

    private static void Remember(string key, ColumnLayout layout)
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
