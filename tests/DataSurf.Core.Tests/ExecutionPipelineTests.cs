using DataSurf.Abstractions;

namespace DataSurf.Core.Tests;

public sealed class ExecutionPipelineTests
{
    [Fact]
    public async Task RunsStatementAtCaret()
    {
        var session = new FakeSession();
        var pipeline = new ExecutionPipeline();
        const string document = "select 1;\nselect 2;\nselect 3;";
        var caret = document.IndexOf("select 2", StringComparison.Ordinal);

        await pipeline.RunAtCaretAsync(session, document, caret, CancellationToken.None);

        Assert.Equal("select 2", session.LastText);
    }

    [Fact]
    public async Task RejectsEmptyText()
    {
        var session = new FakeSession();
        var pipeline = new ExecutionPipeline();

        var error = await Assert.ThrowsAsync<ProviderException>(
            () => pipeline.RunAsync(session, "   ", CancellationToken.None));

        Assert.Equal(ProviderErrorKind.Syntax, error.Kind);
    }

    [Fact]
    public async Task TrimsBeforeExecuting()
    {
        var session = new FakeSession();
        var pipeline = new ExecutionPipeline();

        await pipeline.RunAsync(session, "  select 1  ", CancellationToken.None);

        Assert.Equal("select 1", session.LastText);
    }

    [Fact]
    public async Task PassesCancellationTokenToSession()
    {
        var session = new FakeSession();
        var pipeline = new ExecutionPipeline();
        using var cts = new CancellationTokenSource();

        await pipeline.RunAsync(session, "select 1", cts.Token);

        Assert.Equal(cts.Token, session.LastToken);
    }

    [Fact]
    public async Task CancelledTokenPropagatesToSession()
    {
        var session = new FakeSession { BlockOnToken = true };
        var pipeline = new ExecutionPipeline();
        using var cts = new CancellationTokenSource();

        var running = pipeline.RunAsync(session, "select 1", cts.Token);
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
        Assert.True(session.LastToken?.IsCancellationRequested);
    }

    private sealed class FakeSession : IDbSession
    {
        public string? LastText { get; private set; }

        public CancellationToken? LastToken { get; private set; }

        public bool BlockOnToken { get; set; }

        public ProviderDescriptor Descriptor { get; } =
            new("fake", "Fake", Capabilities.Query);

        public bool ReadOnly => false;

        public async Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken)
        {
            LastText = text;
            LastToken = cancellationToken;
            if (BlockOnToken)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return QueryResult.Empty(TimeSpan.Zero);
        }

        public Task<IReadOnlyList<ContainerInfo>> GetContainersAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ContainerInfo>>(Array.Empty<ContainerInfo>());

        public Task<IReadOnlyList<DbObject>> GetObjectsAsync(string container, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DbObject>>(Array.Empty<DbObject>());

        public Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(
            string container,
            string objectName,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ColumnInfo>>(Array.Empty<ColumnInfo>());

        public Task PingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
