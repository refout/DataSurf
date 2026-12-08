using DataSurf.Abstractions;

namespace DataSurf.Core.Tunneling;

/// <summary>
/// 把会话与隧道绑在一起：会话关闭即回收隧道。provider 看到的永远是回环地址，
/// 不知道自己走的是隧道。
/// </summary>
public sealed class TunneledSession : IDbSession
{
    private IDbSession _inner;
    private ILocalForward _tunnel;
    private int _disposed;

    /// <summary>用内层会话与隧道组合成带隧道的会话包装。</summary>
    /// <param name="inner">实际连接数据库的内层会话。</param>
    /// <param name="tunnel">与内层会话配套的本地转发隧道。</param>
    public TunneledSession(IDbSession inner, ILocalForward tunnel)
    {
        _inner = inner;
        _tunnel = tunnel;
    }

    /// <summary>内层会话所属 provider 的静态描述。</summary>
    public ProviderDescriptor Descriptor => _inner.Descriptor;

    /// <summary>内层会话是否以只读方式打开。</summary>
    public bool ReadOnly => _inner.ReadOnly;

    /// <summary>内层会话是否处于未提交的事务中。</summary>
    public bool InTransaction => _inner.InTransaction;

    /// <summary>委托内层会话执行一条语句并返回结果集。</summary>
    /// <param name="text">待执行的语句文本。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>执行结果与受影响行数。</returns>
    public Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken) =>
        _inner.ExecuteAsync(text, cancellationToken);

    /// <summary>委托内层会话带参数执行语句，不做 SQL 字面量拼接。</summary>
    /// <param name="text">待执行的语句文本。</param>
    /// <param name="parameters">按占位符顺序对应的参数值。</param>
    /// <param name="style">参数占位符风格。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>执行结果与受影响行数。</returns>
    public Task<QueryResult> ExecuteWithParametersAsync(
        string text,
        IReadOnlyList<object?> parameters,
        SqlParameterStyle style,
        CancellationToken cancellationToken) =>
        _inner.ExecuteWithParametersAsync(text, parameters, style, cancellationToken);

    /// <summary>委托内层会话开启显式事务。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    public Task BeginAsync(CancellationToken cancellationToken) => _inner.BeginAsync(cancellationToken);

    /// <summary>委托内层会话提交当前显式事务。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    public Task CommitAsync(CancellationToken cancellationToken) => _inner.CommitAsync(cancellationToken);

    /// <summary>委托内层会话回滚当前显式事务。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    public Task RollbackAsync(CancellationToken cancellationToken) => _inner.RollbackAsync(cancellationToken);

    /// <summary>委托内层会话取执行计划。</summary>
    /// <param name="text">待分析的语句文本。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>执行计划结果表。</returns>
    public Task<QueryResult> ExplainAsync(string text, CancellationToken cancellationToken) =>
        _inner.ExplainAsync(text, cancellationToken);

    /// <summary>委托内层会话取估算计划原文，不真跑语句。</summary>
    /// <param name="text">待分析的语句文本。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>估算计划原文结果表。</returns>
    public Task<QueryResult> ExplainPlanRawAsync(string text, CancellationToken cancellationToken) =>
        _inner.ExplainPlanRawAsync(text, cancellationToken);

    /// <summary>委托内层会话取 Analyze 计划：真执行语句并返回实际行数与耗时。</summary>
    /// <param name="text">待分析的语句文本。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>Analyze 计划结果表。</returns>
    public Task<QueryResult> ExplainAnalyzeAsync(string text, CancellationToken cancellationToken) =>
        _inner.ExplainAnalyzeAsync(text, cancellationToken);

    /// <summary>委托内层会话取对象定义；无可提供的定义时返回 <see langword="null"/>。</summary>
    /// <param name="container">容器名。</param>
    /// <param name="objectName">对象名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>对象定义文本；不提供时为 <see langword="null"/>。</returns>
    public Task<string?> GetObjectDefinitionAsync(string container, string objectName, CancellationToken cancellationToken) =>
        _inner.GetObjectDefinitionAsync(container, objectName, cancellationToken);

    /// <summary>委托内层会话取表的统计采样；该数据源不提供统计时返回 <see langword="null"/>。</summary>
    /// <param name="container">容器名。</param>
    /// <param name="objectName">对象名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>表采样信息；不提供时为 <see langword="null"/>。</returns>
    public Task<TableSample?> GetSampleAsync(string container, string objectName, CancellationToken cancellationToken) =>
        _inner.GetSampleAsync(container, objectName, cancellationToken);

    /// <summary>委托内层会话列出当前数据源下的容器。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>容器信息列表。</returns>
    public Task<IReadOnlyList<ContainerInfo>> GetContainersAsync(CancellationToken cancellationToken) =>
        _inner.GetContainersAsync(cancellationToken);

    /// <summary>委托内层会话列出指定容器下的对象。</summary>
    /// <param name="container">容器名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>对象信息列表。</returns>
    public Task<IReadOnlyList<DbObject>> GetObjectsAsync(string container, CancellationToken cancellationToken) =>
        _inner.GetObjectsAsync(container, cancellationToken);

    /// <summary>委托内层会话列出指定对象的列清单。</summary>
    /// <param name="container">容器名。</param>
    /// <param name="objectName">对象名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>列信息列表。</returns>
    public Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(string container, string objectName, CancellationToken cancellationToken) =>
        _inner.GetColumnsAsync(container, objectName, cancellationToken);

    /// <summary>委托内层会话列出指定对象的外键关系；无外键概念时返回空列表。</summary>
    /// <param name="container">容器名。</param>
    /// <param name="objectName">对象名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>外键信息列表。</returns>
    public Task<IReadOnlyList<ForeignKeyInfo>> GetForeignKeysAsync(string container, string objectName, CancellationToken cancellationToken) =>
        _inner.GetForeignKeysAsync(container, objectName, cancellationToken);

    /// <summary>委托内层会话列出指定对象的索引与键；无索引概念时返回空列表。</summary>
    /// <param name="container">容器名。</param>
    /// <param name="objectName">对象名。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>索引信息列表。</returns>
    public Task<IReadOnlyList<IndexInfo>> GetIndexesAsync(string container, string objectName, CancellationToken cancellationToken) =>
        _inner.GetIndexesAsync(container, objectName, cancellationToken);

    /// <summary>委托内层会话探活，确认连接仍然可用。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    public Task PingAsync(CancellationToken cancellationToken) => _inner.PingAsync(cancellationToken);

    /// <summary>隧道绑定的回环端口。</summary>
    public int LocalPort => _tunnel.LocalPort;

    /// <summary>把新隧道里的内层会话接管过来，旧连接就地释放；持有本对象的数据页不必换引用。</summary>
    /// <param name="fresh">携带新内层会话与隧道的会话包装。</param>
    public async Task ReattachAsync(TunneledSession fresh)
    {
        var (inner, tunnel) = fresh.Release();
        var oldInner = _inner;
        var oldTunnel = _tunnel;
        _inner = inner;
        _tunnel = tunnel;

        try
        {
            await oldInner.DisposeAsync();
        }
        catch
        {
            // 旧连接已断，关闭失败不影响接管
        }
        finally
        {
            try
            {
                oldTunnel.Dispose();
            }
            catch
            {
                // 旧隧道同样已断
            }
        }
    }

    /// <summary>交出内层会话与隧道且不再负责释放，供重连接管。</summary>
    private (IDbSession Inner, ILocalForward Tunnel) Release()
    {
        Interlocked.Exchange(ref _disposed, 1);
        return (_inner, _tunnel);
    }

    /// <summary>先关闭内层会话，再回收配套隧道；重复调用无副作用。</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        try
        {
            await _inner.DisposeAsync();
        }
        finally
        {
            _tunnel.Dispose();
        }
    }
}


