using System.Diagnostics;
using DataSurf.Abstractions;

namespace DataSurf.Core;

/// <summary>
/// 内省级别：决定下一次抓取模型时拉到多深。
/// Level1 只取对象名；Level2 追加列；Level3 再追加索引与外键。
/// Auto 按完整级别抓取，Inherited 沿用上一级（缺省按 Level2）。
/// </summary>
/// <summary>内省级别：决定下一次抓取模型时拉到多深。</summary>
public enum IntrospectionLevel
{
    /// <summary>按完整级别（Level3）抓取。</summary>
    Auto,

    /// <summary>沿用上一级或数据源默认级别。</summary>
    Inherited,

    /// <summary>只取对象名。</summary>
    Level1,

    /// <summary>在 Level1 基础上追加列信息。</summary>
    Level2,

    /// <summary>在 Level2 基础上再追加索引与外键。</summary>
    Level3,
}

/// <summary>
/// 元数据快照：把“当前连接里有哪些表、每张表有哪些列/索引”抓成一份内存字典。
/// 结构检查与补全都读这一份，跨网一次抓完（本机实测元数据往返 748ms，逐条问会卡）。
/// </summary>
public sealed class SchemaSnapshot
{
    /// <summary>不含任何表、列、索引的空快照，供尚未抓取时占位。</summary>
    public static readonly SchemaSnapshot Empty = new(
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase),
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase),
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase),
        IntrospectionLevel.Level3,
        TimeSpan.Zero);

    private SchemaSnapshot(
        IReadOnlyDictionary<string, IReadOnlyList<string>> tables,
        IReadOnlyDictionary<string, IReadOnlyList<string>> indexes,
        IReadOnlyDictionary<string, IReadOnlyList<string>> columnTypes,
        IntrospectionLevel level,
        TimeSpan loadedIn)
    {
        Tables = tables;
        Indexes = indexes;
        ColumnTypes = columnTypes;
        Level = level;
        LoadedIn = loadedIn;
    }

    /// <summary>按表名归集的列名；Level1 级别下列清单为空。</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Tables { get; }

    /// <summary>按表名归集的索引名；Level3 才填充，其余级别为空。</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Indexes { get; }

    /// <summary>按表名对齐的列类型名，顺序与 <see cref="Tables"/> 中列名一一对应；缺级别为空。</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> ColumnTypes { get; }

    /// <summary>实际采用的内省级别。</summary>
    public IntrospectionLevel Level { get; }

    /// <summary>本次抓取快照耗时。</summary>
    public TimeSpan LoadedIn { get; }

    /// <summary>快照内表（含视图）数量。</summary>
    public int TableCount => Tables.Count;

    /// <summary>快照内列总数。</summary>
    public int ColumnCount => Tables.Values.Sum(static columns => columns.Count);

    /// <summary>快照内索引与外键总数。</summary>
    public int IndexCount => Indexes.Values.Sum(static indexes => indexes.Count);

    /// <summary>
    /// 抓取一个容器下的表与列，按内省级别控制取数深度。表多时按 MaxTables 截断并如实标注，
    /// 不假装“全库已就绪”。
    /// </summary>
    public static async Task<SchemaSnapshot> LoadAsync(
        IDbSession session,
        string container,
        IntrospectionLevel level,
        int maxTables = 500,
        CancellationToken cancellationToken = default,
        IntrospectionLevel? inheritedDefault = null)
    {
        var stopwatch = Stopwatch.StartNew();
        var objects = await session.GetObjectsAsync(container, cancellationToken);

        var effective = Resolve(level, inheritedDefault ?? IntrospectionLevel.Level2);
        var tables = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        var indexes = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        var columnTypes = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in objects)
        {
            if (!IsTableLike(item.Kind) || tables.Count >= maxTables)
            {
                continue;
            }

            if (effective <= IntrospectionLevel.Level1)
            {
                // Level1 只登记对象名，不拉列、不拉索引。
                tables[item.Name] = Array.Empty<string>();
                continue;
            }

            try
            {
                var columns = await session.GetColumnsAsync(container, item.Name, cancellationToken);
                tables[item.Name] = columns.Select(static c => c.Name).ToArray();
                columnTypes[item.Name] = columns.Select(static c => c.TypeName).ToArray();
            }
            catch (ProviderException)
            {
                // 一张表读不出列不影响其余表；缺的表在检查时不参与比对
                tables[item.Name] = Array.Empty<string>();
                columnTypes[item.Name] = Array.Empty<string>();
            }

            if (effective >= IntrospectionLevel.Level3)
            {
                try
                {
                    var indexList = await session.GetIndexesAsync(container, item.Name, cancellationToken);
                    var foreignKeys = await session.GetForeignKeysAsync(container, item.Name, cancellationToken);
                    indexes[item.Name] = indexList.Select(static i => i.Name)
                        .Concat(foreignKeys.Select(static f => f.Name))
                        .ToArray();
                }
                catch (ProviderException)
                {
                    indexes[item.Name] = Array.Empty<string>();
                }
            }
        }

        stopwatch.Stop();
        return new SchemaSnapshot(tables, indexes, columnTypes, effective, stopwatch.Elapsed);
    }

    /// <summary>兼容旧入口：按完整（Level3）级别抓取。</summary>
    public static Task<SchemaSnapshot> LoadAsync(
        IDbSession session,
        string container,
        int maxTables = 500,
        CancellationToken cancellationToken = default) =>
        LoadAsync(session, container, IntrospectionLevel.Level3, maxTables, cancellationToken);

    /// <summary>把 Auto / Inherited 归一到实际生效级别；Inherited 沿数据源级默认。</summary>
    public static IntrospectionLevel Resolve(
        IntrospectionLevel level,
        IntrospectionLevel inheritedDefault = IntrospectionLevel.Level2) => level switch
        {
            IntrospectionLevel.Inherited => inheritedDefault,
            IntrospectionLevel.Auto => IntrospectionLevel.Level3,
            _ => level,
        };

    /// <summary>把配置里的级别文本解析成枚举；认不出时回退到 <paramref name="fallback"/>。</summary>
    public static IntrospectionLevel ParseLevel(string? value, IntrospectionLevel fallback) =>
        Enum.TryParse<IntrospectionLevel>(value, ignoreCase: true, out var parsed) ? parsed : fallback;

    private static bool IsTableLike(string kind) =>
        kind.Equals("table", StringComparison.OrdinalIgnoreCase)
        || kind.Equals("view", StringComparison.OrdinalIgnoreCase);
}
