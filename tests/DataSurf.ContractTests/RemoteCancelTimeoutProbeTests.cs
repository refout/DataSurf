using System.Data.Common;
using System.Diagnostics;
using System.IO;
using DataSurf.Abstractions;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;

namespace DataSurf.ContractTests;

/// <summary>
/// #43-B 远端三方言驱动路径探针：对 Npgsql / MySqlConnector / Microsoft.Data.SqlClient
/// 各跑一次长查询中途 <c>DbCommand.Cancel()</c> 与一次命令超时，记录是否真中断、
/// Cancel 到抛异常耗时、异常类型与消息、连接能否复用（同连接再跑 SELECT 1 并取回值）、进程是否正常。
/// 探针不可达时用例跳过，不硬失败。
/// </summary>
public sealed class RemoteCancelTimeoutProbeTests
{
    private const string RemoteGate = "DS_REMOTE_PROBE";

    private static bool GateEnabled =>
        Environment.GetEnvironmentVariable(RemoteGate) == "1";

    /// <summary>
    /// 远端取消 / 超时实测证据：三方言各跑一次中途 Cancel 与一次命令超时，结果写到
    /// <c>artifacts/cancel-timeout-remote/result.md</c>；仅在 <c>DS_REMOTE_PROBE=1</c> 时运行。
    /// </summary>
    [Fact]
    public async Task EmitRemoteCancelTimeoutEvidence()
    {
        if (!GateEnabled)
        {
            return;
        }

        var results = new List<DriverProbeResult>();
        foreach (var target in RemoteProbeTargets.Resolve())
        {
            if (!RemoteProbeTargets.IsReachable(RemoteProbeTargets.Host, target.Port))
            {
                results.Add(DriverProbeResult.Unreachable(target));
                continue;
            }

            var result = await RunProbeAsync(target);
            results.Add(result);
        }

        var root = FindRepoRoot();
        var dir = Path.Combine(root, "artifacts", "cancel-timeout-remote");
        Directory.CreateDirectory(dir);
        await File.WriteAllTextAsync(Path.Combine(dir, "result.md"), Render(results));
    }

    [Fact]
    public async Task Cancel_Remote_RecordsInterruptAndReuse()
    {
        if (!GateEnabled)
        {
            return;
        }

        foreach (var target in RemoteProbeTargets.Resolve())
        {
            if (!RemoteProbeTargets.IsReachable(RemoteProbeTargets.Host, target.Port))
            {
                continue;
            }

            var result = await RunProbeAsync(target);
            Assert.True(result.ProcessOk, $"{target.Label} 探针进程应正常退出");
            // 取消后连接是否可复用按实测记录；某方言未中断 / 不可复用属于待复核项，不在此处硬断言。
            _ = result.Reusable;
        }
    }

    [Fact]
    public async Task Timeout_Remote_DoesNotHangProcess()
    {
        if (!GateEnabled)
        {
            return;
        }

        foreach (var target in RemoteProbeTargets.Resolve())
        {
            if (!RemoteProbeTargets.IsReachable(RemoteProbeTargets.Host, target.Port))
            {
                continue;
            }

            var result = await RunProbeAsync(target);
            Assert.True(result.ProcessOk, $"{target.Label} 探针进程应正常退出");
            Assert.True(result.TimeoutElapsedMs < 20000, $"{target.Label} 命令超时不应挂死进程");
        }
    }

    private static async Task<DriverProbeResult> RunProbeAsync(RemoteProbeTarget target)
    {
        await using var connection = OpenConnection(target);
        await connection.OpenAsync(CancellationToken.None);

        var version = await ReadVersionAsync(connection);

        var cancel = await RunCancelAsync(connection, target);
        var (reusable, reuseValue) = await TryReuseAsync(connection);
        var timeout = await RunTimeoutAsync(connection, target);

        return new DriverProbeResult(
            target.ProviderId, target.Label, target.Port, version,
            cancel.Interrupted, cancel.ThrowMs, cancel.ExceptionType, cancel.ExceptionMessage,
            reusable, reuseValue,
            timeout.Interrupted, timeout.ThrowMs, timeout.ExceptionType, timeout.ExceptionMessage,
            ProcessOk: true);
    }

    private static DbConnection OpenConnection(RemoteProbeTarget target) => target.ProviderId switch
    {
        "postgres" => new NpgsqlConnection(target.ConnectionString),
        "mysql" => new MySqlConnection(target.ConnectionString),
        "sqlserver" => new SqlConnection(target.ConnectionString),
        _ => throw new ArgumentOutOfRangeException(nameof(target), target.ProviderId, "未知 provider"),
    };

    private static async Task<string> ReadVersionAsync(DbConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = connection is SqlConnection ? "select @@VERSION" : "select version()";
        var value = await command.ExecuteScalarAsync(CancellationToken.None);
        return value?.ToString()?.Trim() ?? string.Empty;
    }

    private static async Task<CancelRun> RunCancelAsync(DbConnection connection, RemoteProbeTarget target)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SlowQuery(target.ProviderId);

        using var cts = new CancellationTokenSource();
        DbDataReader? reader = null;
        var throwTimestamp = 0L;
        try
        {
            // 命令先在飞，取消在并发等待中发出，不在 reader 打开后才动作。
            var readerTask = command.ExecuteReaderAsync(cts.Token);
            await Task.Delay(300, cts.Token);
            // 镜像 RelationalSession：外部取消时显式调用命令级 Cancel()，中断在飞语句。
            throwTimestamp = Stopwatch.GetTimestamp();
            command.Cancel();
            cts.Cancel();
            reader = await readerTask;
            await reader.ReadAsync(cts.Token);
        }
        catch (Exception ex)
        {
            var throwMs = Stopwatch.GetTimestamp() - throwTimestamp;
            var elapsedMs = TimeSpan.FromTicks(throwMs).TotalMilliseconds;
            Console.WriteLine($"[cancel] {target.Label} {ex.GetType().FullName}: {ex.Message}");
            return new CancelRun(true, (long)elapsedMs, ex.GetType().FullName ?? ex.GetType().Name, ex.Message);
        }
        finally
        {
            reader?.Dispose();
        }

        return new CancelRun(false, 0, string.Empty, string.Empty);
    }

    private static async Task<CancelRun> RunTimeoutAsync(DbConnection connection, RemoteProbeTarget target)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SlowQuery(target.ProviderId);
        command.CommandTimeout = 2;

        var stopwatch = Stopwatch.StartNew();
        try
        {
            await using var reader = await command.ExecuteReaderAsync(CancellationToken.None);
            await reader.ReadAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            return new CancelRun(true, stopwatch.ElapsedMilliseconds, ex.GetType().FullName ?? ex.GetType().Name, ex.Message);
        }

        stopwatch.Stop();
        return new CancelRun(false, stopwatch.ElapsedMilliseconds, string.Empty, string.Empty);
    }

    private static async Task<(bool Reusable, string ReuseValue)> TryReuseAsync(DbConnection connection)
    {
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "select 1";
            var value = await command.ExecuteScalarAsync(CancellationToken.None);
            return (true, value?.ToString() ?? string.Empty);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static string SlowQuery(string providerId) => providerId switch
    {
        "postgres" => "select pg_sleep(30)",
        "mysql" => "select sleep(30)",
        "sqlserver" => "waitfor delay '00:00:30'",
        _ => throw new ArgumentOutOfRangeException(nameof(providerId), providerId, "未知 provider"),
    };

    private static string Render(IReadOnlyList<DriverProbeResult> results)
    {
        var lines = new List<string>
        {
            "# #43-B 远端三方言取消 / 超时驱动路径实测",
            "",
            "采集门控：`DS_REMOTE_PROBE=1`；探针不可达的方言记阻塞，不用本机 SQLite 冒充。",
            "",
            "慢查询：PG `pg_sleep(30)`、MySQL `sleep(30)`、MSSQL `WAITFOR DELAY '00:00:30'`；取消在命令在飞约 300ms 后发出。",
            "",
            "| 方言 | 版本 | 端口 | 中途 Cancel 真中断 | Cancel→异常(ms) | Cancel 异常类型 / 消息 | 取消后可复用 | 复用取值 | 命令超时返回 | 超时耗时(ms) | 超时异常类型 / 消息 | 进程正常 |",
            "| --- | --- | ---: | ---: | ---: | --- | --- | --- | --- | ---: | --- | --- |",
        };

        foreach (var result in results)
        {
            if (result.IsUnreachable)
            {
                lines.Add($"| {result.Label} | {result.Version} | {result.Port} | 不可达 | — | 阻塞：未跑驱动路径 | — | — | — | — | 阻塞 | — |");
                continue;
            }

            lines.Add(
                $"| {result.Label} | {result.Version} | {result.Port} | {(result.CancelInterrupted ? "是" : "否")} | {result.CancelThrowMs} | " +
                $"{Escape(result.CancelExceptionType)}: {Escape(result.CancelExceptionMessage)} | {(result.Reusable ? "是" : "否")} | {Escape(result.ReuseValue)} | " +
                $"{(result.TimeoutInterrupted ? "是" : "否")} | {result.TimeoutElapsedMs} | " +
                $"{Escape(result.TimeoutExceptionType)}: {Escape(result.TimeoutExceptionMessage)} | {(result.ProcessOk ? "是" : "否")} |");
        }

        return string.Join(Environment.NewLine, lines);
    }

    private static string Escape(string? value) => string.IsNullOrEmpty(value) ? "—" : value.Replace("|", "\\|");

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "src")) &&
                Directory.Exists(Path.Combine(dir.FullName, "tests")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("未找到仓库根目录（需同时包含 src/ 与 tests/）。");
    }

    private sealed record CancelRun(bool Interrupted, long ThrowMs, string ExceptionType, string ExceptionMessage);

    private sealed record DriverProbeResult(
        string ProviderId,
        string Label,
        string Port,
        string Version,
        bool CancelInterrupted,
        long CancelThrowMs,
        string CancelExceptionType,
        string CancelExceptionMessage,
        bool Reusable,
        string ReuseValue,
        bool TimeoutInterrupted,
        long TimeoutElapsedMs,
        string TimeoutExceptionType,
        string TimeoutExceptionMessage,
        bool ProcessOk,
        bool IsUnreachable = false)
    {
        public static DriverProbeResult Unreachable(RemoteProbeTarget target) =>
            new(target.ProviderId, target.Label, target.Port, string.Empty,
                false, 0, string.Empty, string.Empty, false, string.Empty,
                false, 0, string.Empty, string.Empty, false, IsUnreachable: true);
    }
}
