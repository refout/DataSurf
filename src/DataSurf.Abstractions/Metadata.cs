namespace DataSurf.Abstractions;

/// <summary>结构树里的一个对象。层级由 provider 声明，core 不解析语义。</summary>
public sealed record DbObject(string Schema, string Name, string Kind);

/// <summary>结构查询的容器。Redis 这类没有 schema 的 provider 用空字符串。</summary>
public sealed record ContainerInfo(string Schema, string Name);

/// <summary>一条外键关系：本表列 → 目标表列。复合外键按列拆成多条，靠 name 归组。</summary>
public sealed record ForeignKeyInfo(
    string Name,
    string Column,
    string RefContainer,
    string RefTable,
    string RefColumn);

/// <summary>表上的一个索引。主键索引也列出来，界面上标一下就够。</summary>
public sealed record IndexInfo(
    string Name,
    IReadOnlyList<string> Columns,
    bool IsUnique,
    bool IsPrimary);

/// <summary>
/// 一张表的统计采样：行数估算、每列基数与少量取值。
/// 全部来自数据库已有统计信息，不额外扫表；标注采集时间，不声称精确。
/// </summary>
public sealed record TableSample(
    string Container,
    string Table,
    double? RowEstimate,
    DateTimeOffset CollectedAt,
    bool FromStatistics,
    IReadOnlyList<ColumnSample> Columns);

/// <summary>一列的统计与样例。取值为脱敏后的文本，凭据类列为空。</summary>
public sealed record ColumnSample(
    string Name,
    string DataType,
    double? NullFraction,
    double? DistinctEstimate,
    string? RangeLow,
    string? RangeHigh,
    IReadOnlyList<string> TopValues);

