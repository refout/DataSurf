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

    /// <summary>
    /// 带参数的执行。默认不支持，关系型 provider 各自绑定驱动参数；
    /// 界面与智能体的“改单元格”都走这里，不做 SQL 字面量拼接。
    /// </summary>
    Task<QueryResult> ExecuteWithParametersAsync(
        string text,
        IReadOnlyList<object?> parameters,
        SqlParameterStyle style,
        CancellationToken cancellationToken) =>
        throw new ProviderException(ProviderErrorKind.Unknown, "该 provider 不支持参数化执行");

    Task<IReadOnlyList<ContainerInfo>> GetContainersAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<DbObject>> GetObjectsAsync(string container, CancellationToken cancellationToken);

    Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(string container, string objectName, CancellationToken cancellationToken);

    Task PingAsync(CancellationToken cancellationToken);
}

/// <summary>参数占位符风格：Named 用 @p1，Positional 用 $1。</summary>
public enum SqlParameterStyle
{
    Named,
    Positional
}

/// <summary>provider 的创建入口。可执行项目的组合根是唯一注册点。</summary>
public interface IProviderFactory
{
    ProviderDescriptor Descriptor { get; }

    Task<IDbSession> OpenAsync(ConnectionProfile profile, CancellationToken cancellationToken);
}
