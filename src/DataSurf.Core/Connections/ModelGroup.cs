namespace DataSurf.Core.Connections;

/// <summary>模型分组里的一个对象引用：表 / 视图等，携带所属容器与对象名。</summary>
public sealed record ModelObject(string Kind, string Container, string Name);

/// <summary>
/// 由当前选中的表 / 视图集合建成的逻辑数据源（模型分组）。
/// 落工作区配置（model-groups.json），重载后可见；不直接持有数据库凭据。
/// </summary>
public sealed record ModelGroup(
    string Id,
    string Name,
    string SourceConnection,
    string Container,
    IReadOnlyList<ModelObject> Objects,
    DateTimeOffset CreatedAt);
