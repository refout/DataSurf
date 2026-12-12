using System.Diagnostics;
using DataSurf.Abstractions;

namespace PerfTreeProbe;

/// <summary>
/// 取证用会话包装：把对真实会话的每次目录调用记一条往返计数，并按方法累加耗时。
/// 仅用于性能取证探针，不进产品代码。
/// </summary>
internal sealed class CountingSession : IDbSession
{
    private readonly IDbSession _inner;
    private readonly Dictionary<string, int> _calls = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _elapsedMs = new(StringComparer.Ordinal);

    public CountingSession(IDbSession inner) => _inner = inner;

    public ProviderDescriptor Descriptor => _inner.Descriptor;

    public ISqlDialect Dialect => _inner.Dialect;

    public bool ReadOnly => _inner.ReadOnly;

    public string? CurrentContainer => _inner.CurrentContainer;

    public bool InTransaction => _inner.InTransaction;

    public void Reset()
    {
        _calls.Clear();
        _elapsedMs.Clear();
    }

    public int Count(string method) => _calls.TryGetValue(method, out var value) ? value : 0;

    public double ElapsedMs(string method) => _elapsedMs.TryGetValue(method, out var value) ? value : 0;

    private async Task<T> MeasureAsync<T>(string method, Func<Task<T>> body)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            return await body();
        }
        finally
        {
            sw.Stop();
            _calls[method] = Count(method) + 1;
            _elapsedMs[method] = ElapsedMs(method) + sw.Elapsed.TotalMilliseconds;
        }
    }

    public Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken) =>
        MeasureAsync("exec", () => _inner.ExecuteAsync(text, cancellationToken));

    public Task<QueryResult> ExecuteWithParametersAsync(
        string text,
        IReadOnlyList<object?> parameters,
        SqlParameterStyle style,
        CancellationToken cancellationToken) =>
        MeasureAsync("exec", () => _inner.ExecuteWithParametersAsync(text, parameters, style, cancellationToken));

    public Task<IReadOnlyList<ContainerInfo>> GetContainersAsync(CancellationToken cancellationToken) =>
        MeasureAsync("containers", () => _inner.GetContainersAsync(cancellationToken));

    public Task<IReadOnlyList<DbObject>> GetObjectsAsync(string container, CancellationToken cancellationToken) =>
        MeasureAsync("objects", () => _inner.GetObjectsAsync(container, cancellationToken));

    public Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken) =>
        MeasureAsync("columns", () => _inner.GetColumnsAsync(container, objectName, cancellationToken));

    public Task<IReadOnlyList<ForeignKeyInfo>> GetForeignKeysAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken) =>
        MeasureAsync("foreignKeys", () => _inner.GetForeignKeysAsync(container, objectName, cancellationToken));

    public Task<IReadOnlyList<IndexInfo>> GetIndexesAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken) =>
        MeasureAsync("indexes", () => _inner.GetIndexesAsync(container, objectName, cancellationToken));

    public Task<IReadOnlyDictionary<string, IReadOnlyList<ColumnInfo>>> GetColumnsByContainerAsync(
        string container,
        CancellationToken cancellationToken) =>
        MeasureAsync("columnsBatch", () => _inner.GetColumnsByContainerAsync(container, cancellationToken));

    public Task<IReadOnlyDictionary<string, IReadOnlyList<IndexInfo>>> GetIndexesByContainerAsync(
        string container,
        CancellationToken cancellationToken) =>
        MeasureAsync("indexesBatch", () => _inner.GetIndexesByContainerAsync(container, cancellationToken));

    public Task<IReadOnlyDictionary<string, IReadOnlyList<ForeignKeyInfo>>> GetForeignKeysByContainerAsync(
        string container,
        CancellationToken cancellationToken) =>
        MeasureAsync("foreignKeysBatch", () => _inner.GetForeignKeysByContainerAsync(container, cancellationToken));

    private async Task MeasureAsync(string method, Func<Task> body)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            await body();
        }
        finally
        {
            sw.Stop();
            _calls[method] = Count(method) + 1;
            _elapsedMs[method] = ElapsedMs(method) + sw.Elapsed.TotalMilliseconds;
        }
    }

    public Task PingAsync(CancellationToken cancellationToken) =>
        MeasureAsync("ping", () => _inner.PingAsync(cancellationToken));

    public Task BeginAsync(CancellationToken cancellationToken) => _inner.BeginAsync(cancellationToken);

    public Task CommitAsync(CancellationToken cancellationToken) => _inner.CommitAsync(cancellationToken);

    public Task RollbackAsync(CancellationToken cancellationToken) => _inner.RollbackAsync(cancellationToken);

    public Task<QueryResult> ExplainAsync(string text, CancellationToken cancellationToken) =>
        MeasureAsync("explain", () => _inner.ExplainAsync(text, cancellationToken));

    public Task<QueryResult> ExplainPlanRawAsync(string text, CancellationToken cancellationToken) =>
        MeasureAsync("explain", () => _inner.ExplainPlanRawAsync(text, cancellationToken));

    public Task<QueryResult> ExplainAnalyzeAsync(string text, CancellationToken cancellationToken) =>
        MeasureAsync("explain", () => _inner.ExplainAnalyzeAsync(text, cancellationToken));

    public Task<string?> GetObjectDefinitionAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken) =>
        MeasureAsync("definition", () => _inner.GetObjectDefinitionAsync(container, objectName, cancellationToken));

    public Task<TableSample?> GetSampleAsync(
        string container,
        string objectName,
        CancellationToken cancellationToken) =>
        MeasureAsync("sample", () => _inner.GetSampleAsync(container, objectName, cancellationToken));

    public ValueTask DisposeAsync() => _inner.DisposeAsync();
}
