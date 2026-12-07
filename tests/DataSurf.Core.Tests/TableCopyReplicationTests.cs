using DataSurf.Abstractions;
using DataSurf.Core.Editing;
using DataSurf.Core.Sql;

namespace DataSurf.Core.Tests;

public sealed class TableCopyReplicationTests
{
    private static readonly ColumnInfo[] TwoColumns =
    [
        new("id", "bigint", false, 0, IsPrimaryKey: true),
        new("name", "text", true, 1),
    ];

    [Theory]
    [InlineData("postgres", "public")]
    [InlineData("sqlserver", "dbo")]
    [InlineData("sqlite", "main")]
    public void DefaultContainerPicksDialectDefault(string providerId, string expected)
    {
        var dialect = CopyAsSql.FromProviderId(providerId);
        var containers = new[] { "other", expected };

        var resolved = TableCopyReplication.ResolveDefaultContainer(dialect, containers, null);

        Assert.Equal(expected, resolved);
    }

    [Fact]
    public void MySqlDefaultContainerUsesCurrentDatabase()
    {
        var resolved = TableCopyReplication.ResolveDefaultContainer(
            SqlDialect.MySql, new[] { "other_db", "datasurf_probe" }, "datasurf_probe");

        Assert.Equal("datasurf_probe", resolved);
    }

    [Fact]
    public void DefaultContainerFallsBackToFirstNonEmptyWhenPreferredMissing()
    {
        var resolved = TableCopyReplication.ResolveDefaultContainer(
            SqlDialect.Postgres, new[] { "app_schema" }, null);

        Assert.Equal("app_schema", resolved);
    }

    [Fact]
    public async Task SourceReadsAndTargetReadsUseQualifiedTableName()
    {
        var source = new FakeSession("postgres", containers: new[] { "probe2" })
        {
            StoredRows = { new object?[] { 1L, "alpha" }, new object?[] { 2L, "beta" } },
        };
        var target = new FakeSession("postgres", containers: new[] { "public" });

        await TableCopyReplication.ReplicateAsync(
            source, "src", target, "dst", 10, CancellationToken.None,
            truncateTarget: true);

        Assert.Contains("select * from \"probe2\".\"src\"", source.ExecutedSql);
        Assert.Contains("select count(*) from \"public\".\"dst\"", target.ExecutedSql);
        Assert.Contains("select * from \"public\".\"dst\"", target.ExecutedSql);
    }

    [Fact]
    public async Task TruncateFalseKeepsExistingTargetRows()
    {
        var source = new FakeSession("sqlite")
        {
            StoredRows = { new object?[] { 1L, "alpha" }, new object?[] { 2L, "beta" } },
        };
        var target = new FakeSession("sqlite")
        {
            StoredRows =
            {
                new object?[] { 9L, "keep-1" },
                new object?[] { 8L, "keep-2" },
                new object?[] { 7L, "keep-3" },
            },
        };

        var result = await TableCopyReplication.ReplicateAsync(
            source, "src", target, "dst", 10, CancellationToken.None,
            truncateTarget: false);

        Assert.Equal(5, result.TargetRows);
        Assert.DoesNotContain(target.ExecutedSql, static sql =>
            sql.StartsWith("delete from", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task TruncateTrueClearsExistingTargetRows()
    {
        var source = new FakeSession("sqlite")
        {
            StoredRows = { new object?[] { 1L, "alpha" }, new object?[] { 2L, "beta" } },
        };
        var target = new FakeSession("sqlite")
        {
            StoredRows =
            {
                new object?[] { 9L, "stale-1" },
                new object?[] { 8L, "stale-2" },
                new object?[] { 7L, "stale-3" },
            },
        };

        var result = await TableCopyReplication.ReplicateAsync(
            source, "src", target, "dst", 10, CancellationToken.None,
            truncateTarget: true);

        Assert.Equal(2, result.TargetRows);
        Assert.Contains(target.ExecutedSql, static sql =>
            sql.StartsWith("delete from", StringComparison.OrdinalIgnoreCase));
    }

    private sealed class FakeSession : IDbSession
    {
        private readonly string _providerId;

        public FakeSession(string providerId, IReadOnlyList<string>? containers = null)
        {
            _providerId = providerId;
            Descriptor = new ProviderDescriptor(providerId, providerId,
                Capabilities.Query | Capabilities.Metadata);
            Containers = containers ?? new[] { "public" };
        }

        public ProviderDescriptor Descriptor { get; }

        public bool ReadOnly => false;

        public string? CurrentContainer => null;

        public List<string> ExecutedSql { get; } = new();

        public List<object?[]> StoredRows { get; } = new();

        public IReadOnlyList<string> Containers { get; }

        public Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken)
        {
            ExecutedSql.Add(text);
            if (text.StartsWith("select count(*)", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new QueryResult(TwoColumns,
                    [new object?[] { (long)StoredRows.Count }], StoredRows.Count, TimeSpan.Zero, "fake"));
            }

            if (text.StartsWith("select *", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new QueryResult(TwoColumns, StoredRows.ToList(),
                    StoredRows.Count, TimeSpan.Zero, "fake"));
            }

            if (text.StartsWith("delete from", StringComparison.OrdinalIgnoreCase))
            {
                StoredRows.Clear();
            }

            return Task.FromResult(QueryResult.Empty(TimeSpan.Zero, "fake"));
        }

        public Task<QueryResult> ExecuteWithParametersAsync(
            string text,
            IReadOnlyList<object?> parameters,
            SqlParameterStyle style,
            CancellationToken cancellationToken)
        {
            ExecutedSql.Add(text);
            var rowSize = TwoColumns.Length;
            var insertedRows = rowSize == 0 ? 0 : parameters.Count / rowSize;
            for (var index = 0; index < insertedRows; index++)
            {
                StoredRows.Add(parameters.Skip(index * rowSize).Take(rowSize).ToArray());
            }

            return Task.FromResult(QueryResult.Empty(TimeSpan.Zero, "fake"));
        }

        public Task<IReadOnlyList<ContainerInfo>> GetContainersAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ContainerInfo>>(
                Containers.Select(static name => new ContainerInfo(name, name)).ToList());

        public Task<IReadOnlyList<DbObject>> GetObjectsAsync(string container, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DbObject>>(Array.Empty<DbObject>());

        public Task<IReadOnlyList<ColumnInfo>> GetColumnsAsync(
            string container,
            string objectName,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ColumnInfo>>(TwoColumns);

        public Task PingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task BeginAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task RollbackAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
