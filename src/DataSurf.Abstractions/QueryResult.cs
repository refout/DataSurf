namespace DataSurf.Abstractions;

/// <summary>结果集的一列。类型名保留数据库原文，不在这一层做归一。</summary>
public sealed record ColumnInfo(
    string Name,
    string TypeName,
    bool Nullable,
    int Ordinal,
    bool IsPrimaryKey = false,
    bool IsIdentity = false,
    string? Comment = null,
    string? DefaultValue = null);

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
