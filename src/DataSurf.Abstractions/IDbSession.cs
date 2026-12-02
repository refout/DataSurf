namespace DataSurf.Abstractions;

/// <summary>
/// 一个连接上的会话。所有 provider 必须实现同一组语义：
/// 执行文本、读取结构、探活、关闭；能力位决定哪些方法有意义。
/// </summary>
public interface IDbSession : IAsyncDisposable
{
    ProviderDescriptor Descriptor { get; }

    bool ReadOnly { get; }

    Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken);

    Task<IReadOnlyList<ContainerInfo>> GetContainersAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<DbObject>> GetObjectsAsync(string container, CancellationToken cancellationToken);

    Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(string container, string objectName, CancellationToken cancellationToken);

    Task PingAsync(CancellationToken cancellationToken);
}

/// <summary>provider 的创建入口。可执行项目的组合根是唯一注册点。</summary>
public interface IProviderFactory
{
    ProviderDescriptor Descriptor { get; }

    Task<IDbSession> OpenAsync(ConnectionProfile profile, CancellationToken cancellationToken);
}
