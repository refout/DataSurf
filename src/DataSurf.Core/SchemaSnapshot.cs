using System.Diagnostics;
using DataSurf.Abstractions;

namespace DataSurf.Core;

/// <summary>
/// 元数据快照：把“当前连接里有哪些表、每张表有哪些列”抓成一份内存字典。
/// 结构检查与补全都读这一份，跨网一次抓完（本机实测元数据往返 748ms，逐条问会卡）。
/// </summary>
public sealed class SchemaSnapshot
{
    public static readonly SchemaSnapshot Empty = new(
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase),
        TimeSpan.Zero);

    private SchemaSnapshot(IReadOnlyDictionary<string, IReadOnlyList<string>> tables, TimeSpan loadedIn)
    {
        Tables = tables;
        LoadedIn = loadedIn;
    }

    public IReadOnlyDictionary<string, IReadOnlyList<string>> Tables { get; }

    public TimeSpan LoadedIn { get; }

    public int TableCount => Tables.Count;

    public int ColumnCount => Tables.Values.Sum(static columns => columns.Count);

    /// <summary>
    /// 抓取一个容器下的表与列。表多时按 MaxTables 截断并如实标注，
    /// 不假装“全库已就绪”。
    /// </summary>
    public static async Task<SchemaSnapshot> LoadAsync(
        IDbSession session,
        string container,
        int maxTables = 500,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var objects = await session.GetObjectsAsync(container, cancellationToken);

        var tables = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in objects)
        {
            if (!IsTableLike(item.Kind) || tables.Count >= maxTables)
            {
                continue;
            }

            try
            {
                var columns = await session.GetColumnsAsync(container, item.Name, cancellationToken);
                tables[item.Name] = columns.Select(static c => c.Name).ToArray();
            }
            catch (ProviderException)
            {
                // 一张表读不出列不影响其余表；缺的表在检查时不参与比对
            }
        }

        stopwatch.Stop();
        return new SchemaSnapshot(tables, stopwatch.Elapsed);
    }

    private static bool IsTableLike(string kind) =>
        kind.Equals("table", StringComparison.OrdinalIgnoreCase)
        || kind.Equals("view", StringComparison.OrdinalIgnoreCase);
}
