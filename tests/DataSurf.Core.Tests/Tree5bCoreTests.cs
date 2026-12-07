using DataSurf.Abstractions;
using DataSurf.Core.Schema.Ddl;
using DataSurf.Core.Schema.Model;
using DataSurf.Core.Schema.Usage;

namespace DataSurf.Core.Tests;

/// <summary>B5 后半：过滤匹配、全文检索 SQL 口径、导入计划与解析作用域的纯口径测试。</summary>
public sealed class Tree5bCoreTests
{
    // ── NameMatcher ────────────────────────────────────────────────────────

    [Theory]
    [InlineData("Users", "users")]
    [InlineData("DS_B5_IMPORT", "ds*")]
    [InlineData("ds_b5_import", "*import")]
    [InlineData("ds_b5_import", "ds*import")]
    public void NameMatcherMatchesCiWildcard(string name, string pattern)
    {
        Assert.True(NameMatcher.Matches(name, pattern));
    }

    [Fact]
    public void NameMatcherEmptyPatternMatchesAll()
    {
        Assert.True(NameMatcher.Matches("anything", string.Empty));
        Assert.True(NameMatcher.Matches("anything", "   "));
    }

    [Fact]
    public void NameMatcherRejectsUnrelated()
    {
        Assert.False(NameMatcher.Matches("orders", "user"));
        Assert.False(NameMatcher.Matches("orders", "us*x"));
    }

    // ── DefinitionSearch ───────────────────────────────────────────────────

    [Fact]
    public void PostgresQueryHitsProcBodyAndViewDefinition()
    {
        var query = DefinitionSearch.BuildQuery("postgres", "probe")!;
        Assert.Contains("pg_proc", query);
        Assert.Contains("prosrc", query);
        Assert.Contains("pg_views", query);
        Assert.Contains("definition", query);
    }

    [Fact]
    public void MySqlQueryHitsRoutinesAndViewsCatalog()
    {
        var query = DefinitionSearch.BuildQuery("mysql", "probe")!;
        Assert.Contains("information_schema.routines", query);
        Assert.Contains("information_schema.views", query);
    }

    [Fact]
    public void SqlServerQueryHitsSqlModules()
    {
        var query = DefinitionSearch.BuildQuery("sqlserver", "probe")!;
        Assert.Contains("sys.sql_modules", query);
    }

    [Fact]
    public void SqliteQueryHitsViewDefinitions()
    {
        var query = DefinitionSearch.BuildQuery("sqlite", "probe")!;
        Assert.Contains("sqlite_master", query);
        Assert.Contains("sql", query);
    }

    [Fact]
    public void LikeLiteralEscapesSingleQuote()
    {
        var literal = DefinitionSearch.LikeLiteral("o'brien");
        Assert.Equal("'%o''brien%'", literal);
    }

    // ── ScriptImport ───────────────────────────────────────────────────────

    [Fact]
    public void PlanSplitsStatementsAndKeepsQuotedSemicolon()
    {
        var script = "create table a (id int); create table b (note text default 'x;y');";
        var plan = ScriptImport.Plan(script);

        Assert.Equal(2, plan.Count);
        Assert.Contains("create table a", plan.Statements[0].Text);
        Assert.Contains("create table b", plan.Statements[1].Text);
    }

    [Fact]
    public async Task ExecuteRunsAllStatementsAndReportsSuccess()
    {
        var stub = new RecordingStubSession();
        var plan = ScriptImport.Plan("create table a (id int); create table b (id int);");

        var outcome = await ScriptImport.ExecuteAsync(stub, plan, CancellationToken.None);

        Assert.Equal(2, outcome.Executed);
        Assert.Equal(2, outcome.Succeeded);
        Assert.True(outcome.AllSucceeded);
        Assert.Equal(2, stub.Executed.Count);
    }

    [Fact]
    public async Task ExecuteContinuesAfterFailureAndRecordsError()
    {
        var stub = new RecordingStubSession { FailOnSecond = true };
        var plan = ScriptImport.Plan("create table a (id int); create table b (id int);");

        var outcome = await ScriptImport.ExecuteAsync(stub, plan, CancellationToken.None);

        Assert.Equal(2, outcome.Executed);
        Assert.Equal(1, outcome.Succeeded);
        Assert.Single(outcome.Errors);
        Assert.False(outcome.AllSucceeded);
    }

    // ── ResolutionScope ───────────────────────────────────────────────────

    [Fact]
    public void TogglePathDisablesSchemaFromCompletion()
    {
        var scope = new ResolutionScope();
        scope.SetSchemas(new[] { "public", "sales" });

        Assert.True(scope.IsSchemaEnabled("sales"));
        scope.Toggle("sales");
        Assert.False(scope.IsSchemaEnabled("sales"));

        var tables = new Dictionary<string, IReadOnlyList<string>>
        {
            ["public"] = new[] { "users" },
            ["sales"] = new[] { "orders" },
        };

        var filtered = scope.FilterTables(tables);
        Assert.Contains("public", filtered.Keys);
        Assert.DoesNotContain("sales", filtered.Keys);
    }

    [Fact]
    public void UnknownSchemaStaysEnabledByDefault()
    {
        var scope = new ResolutionScope();
        Assert.True(scope.IsSchemaEnabled("unknown"));
    }

    private sealed class RecordingStubSession : IDbSession
    {
        public ProviderDescriptor Descriptor { get; } = new("postgres", "PostgreSQL", Capabilities.SchemaBrowse);

        public bool ReadOnly => false;

        public List<string> Executed { get; } = new();

        public bool FailOnSecond { get; set; }

        public Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken)
        {
            Executed.Add(text);
            if (FailOnSecond && Executed.Count == 2)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "boom");
            }

            return Task.FromResult(QueryResult.Empty(TimeSpan.Zero));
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
