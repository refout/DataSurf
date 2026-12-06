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

    public TunneledSession(IDbSession inner, ILocalForward tunnel)
    {
        _inner = inner;
        _tunnel = tunnel;
    }

    public ProviderDescriptor Descriptor => _inner.Descriptor;

    public bool ReadOnly => _inner.ReadOnly;

    public bool InTransaction => _inner.InTransaction;

    public Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken) =>
        _inner.ExecuteAsync(text, cancellationToken);

    public Task<QueryResult> ExecuteWithParametersAsync(
        string text,
        IReadOnlyList<object?> parameters,
        SqlParameterStyle style,
        CancellationToken cancellationToken) =>
        _inner.ExecuteWithParametersAsync(text, parameters, style, cancellationToken);

    public Task BeginAsync(CancellationToken cancellationToken) => _inner.BeginAsync(cancellationToken);

    public Task CommitAsync(CancellationToken cancellationToken) => _inner.CommitAsync(cancellationToken);

    public Task RollbackAsync(CancellationToken cancellationToken) => _inner.RollbackAsync(cancellationToken);

    public Task<QueryResult> ExplainAsync(string text, CancellationToken cancellationToken) =>
        _inner.ExplainAsync(text, cancellationToken);

    public Task<QueryResult> ExplainPlanRawAsync(string text, CancellationToken cancellationToken) =>
        _inner.ExplainPlanRawAsync(text, cancellationToken);

    public Task<QueryResult> ExplainAnalyzeAsync(string text, CancellationToken cancellationToken) =>
        _inner.ExplainAnalyzeAsync(text, cancellationToken);

    public Task<string?> GetObjectDefinitionAsync(string container, string objectName, CancellationToken cancellationToken) =>
        _inner.GetObjectDefinitionAsync(container, objectName, cancellationToken);

    public Task<TableSample?> GetSampleAsync(string container, string objectName, CancellationToken cancellationToken) =>
        _inner.GetSampleAsync(container, objectName, cancellationToken);

    public Task<IReadOnlyList<ContainerInfo>> GetContainersAsync(CancellationToken cancellationToken) =>
        _inner.GetContainersAsync(cancellationToken);

    public Task<IReadOnlyList<DbObject>> GetObjectsAsync(string container, CancellationToken cancellationToken) =>
        _inner.GetObjectsAsync(container, cancellationToken);

    public Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(string container, string objectName, CancellationToken cancellationToken) =>
        _inner.GetColumnsAsync(container, objectName, cancellationToken);

    public Task<IReadOnlyList<ForeignKeyInfo>> GetForeignKeysAsync(string container, string objectName, CancellationToken cancellationToken) =>
        _inner.GetForeignKeysAsync(container, objectName, cancellationToken);

    public Task<IReadOnlyList<IndexInfo>> GetIndexesAsync(string container, string objectName, CancellationToken cancellationToken) =>
        _inner.GetIndexesAsync(container, objectName, cancellationToken);

    public Task PingAsync(CancellationToken cancellationToken) => _inner.PingAsync(cancellationToken);

    public int LocalPort => _tunnel.LocalPort;

    /// <summary>把新隧道里的内层会话接管过来，旧连接就地释放；持有本对象的数据页不必换引用。</summary>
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


