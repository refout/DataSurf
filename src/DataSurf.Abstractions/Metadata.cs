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
