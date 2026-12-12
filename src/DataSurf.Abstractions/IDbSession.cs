namespace DataSurf.Abstractions;

/// <summary>
/// 一个连接上的会话。所有 provider 必须实现同一组语义：
/// 执行文本、读取结构、探活、关闭；能力位决定哪些方法有意义。
/// </summary>
public interface IDbSession : IAsyncDisposable
{
    /// <summary>本会话所属 provider 的静态描述。</summary>
    ProviderDescriptor Descriptor { get; }

    /// <summary>本会话的方言；默认按 provider id 选，特殊 provider 可覆盖。</summary>
    ISqlDialect Dialect => SqlDialects.For(Descriptor.Id);

    /// <summary>本会话是否以只读方式打开。</summary>
    bool ReadOnly { get; }

    /// <summary>会话当前所在的库/schema；关系型驱动从连接取当前数据库，其余 provider 返回 null。</summary>
    string? CurrentContainer => null;

    /// <summary>执行一条语句并返回结果集。</summary>
    /// <param name="text">待执行的语句文本。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>执行结果与受影响行数。</returns>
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

    /// <summary>列出当前数据源下的容器（schema、命名空间等）。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>容器信息列表。</returns>
    Task<IReadOnlyList<ContainerInfo>> GetContainersAsync(CancellationToken cancellationToken);

    /// <summary>列出指定容器下的对象（表、视图、例程等）。</summary>
    /// <param name="container">容器名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>对象信息列表。</returns>
    Task<IReadOnlyList<DbObject>> GetObjectsAsync(string container, CancellationToken cancellationToken);

    /// <summary>列出指定对象的列清单。</summary>
    /// <param name="container">容器名。</param>
    /// <param name="objectName">对象名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>列信息列表。</returns>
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

    /// <summary>
    /// 按容器一次性批量取全部表/视图的列，按表名归集；支持批量的 provider 覆盖为单条目录查询。
    /// 默认实现按对象逐条回退，行为与逐条调用一致，只是往返更多。
    /// </summary>
    async Task<IReadOnlyDictionary<string, IReadOnlyList<ColumnInfo>>> GetColumnsByContainerAsync(
        string container,
        CancellationToken cancellationToken)
    {
        var objects = await GetObjectsAsync(container, cancellationToken);
        var map = new Dictionary<string, IReadOnlyList<ColumnInfo>>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in objects)
        {
            if (!IsTableLike(item.Kind))
            {
                continue;
            }

            map[item.Name] = await GetColumnsAsync(container, item.Name, cancellationToken);
        }

        return map;
    }

    /// <summary>
    /// 按容器一次性批量取全部表/视图的索引，按表名归集；默认实现逐条回退。
    /// </summary>
    async Task<IReadOnlyDictionary<string, IReadOnlyList<IndexInfo>>> GetIndexesByContainerAsync(
        string container,
        CancellationToken cancellationToken)
    {
        var objects = await GetObjectsAsync(container, cancellationToken);
        var map = new Dictionary<string, IReadOnlyList<IndexInfo>>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in objects)
        {
            if (!IsTableLike(item.Kind))
            {
                continue;
            }

            map[item.Name] = await GetIndexesAsync(container, item.Name, cancellationToken);
        }

        return map;
    }

    /// <summary>
    /// 按容器一次性批量取全部表/视图的外键，按表名归集；默认实现逐条回退。
    /// </summary>
    async Task<IReadOnlyDictionary<string, IReadOnlyList<ForeignKeyInfo>>> GetForeignKeysByContainerAsync(
        string container,
        CancellationToken cancellationToken)
    {
        var objects = await GetObjectsAsync(container, cancellationToken);
        var map = new Dictionary<string, IReadOnlyList<ForeignKeyInfo>>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in objects)
        {
            if (!IsTableLike(item.Kind))
            {
                continue;
            }

            map[item.Name] = await GetForeignKeysAsync(container, item.Name, cancellationToken);
        }

        return map;
    }

    private static bool IsTableLike(string kind) =>
        kind.Equals("table", StringComparison.OrdinalIgnoreCase)
        || kind.Equals("view", StringComparison.OrdinalIgnoreCase);

    /// <summary>探活：确认连接仍然可用。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    Task PingAsync(CancellationToken cancellationToken);

    /// <summary>当前会话是否在一个未提交的事务里。</summary>
    bool InTransaction => false;

    /// <summary>开启显式事务。不支持事务的 provider 抛 NotSupported 语义的错误。</summary>
    Task BeginAsync(CancellationToken cancellationToken) =>
        throw new ProviderException(ProviderErrorKind.Unknown, "该 provider 不支持显式事务");

    /// <summary>提交当前显式事务。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    Task CommitAsync(CancellationToken cancellationToken) =>
        throw new ProviderException(ProviderErrorKind.Unknown, "该 provider 不支持显式事务");

    /// <summary>回滚当前显式事务。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    Task RollbackAsync(CancellationToken cancellationToken) =>
        throw new ProviderException(ProviderErrorKind.Unknown, "该 provider 不支持显式事务");

    /// <summary>取执行计划。方言差异由 provider 决定，调用方只拿结果表。</summary>
    Task<QueryResult> ExplainAsync(string text, CancellationToken cancellationToken) =>
        throw new ProviderException(ProviderErrorKind.Unknown, "该 provider 不支持执行计划");

    /// <summary>取估算计划原文（文本 / 传统格式，不真跑语句）；默认退回通用 ExplainAsync。</summary>
    Task<QueryResult> ExplainPlanRawAsync(string text, CancellationToken cancellationToken) =>
        ExplainAsync(text, cancellationToken);

    /// <summary>取 Analyze 计划：真执行语句并返回实际行数 / 耗时；不支持时抛 NotSupported 语义。</summary>
    Task<QueryResult> ExplainAnalyzeAsync(string text, CancellationToken cancellationToken) =>
        throw new ProviderException(ProviderErrorKind.Unknown, "该 provider 不提供 Analyze 计划");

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
    /// <summary>命名占位符，形如 @p1。</summary>
    Named,

    /// <summary>位置占位符，形如 $1。</summary>
    Positional
}

/// <summary>provider 的创建入口。可执行项目的组合根是唯一注册点。</summary>
public interface IProviderFactory
{
    /// <summary>本工厂对应的 provider 静态描述。</summary>
    ProviderDescriptor Descriptor { get; }

    /// <summary>按连接定义打开一个新会话。</summary>
    /// <param name="profile">连接定义与选项。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>打开后的会话。</returns>
    Task<IDbSession> OpenAsync(ConnectionProfile profile, CancellationToken cancellationToken);
}
