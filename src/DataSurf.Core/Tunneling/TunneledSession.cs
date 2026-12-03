using DataSurf.Abstractions;

namespace DataSurf.Core.Tunneling;

/// <summary>
/// 把会话与隧道绑在一起：会话关闭即回收隧道。provider 看到的永远是回环地址，
/// 不知道自己走的是隧道。
/// </summary>
public sealed class TunneledSession : IDbSession
{
    private readonly IDbSession _inner;
    private readonly ILocalForward _tunnel;
    private int _disposed;

    public TunneledSession(IDbSession inner, ILocalForward tunnel)
    {
        _inner = inner;
        _tunnel = tunnel;
    }

    public ProviderDescriptor Descriptor => _inner.Descriptor;

    public bool ReadOnly => _inner.ReadOnly;

    public Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken) =>
        _inner.ExecuteAsync(text, cancellationToken);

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


