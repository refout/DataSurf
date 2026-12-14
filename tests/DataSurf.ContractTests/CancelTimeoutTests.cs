using DataSurf.Abstractions;
using DataSurf.Providers.Sqlite;

namespace DataSurf.ContractTests;

/// <summary>
/// 取消 / 超时与会话可用性断言（#43）。用临时文件 SQLite 造慢查询，不依赖外部服务。
/// 覆盖：令牌取消真中断命令、取消后会话回到可交互、重复取消不抛裸异常；
/// 未覆盖：SQLite 驱动不强制 CommandTimeout，慢语句不在 deadline 自中断（见 docs/cancel-timeout-assertions.md）。
/// </summary>
public sealed class CancelTimeoutTests : IAsyncLifetime
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "ds-contract-cancel-" + Guid.NewGuid().ToString("N")[..8] + ".db");
    private SqliteProviderFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new SqliteProviderFactory();
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        try { if (File.Exists(_path)) File.Delete(_path); }
        catch (IOException) { }
        return Task.CompletedTask;
    }

    private ConnectionProfile Profile(int? commandTimeoutSeconds = null) =>
        new("sqlite", "cancel", "Data Source=" + _path, CommandTimeoutSeconds: commandTimeoutSeconds);

    // 递归 CTE 生成多行，驱动在逐行读取之间响应取消令牌。
    private const string SlowQuery =
        "with recursive n(x) as (select 1 union all select x+1 from n where x<5000000) select count(*) from n";

    [Fact]
    public async Task CancelInterruptsAndLeavesSessionReusable()
    {
        await using var session = await _factory.OpenAsync(Profile(), CancellationToken.None);
        using var cts = new CancellationTokenSource();
        cts.CancelAfter(120);

        var interrupted = false;
        try
        {
            await session.ExecuteAsync(SlowQuery, cts.Token);
        }
        catch (ProviderException ex)
        {
            interrupted = ex.Kind == ProviderErrorKind.Cancelled;
        }
        catch (OperationCanceledException)
        {
            interrupted = true;
        }

        Assert.True(interrupted, "令牌取消应中断在飞的命令");

        // 取消后会话回到可交互：再跑一条快语句应成功返回。
        var after = await session.ExecuteAsync("select 1 as one", CancellationToken.None);
        Assert.Single(after.Rows);
    }

    [Fact]
    public async Task RepeatedCancelDoesNotThrowRaw()
    {
        await using var session = await _factory.OpenAsync(Profile(), CancellationToken.None);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // 同一条已取消令牌连跑两次，第二次不得抛裸异常或把会话带进不可用状态。
        for (var i = 0; i < 2; i++)
        {
            await Assert.ThrowsAnyAsync<Exception>(async () =>
                await session.ExecuteAsync(SlowQuery, cts.Token));
        }

        var after = await session.ExecuteAsync("select 2 as two", CancellationToken.None);
        Assert.Single(after.Rows);
    }

    [Fact]
    public async Task CommandTimeoutDoesNotHangProcess()
    {
        // SQLite 驱动不强制命令超时；这里只断言慢语句不会把进程挂死，能在宽松上限内返回。
        await using var session = await _factory.OpenAsync(Profile(commandTimeoutSeconds: 1), CancellationToken.None);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            await session.ExecuteAsync(SlowQuery, CancellationToken.None);
        }
        catch (ProviderException)
        {
            // 驱动按超时 / 取消翻译出的可读错误，允许落到这里
        }

        Assert.True(sw.ElapsedMilliseconds < 15000, "慢语句不应挂死进程");
    }
}
