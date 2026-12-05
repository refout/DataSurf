namespace DataSurf.Abstractions;

/// <summary>
/// 一个连接上的会话。所有 provider 必须实现同一组语义：
/// 执行文本、读取结构、探活、关闭；能力位决定哪些方法有意义。
/// </summary>
public interface IDbSession : IAsyncDisposable
{
    ProviderDescriptor Descriptor { get; }

    /// <summary>本会话的方言；默认按 provider id 选，特殊 provider 可覆盖。</summary>
    ISqlDialect Dialect => SqlDialects.For(Descriptor.Id);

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

    /// <summary>外键关系；没有外键概念的 provider 返回空列表。</summary>
    Task<IReadOnlyList<ForeignKeyInfo>> GetForeignKeysAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ForeignKeyInfo>>(Array.Empty<ForeignKeyInfo>());

    /// <summary>索引与键；没有索引概念的 provider 返回空列表。</summary>
    Task<IReadOnlyList<IndexInfo>> GetIndexesAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<IndexInfo>>(Array.Empty<IndexInfo>());

    Task PingAsync(CancellationToken cancellationToken);

    /// <summary>当前会话是否在一个未提交的事务里。</summary>
    bool InTransaction => false;

    /// <summary>开启显式事务。不支持事务的 provider 抛 NotSupported 语义的错误。</summary>
    Task BeginAsync(CancellationToken cancellationToken) =>
        throw new ProviderException(ProviderErrorKind.Unknown, "该 provider 不支持显式事务");

    Task CommitAsync(CancellationToken cancellationToken) =>
        throw new ProviderException(ProviderErrorKind.Unknown, "该 provider 不支持显式事务");

    Task RollbackAsync(CancellationToken cancellationToken) =>
        throw new ProviderException(ProviderErrorKind.Unknown, "该 provider 不支持显式事务");

    /// <summary>取执行计划。方言差异由 provider 决定，调用方只拿结果表。</summary>
    Task<QueryResult> ExplainAsync(string text, CancellationToken cancellationToken) =>
        throw new ProviderException(ProviderErrorKind.Unknown, "该 provider 不支持执行计划");

    /// <summary>取对象定义。视图取服务器原文，表由结构元数据生成摘要。</summary>
    Task<string?> GetObjectDefinitionAsync(string container, string objectName, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(null);

    /// <summary>
    /// 取表的统计采样。只有声明 SampleValues 的 provider 才有结果；
    /// 默认返回 null，调用方据此说明“该数据源不提供统计”。
    /// </summary>
    Task<TableSample?> GetSampleAsync(string container, string objectName, CancellationToken cancellationToken) =>
        Task.FromResult<TableSample?>(null);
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
