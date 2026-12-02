namespace DataSurf.Abstractions;

/// <summary>结构树里的一个对象。层级由 provider 声明，core 不解析语义。</summary>
public sealed record DbObject(string Schema, string Name, string Kind);

/// <summary>结构查询的容器。Redis 这类没有 schema 的 provider 用空字符串。</summary>
public sealed record ContainerInfo(string Schema, string Name);
