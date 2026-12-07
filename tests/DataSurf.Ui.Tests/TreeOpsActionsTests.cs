using DataSurf.Abstractions;
using DataSurf.Desktop.Schema.Tree;

namespace DataSurf.Ui.Tests;

/// <summary>
/// 结构树对象/容器动作的纯口径测试：摘要脱敏、菜单独立入口装配、查询语句入控制台。
/// </summary>
public sealed class TreeOpsActionsTests
{
    [Fact]
    public void ConnectionSummaryKeepsIdentityAndRedactsSecret()
    {
        var saved = new SavedConnection(
            "c1",
            "演示库",
            "postgres",
            "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe");

        var summary = SchemaTree.BuildConnectionSummary(saved);

        Assert.Contains("演示库", summary);
        Assert.Contains("postgres", summary);
        Assert.Contains("10.0.0.10", summary);
        Assert.DoesNotContain("88888888", summary);
    }

    [Theory]
    [InlineData("Password")]
    [InlineData("Pwd")]
    [InlineData("Secret")]
    public void RedactSecretMasksCredentialKeys(string key)
    {
        var source = "Host=db.example;Port=5432;" + key + "=topsecret;Username=app";

        var redacted = SchemaTree.RedactSecret(source);

        Assert.Contains("Host=db.example", redacted);
        Assert.Contains("Username=app", redacted);
        Assert.DoesNotContain("topsecret", redacted);
        Assert.True(redacted.Contains(key + "=***", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void SavedMenuExposesConnectionSummaryEntry()
    {
        var tree = new SchemaTree(_ => { }, (_, _) => { }, _ => Task.CompletedTask, _ => { });
        var saved = new SavedConnection("c1", "演示库", "mysql", "Host=db;Username=root;Password=secret");

        var headers = tree.SavedMenuHeadersForTest(saved);

        Assert.Contains(headers, static h => h == "复制数据源摘要");
    }

    [Fact]
    public void ContainerMenuExposesPrefetchAndUnloadEntries()
    {
        var tree = new SchemaTree(_ => { }, (_, _) => { }, _ => Task.CompletedTask, _ => { });
        var session = new StubSession();

        var headers = tree.ContainerMenuHeadersForTest(new ContainerInfo("public", "public"), session);

        Assert.Contains(headers, static h => h == "预取对象元数据");
        Assert.Contains(headers, static h => h == "丢弃已加载缓存");
    }

    [Fact]
    public void ObjectMenuExposesOpenQueryConsoleEntry()
    {
        var tree = new SchemaTree(_ => { }, (_, _) => { }, _ => Task.CompletedTask, _ => { });
        var session = new StubSession();
        var reference = new ObjectRef("public", "users", "table");

        var headers = tree.ObjectMenuHeadersForTest(reference, session);

        Assert.Contains(headers, static h => h == "在控制台打开查询");
    }

    [Fact]
    public void OpenQueryInConsoleSendsSelectStatement()
    {
        string? sent = null;
        var tree = new SchemaTree(
            _ => { },
            (_, _) => { },
            _ => Task.CompletedTask,
            _ => { },
            openDdlInConsole: text => sent = text);
        var session = new StubSession();
        var reference = new ObjectRef("public", "users", "table");

        tree.OpenObjectQueryInConsole(reference, session);

        Assert.NotNull(sent);
        Assert.Contains("select * from", sent, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("users", sent);
    }

    private sealed class StubSession : IDbSession
    {
        public ProviderDescriptor Descriptor { get; } = new("postgres", "PostgreSQL", Capabilities.SchemaBrowse);

        public bool ReadOnly => false;

        public Task<QueryResult> ExecuteAsync(string text, CancellationToken cancellationToken) =>
            Task.FromResult(QueryResult.Empty(TimeSpan.Zero));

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
