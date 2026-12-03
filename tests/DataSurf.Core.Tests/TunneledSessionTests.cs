using DataSurf.Abstractions;
using DataSurf.Core.Tunneling;

namespace DataSurf.Core.Tests;

/// <summary>隧道会话要如实转发事务态，并在重连时把新连接接管过来。</summary>
public sealed class TunneledSessionTests
{
    [Fact]
    public void InTransaction_ForwardsInnerState()
    {
        var inner = new FakeSession { InTransaction = true };
        var session = new TunneledSession(inner, new FakeTunnel(40001));

        Assert.True(session.InTransaction);

        inner.InTransaction = false;
        Assert.False(session.InTransaction);
    }

    [Fact]
    public async Task TransactionAndPlan_ForwardToInnerSession()
    {
        var inner = new FakeSession();
        var session = new TunneledSession(inner, new FakeTunnel(40001));

        await session.BeginAsync(CancellationToken.None);
        await session.ExplainAsync("select 1", CancellationToken.None);

        Assert.Equal(1, inner.BeginCalls);
        Assert.Equal(1, inner.ExplainCalls);
    }

    [Fact]
    public async Task ReattachAsync_TakesNewInnerAndDisposesOldPair()
    {
        var oldInner = new FakeSession();
        var oldTunnel = new FakeTunnel(40001);
        var session = new TunneledSession(oldInner, oldTunnel);

        var newInner = new FakeSession { InTransaction = true };
        var newTunnel = new FakeTunnel(40002);
        var fresh = new TunneledSession(newInner, newTunnel);

        await session.ReattachAsync(fresh);

        Assert.True(session.InTransaction);
        Assert.Equal(40002, session.LocalPort);
        Assert.True(oldInner.Disposed);
        Assert.True(oldTunnel.Disposed);

        // 交出方不再释放已转移的对象
        await fresh.DisposeAsync();
        Assert.False(newInner.Disposed);
        Assert.False(newTunnel.Disposed);

        await session.DisposeAsync();
        Assert.True(newInner.Disposed);
        Assert.True(newTunnel.Disposed);
    }

    private sealed class FakeTunnel : ILocalForward
    {
        public FakeTunnel(int port) => LocalPort = port;

        public int LocalPort { get; }

        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }

    private sealed class FakeSession : IDbSession
    {
        public bool Disposed { get; private set; }

        public bool InTransaction { get; set; }

        public int BeginCalls { get; private set; }

        public int ExplainCalls { get; private set; }

        public Task BeginAsync(CancellationToken cancellationToken)
        {
            BeginCalls++;
            InTransaction = true;
            return Task.CompletedTask;
        }

        public Task<QueryResult> ExplainAsync(string text, CancellationToken cancellationToken)
        {
            ExplainCalls++;
            return Task.FromResult(QueryResult.Empty(TimeSpan.Zero, "plan"));
        }

        public ProviderDescriptor Descriptor { get; } = new("fake", "Fake", Capabilities.Query);

        public bool ReadOnly => false;

        public Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<ContainerInfo>> GetContainersAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ContainerInfo>>(Array.Empty<ContainerInfo>());

        public Task<IReadOnlyList<DbObject>> GetObjectsAsync(string container, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DbObject>>(Array.Empty<DbObject>());

        public Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(string container, string objectName, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ColumnInfo>>(Array.Empty<ColumnInfo>());

        public Task PingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }
}


