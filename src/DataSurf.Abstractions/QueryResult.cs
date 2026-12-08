namespace DataSurf.Abstractions;

/// <summary>
/// 生成/计算列的存储口径。目录读不到该信息时留 <c>null</c>，
/// 不允许把「未知」压成某个已知取值。
/// </summary>
public enum GeneratedColumnKind
{
    /// <summary>生成值随行物理存储：SQL Server computed 列、MySQL STORED GENERATED、SQLite hidden=3、PostgreSQL attgenerated='s'。</summary>
    Stored,

    /// <summary>读取时按表达式计算、不落盘：MySQL VIRTUAL GENERATED、SQLite hidden=2。</summary>
    Virtual,
}

/// <summary>结果集的一列。类型名保留数据库原文，不在这一层做归一。</summary>
/// <param name="Name">列名（数据库原文）。</param>
/// <param name="TypeName">类型名（数据库原文）。</param>
/// <param name="Nullable">列是否可空。</param>
/// <param name="Ordinal">列在结果集中的序号，从 0 开始。</param>
/// <param name="IsPrimaryKey">是否属于主键。</param>
/// <param name="IsIdentity">是否为标识/行版本等服务器自维护列。</param>
/// <param name="Comment">列注释；目录未提供时为 null。</param>
/// <param name="DefaultValue">列默认值原文；没有时为 null。</param>
/// <param name="IsGenerated">是否为生成/计算列：<c>true</c> 确定是，<c>false</c> 确定不是，<c>null</c> 表示目录未提供该信息（未知），不允许把未知压成 false。</param>
/// <param name="GeneratedKind">生成列的存储口径；<paramref name="IsGenerated"/> 为 null 时同步为 null。</param>
public sealed record ColumnInfo(
    string Name,
    string TypeName,
    bool Nullable,
    int Ordinal,
    bool IsPrimaryKey = false,
    bool IsIdentity = false,
    string? Comment = null,
    string? DefaultValue = null,
    bool? IsGenerated = null,
    GeneratedColumnKind? GeneratedKind = null);

/// <summary>
/// 一次执行的结果。行用 object 数组承载原始值，由界面层决定如何呈现，
/// 契约层不做格式化，避免各 provider 的显示口径漂移。
/// </summary>
public sealed record QueryResult(
    IReadOnlyList<ColumnInfo> Columns,
    IReadOnlyList<object?[]> Rows,
    int AffectedRows,
    TimeSpan Elapsed,
    string? Message,
    bool Truncated = false)
{
    /// <summary>构造一条不含结果集的空结果。</summary>
    /// <param name="elapsed">执行耗时。</param>
    /// <param name="message">可选的服务端消息。</param>
    /// <returns>空结果实例。</returns>
    public static QueryResult Empty(TimeSpan elapsed, string? message = null) =>
        new(Array.Empty<ColumnInfo>(), Array.Empty<object?[]>(), 0, elapsed, message);

    /// <summary>构造一条只携带受影响行数的结果。</summary>
    /// <param name="rows">受影响行数。</param>
    /// <param name="elapsed">执行耗时。</param>
    /// <param name="message">可选的服务端消息。</param>
    /// <returns>受影响行数结果实例。</returns>
    public static QueryResult Affected(int rows, TimeSpan elapsed, string? message = null) =>
        new(Array.Empty<ColumnInfo>(), Array.Empty<object?[]>(), rows, elapsed, message);
}
