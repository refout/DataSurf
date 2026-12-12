using System.Data;
using System.Diagnostics;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Providers.Postgres;

namespace DataSurf.ContractTests;

/// <summary>
/// 对象树加载性能回归自检。仅当环境变量 DS_PG_PROBE=1 时连接
/// 10.0.0.10:54321/datasurf_probe；未设置时直接跳过，CI 不依赖网络。
/// 锁三类回归：目录元数据往返条数（防 N+1 复发）、对象数量与类型分布（防优化掉对象）、
/// 单次抓取耗时上限（防性能回退）。
/// </summary>
public sealed class TreeLoadPerfProbeTests
{
    private const string ConnectionString =
        "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe";

    private const string Container = "public";

    /// <summary>
    /// 单次 Level3 快照抓取的目录往返条数上限。修后实测为 4 趟（对象清单 + 列/索引/外键各一批），
    /// 上限留足余量，只拦截 N+1 复发。
    /// </summary>
    private const int MaxMetadataRoundTrips = 12;

    /// <summary>宽松耗时上限（ms），仅用于拦截明显回退，不锁服务端目录查询的绝对成本。</summary>
    private const double MaxSnapshotMilliseconds = 2600.0;

    /// <summary>
    /// 改写前（information_schema 批量列）实测列查询 P95（ms，#303 探针口径）。
    /// 新实现服务端直测已降到个位数 ms；这里只锁「不回退到修复前 P95 的 60%」这一宽松上限，
    /// 不锁绝对成本，避免网络抖动导致误报。
    /// </summary>
    private const double OldColumnBatchP95Milliseconds = 853.6;

    /// <summary>列查询分项改进下限：不得超过修复前 P95 的 60%。</summary>
    private static readonly double MaxColumnBatchMilliseconds = OldColumnBatchP95Milliseconds * 0.6;

    [Fact]
    public async Task SnapshotLoadBatchesMetadataWithFewRoundTrips()
    {
        if (Environment.GetEnvironmentVariable("DS_PG_PROBE") != "1")
        {
            return;
        }

        var factory = new PostgresProviderFactory();
        await using var inner = await factory.OpenAsync(
            new ConnectionProfile("postgres", "tree-perf-probe", ConnectionString), CancellationToken.None);
        var session = new CountingProbeSession(inner);

        var snapshot = await SchemaSnapshot.LoadAsync(
            session, Container, IntrospectionLevel.Level3, 500, CancellationToken.None);

        var totalRoundTrips =
            session.ObjectsCalls
            + session.PerObjectColumnsCalls
            + session.PerObjectIndexesCalls
            + session.PerObjectForeignKeysCalls
            + session.BatchColumnsCalls
            + session.BatchIndexesCalls
            + session.BatchForeignKeysCalls;

        Console.WriteLine($"目录往返：对象 {session.ObjectsCalls} 条 / 批量列 {session.BatchColumnsCalls} 批 / "
            + $"批量索引 {session.BatchIndexesCalls} 批 / 批量外键 {session.BatchForeignKeysCalls} 批 / "
            + $"逐条列 {session.PerObjectColumnsCalls} / 逐条索引 {session.PerObjectIndexesCalls} / "
            + $"逐条外键 {session.PerObjectForeignKeysCalls}，合计 {totalRoundTrips} 趟");

        Assert.True(totalRoundTrips <= MaxMetadataRoundTrips,
            $"目录往返 {totalRoundTrips} 趟，超过上限 {MaxMetadataRoundTrips} 趟（疑似 N+1 复发）");
    }

    [Fact]
    public async Task SnapshotObjectKindDistributionMatchesBaseline()
    {
        if (Environment.GetEnvironmentVariable("DS_PG_PROBE") != "1")
        {
            return;
        }

        var factory = new PostgresProviderFactory();
        await using var inner = await factory.OpenAsync(
            new ConnectionProfile("postgres", "tree-perf-probe", ConnectionString), CancellationToken.None);
        var session = new CountingProbeSession(inner);

        var objects = await session.GetObjectsAsync(Container, CancellationToken.None);
        var snapshot = await SchemaSnapshot.LoadAsync(
            session, Container, IntrospectionLevel.Level3, 500, CancellationToken.None);

        var kindCounts = objects
            .GroupBy(static o => o.Kind, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(static g => g.Key, static g => g.Count(), StringComparer.OrdinalIgnoreCase);

        Assert.Equal(50, objects.Count);
        Assert.Equal(37, kindCounts.GetValueOrDefault("table"));
        Assert.Equal(2, kindCounts.GetValueOrDefault("view"));
        Assert.Equal(3, kindCounts.GetValueOrDefault("function"));
        Assert.Equal(7, kindCounts.GetValueOrDefault("sequence"));
        Assert.Equal(1, kindCounts.GetValueOrDefault("trigger"));

        Assert.Equal(39, snapshot.TableCount);
        Assert.Equal(144, snapshot.ColumnCount);
        Assert.Equal(35, snapshot.IndexCount);
    }

    [Fact]
    public async Task SnapshotLoadStaysUnderLooseTimeBound()
    {
        if (Environment.GetEnvironmentVariable("DS_PG_PROBE") != "1")
        {
            return;
        }

        var factory = new PostgresProviderFactory();
        await using var inner = await factory.OpenAsync(
            new ConnectionProfile("postgres", "tree-perf-probe", ConnectionString), CancellationToken.None);
        var session = new CountingProbeSession(inner);

        var stopwatch = Stopwatch.StartNew();
        await SchemaSnapshot.LoadAsync(
            session, Container, IntrospectionLevel.Level3, 500, CancellationToken.None);
        stopwatch.Stop();

        Console.WriteLine($"Level3 快照抓取耗时 {stopwatch.Elapsed.TotalMilliseconds:0.0}ms");

        Assert.True(stopwatch.Elapsed.TotalMilliseconds <= MaxSnapshotMilliseconds,
            $"快照抓取 {stopwatch.Elapsed.TotalMilliseconds:0.0}ms，超过宽松上限 {MaxSnapshotMilliseconds}ms");
    }

    [Fact]
    public async Task SnapshotColumnsBatch_StaysUnderImprovedColumnBound()
    {
        if (Environment.GetEnvironmentVariable("DS_PG_PROBE") != "1")
        {
            return;
        }

        var factory = new PostgresProviderFactory();
        await using var inner = await factory.OpenAsync(
            new ConnectionProfile("postgres", "tree-perf-probe", ConnectionString), CancellationToken.None);
        var session = new CountingProbeSession(inner);

        await SchemaSnapshot.LoadAsync(
            session, Container, IntrospectionLevel.Level3, 500, CancellationToken.None);

        Console.WriteLine($"批量列查询分项 {session.ColumnsBatchMilliseconds:0.0}ms，"
            + $"上限 {MaxColumnBatchMilliseconds:0.0}ms（修复前 P95 {OldColumnBatchP95Milliseconds}ms 的 60%）");

        Assert.True(session.ColumnsBatchMilliseconds <= MaxColumnBatchMilliseconds,
            $"批量列查询 {session.ColumnsBatchMilliseconds:0.0}ms，超过改进上限 {MaxColumnBatchMilliseconds:0.0}ms");
    }

    /// <summary>
    /// 固定 fixture 核对列标记映射（不连库）：主键、identity、可空、注释、默认值、生成列口径
    /// 与旧实现逐条对齐；快照里的主键/索引/外键标记一致性另由探针 parity 比对锁定。
    /// </summary>
    [Fact]
    public void ColumnMappingFlags_MatchFixedFixture()
    {
        using var pkReader = Table(
            ("name", typeof(string), "id"),
            ("type", typeof(string), "bigint"),
            ("nullable", typeof(bool), false),
            ("ordinal", typeof(int), 1),
            ("primaryKey", typeof(bool), true),
            ("identity", typeof(bool), true),
            ("comment", typeof(string), "主键"),
            ("default", typeof(string), "nextval('ds_id_seq'::regclass)"),
            ("attgenerated", typeof(string), string.Empty)).CreateDataReader();

        Assert.True(pkReader.Read());
        var pk = PostgresCatalogMap.Column(pkReader, includeGenerated: true);

        Assert.Equal("id", pk.Name);
        Assert.Equal("bigint", pk.TypeName);
        Assert.False(pk.Nullable);
        Assert.Equal(1, pk.Ordinal);
        Assert.True(pk.IsPrimaryKey);
        Assert.True(pk.IsIdentity);
        Assert.Equal("主键", pk.Comment);
        Assert.Equal("nextval('ds_id_seq'::regclass)", pk.DefaultValue);
        Assert.False(pk.IsGenerated);
        Assert.Null(pk.GeneratedKind);

        using var ordinaryReader = Table(
            ("name", typeof(string), "label"),
            ("type", typeof(string), "text"),
            ("nullable", typeof(bool), true),
            ("ordinal", typeof(int), 2),
            ("primaryKey", typeof(bool), false),
            ("identity", typeof(bool), false),
            ("comment", typeof(string), DBNull.Value),
            ("default", typeof(string), DBNull.Value),
            ("attgenerated", typeof(string), "s")).CreateDataReader();

        Assert.True(ordinaryReader.Read());
        var ordinary = PostgresCatalogMap.Column(ordinaryReader, includeGenerated: true);

        Assert.False(ordinary.IsPrimaryKey);
        Assert.False(ordinary.IsIdentity);
        Assert.True(ordinary.Nullable);
        Assert.Null(ordinary.Comment);
        Assert.Null(ordinary.DefaultValue);
        Assert.True(ordinary.IsGenerated);
        Assert.Equal(GeneratedColumnKind.Stored, ordinary.GeneratedKind);
    }

    /// <summary>计数包装：只统计目录元数据调用，其余语义原样转发给内层会话。</summary>
    private sealed class CountingProbeSession : IDbSession
    {
        private readonly IDbSession _inner;

        internal CountingProbeSession(IDbSession inner) => _inner = inner;

        internal int ObjectsCalls { get; private set; }
        internal int PerObjectColumnsCalls { get; private set; }
        internal int PerObjectIndexesCalls { get; private set; }
        internal int PerObjectForeignKeysCalls { get; private set; }
        internal int BatchColumnsCalls { get; private set; }
        internal int BatchIndexesCalls { get; private set; }
        internal int BatchForeignKeysCalls { get; private set; }

        /// <summary>最近一次批量列查询的耗时（ms），用于分项回归断言。</summary>
        internal double ColumnsBatchMilliseconds { get; private set; }

        public ProviderDescriptor Descriptor => _inner.Descriptor;

        public bool ReadOnly => _inner.ReadOnly;

        public string? CurrentContainer => _inner.CurrentContainer;

        public Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken) =>
            _inner.ExecuteAsync(text, cancellationToken);

        public Task<QueryResult> ExecuteWithParametersAsync(
            string text, IReadOnlyList<object?> parameters, SqlParameterStyle style, CancellationToken cancellationToken) =>
            _inner.ExecuteWithParametersAsync(text, parameters, style, cancellationToken);

        public Task<IReadOnlyList<ContainerInfo>> GetContainersAsync(CancellationToken cancellationToken) =>
            _inner.GetContainersAsync(cancellationToken);

        public Task<IReadOnlyList<DbObject>> GetObjectsAsync(string container, CancellationToken cancellationToken)
        {
            ObjectsCalls++;
            return _inner.GetObjectsAsync(container, cancellationToken);
        }

        public Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(
            string container, string objectName, CancellationToken cancellationToken)
        {
            PerObjectColumnsCalls++;
            return _inner.GetColumnsAsync(container, objectName, cancellationToken);
        }

        public Task<IReadOnlyList<ForeignKeyInfo>> GetForeignKeysAsync(
            string container, string objectName, CancellationToken cancellationToken)
        {
            PerObjectForeignKeysCalls++;
            return _inner.GetForeignKeysAsync(container, objectName, cancellationToken);
        }

        public Task<IReadOnlyList<IndexInfo>> GetIndexesAsync(
            string container, string objectName, CancellationToken cancellationToken)
        {
            PerObjectIndexesCalls++;
            return _inner.GetIndexesAsync(container, objectName, cancellationToken);
        }

        public async Task<IReadOnlyDictionary<string, IReadOnlyList<ColumnInfo>>> GetColumnsByContainerAsync(
            string container, CancellationToken cancellationToken)
        {
            BatchColumnsCalls++;
            var stopwatch = Stopwatch.StartNew();
            var result = await _inner.GetColumnsByContainerAsync(container, cancellationToken);
            stopwatch.Stop();
            ColumnsBatchMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
            return result;
        }

        public Task<IReadOnlyDictionary<string, IReadOnlyList<IndexInfo>>> GetIndexesByContainerAsync(
            string container, CancellationToken cancellationToken)
        {
            BatchIndexesCalls++;
            return _inner.GetIndexesByContainerAsync(container, cancellationToken);
        }

        public Task<IReadOnlyDictionary<string, IReadOnlyList<ForeignKeyInfo>>> GetForeignKeysByContainerAsync(
            string container, CancellationToken cancellationToken)
        {
            BatchForeignKeysCalls++;
            return _inner.GetForeignKeysByContainerAsync(container, cancellationToken);
        }

        public Task PingAsync(CancellationToken cancellationToken) => _inner.PingAsync(cancellationToken);

        public bool InTransaction => _inner.InTransaction;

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

        public ValueTask DisposeAsync() => _inner.DisposeAsync();
    }

    private static DataTable Table(params (string Name, Type Type, object Value)[] columns)
    {
        var table = new DataTable();
        foreach (var (name, type, _) in columns)
        {
            table.Columns.Add(name, type);
        }

        var row = table.NewRow();
        foreach (var (name, _, value) in columns)
        {
            row[name] = value;
        }

        table.Rows.Add(row);
        return table;
    }
}
