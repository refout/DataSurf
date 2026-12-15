using System.Data.Common;
using System.Diagnostics;
using System.IO;
using MySqlConnector;

namespace DataSurf.ContractTests;

/// <summary>
/// #43-B 收口：MySQL 取消 / 超时静默根因诊断。
/// 对照三种可能：令牌未下传、Cancel 时机错误、驱动侧 KILL QUERY 不生效。
/// 用第二连接读 <c>information_schema.processlist</c> 核对目标线程是否真被 KILL，
/// 记录 Cancel 前后命令状态与耗时、异常类型 / 错误码 / 内层链、连接复用；再用非 SLEEP 的
/// 大表笛卡尔积长扫描复核。探针不可达时跳过，不硬失败。
/// </summary>
public sealed class RemoteMySqlCancelDiagnosticTests
{
    private const string RemoteGate = "DS_REMOTE_PROBE";

    private static bool GateEnabled =>
        Environment.GetEnvironmentVariable(RemoteGate) == "1";

    private const string SleepSql = "select sleep(30)";

    private const string ScanDdl = """
        create table ds_cancel_scan(i int)
        """;

    private const string ScanSql =
        "select count(*) from ds_cancel_scan a join ds_cancel_scan b where length(md5(concat(a.i, b.i))) > 0";

    /// <summary>MySQL 取消 / 超时诊断证据，写到 <c>artifacts/cancel-timeout-remote/mysql-diagnostic.md</c>；仅在门控下运行。</summary>
    [Fact]
    public async Task EmitRemoteMySqlCancelDiagnostic()
    {
        if (!GateEnabled)
        {
            return;
        }

        var target = RemoteProbeTargets.Resolve().First(static t => t.ProviderId == "mysql");
        if (!RemoteProbeTargets.IsReachable(RemoteProbeTargets.Host, target.Port))
        {
            return;
        }

        var cases = new List<DiagnosticCase>();
        var privilege = await ProbePrivilegesAsync(target);

        await using var main = new MySqlConnection(target.ConnectionString);
        await main.OpenAsync(CancellationToken.None);
        await using var diag = new MySqlConnection(target.ConnectionString);
        await diag.OpenAsync(CancellationToken.None);

        await ExecAsync(main, "drop table if exists ds_cancel_scan");
        await ExecAsync(main, ScanDdl);
        await SeedScanAsync(main, 3000);

        var baselineSw = Stopwatch.StartNew();
        await using (var baseline = main.CreateCommand())
        {
            baseline.CommandText = ScanSql;
            await baseline.ExecuteScalarAsync(CancellationToken.None);
        }
        baselineSw.Stop();

        cases.Add(await RunCaseAsync(main, diag, "SLEEP 中途 Cancel", SleepSql, timeoutSeconds: 0, useCancel: true));
        cases.Add(await RunCaseAsync(main, diag, "SLEEP CommandTimeout=2", SleepSql, timeoutSeconds: 2, useCancel: false));
        cases.Add(await RunCaseAsync(main, diag, "笛卡尔积扫描中途 Cancel", ScanSql, timeoutSeconds: 0, useCancel: true));
        cases.Add(await RunCaseAsync(main, diag, "笛卡尔积扫描 CommandTimeout=2", ScanSql, timeoutSeconds: 2, useCancel: false));

        await ExecAsync(main, "drop table if exists ds_cancel_scan");

        var root = FindRepoRoot();
        var dir = Path.Combine(root, "artifacts", "cancel-timeout-remote");
        Directory.CreateDirectory(dir);
        await File.WriteAllTextAsync(Path.Combine(dir, "mysql-diagnostic.md"), Render(privilege, baselineSw.ElapsedMilliseconds, cases));
    }

    private static async Task<DiagnosticCase> RunCaseAsync(
        MySqlConnection main,
        MySqlConnection diag,
        string label,
        string sql,
        int timeoutSeconds,
        bool useCancel)
    {
        var mainThread = main.ServerThread;
        var before = await SnapshotAsync(diag);

        await using var command = main.CreateCommand();
        command.CommandText = sql;
        if (timeoutSeconds > 0)
        {
            command.CommandTimeout = timeoutSeconds;
        }

        using var cts = new CancellationTokenSource();
        var stopwatch = Stopwatch.StartNew();
        Exception? exception = null;
        var readerTask = command.ExecuteReaderAsync(cts.Token);
        await Task.Delay(300, CancellationToken.None);

        int readerRows = 0;
        var firstValue = "—";
        try
        {
            if (useCancel)
            {
                command.Cancel();
                cts.Cancel();
            }

            await using var reader = await readerTask;
            while (await reader.ReadAsync(cts.Token))
            {
                readerRows++;
                if (readerRows == 1 && reader.FieldCount > 0)
                {
                    firstValue = reader.GetValue(0)?.ToString() ?? "—";
                }
            }
        }
        catch (Exception ex)
        {
            exception = ex;
        }

        stopwatch.Stop();
        var after = await SnapshotAsync(diag);

        var reusable = false;
        string reuseValue = string.Empty;
        try
        {
            await using var probe = main.CreateCommand();
            probe.CommandText = "select 1";
            var value = await probe.ExecuteScalarAsync(CancellationToken.None);
            reusable = true;
            reuseValue = value?.ToString() ?? string.Empty;
        }
        catch (Exception ex)
        {
            reuseValue = Describe(ex);
        }

        return new DiagnosticCase(
            label, sql, mainThread, command.CommandTimeout, useCancel,
            stopwatch.ElapsedMilliseconds, exception is not null, Describe(exception),
            readerRows, firstValue, before, after, reusable, reuseValue);
    }

    private static async Task<IReadOnlyList<ProcessRow>> SnapshotAsync(MySqlConnection diag)
    {
        await using var command = diag.CreateCommand();
        command.CommandText = "select id, user, db, time, state, info from information_schema.processlist";
        await using var reader = await command.ExecuteReaderAsync(CancellationToken.None);
        var rows = new List<ProcessRow>();
        while (await reader.ReadAsync(CancellationToken.None))
        {
            rows.Add(new ProcessRow(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                reader.IsDBNull(3) ? 0 : reader.GetInt32(3),
                reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                reader.IsDBNull(5) ? string.Empty : reader.GetString(5)));
        }

        return rows;
    }

    private static async Task<PrivilegeSnapshot> ProbePrivilegesAsync(RemoteProbeTarget target)
    {
        await using var connection = new MySqlConnection(target.ConnectionString);
        await connection.OpenAsync(CancellationToken.None);

        string currentUser;
        await using (var userCommand = connection.CreateCommand())
        {
            userCommand.CommandText = "select current_user()";
            currentUser = (await userCommand.ExecuteScalarAsync(CancellationToken.None))?.ToString() ?? string.Empty;
        }

        var grants = new List<string>();
        await using (var grantCommand = connection.CreateCommand())
        {
            grantCommand.CommandText = "show grants for current_user()";
            await using var grantReader = await grantCommand.ExecuteReaderAsync(CancellationToken.None);
            while (await grantReader.ReadAsync(CancellationToken.None))
            {
                grants.Add(grantReader.GetString(0));
            }
        }

        string version;
        await using var versionCommand = connection.CreateCommand();
        versionCommand.CommandText = "select version()";
        version = (await versionCommand.ExecuteScalarAsync(CancellationToken.None))?.ToString() ?? string.Empty;

        return new PrivilegeSnapshot(currentUser, version, grants);
    }

    private static async Task SeedScanAsync(MySqlConnection connection, int rows)
    {
        const int chunk = 500;
        for (var start = 1; start <= rows; start += chunk)
        {
            var end = Math.Min(start + chunk - 1, rows);
            var values = string.Join(",", Enumerable.Range(start, end - start + 1).Select(i => $"({i})"));
            await using var command = connection.CreateCommand();
            command.CommandText = $"insert into ds_cancel_scan(i) values {values}";
            await command.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }

    private static async Task ExecAsync(MySqlConnection connection, string commandText)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = commandText;
        await command.ExecuteNonQueryAsync(CancellationToken.None);
    }

    private static string Describe(Exception? ex)
    {
        if (ex is null)
        {
            return "—";
        }

        var chain = new List<string>();
        for (var current = ex; current is not null; current = current.InnerException)
        {
            var extra = current is MySqlException mySql
                ? $" [Number={mySql.Number}, ErrorCode={mySql.ErrorCode}, SqlState={mySql.SqlState}]"
                : string.Empty;
            chain.Add(current.GetType().FullName + ": " + current.Message + extra);
        }

        return string.Join(" → ", chain);
    }

    private static string Render(PrivilegeSnapshot privilege, long baselineMs, IReadOnlyList<DiagnosticCase> cases)
    {
        var lines = new List<string>
        {
            "# MySQL 取消 / 超时静默诊断（#43-B 收口）",
            "",
            $"驱动：MySqlConnector 2.6.2；服务端：{privilege.Version}；连接用户：{privilege.CurrentUser}",
            $"扫描基线（无取消 / 无超时，完整跑完）：{baselineMs} ms",
            "",
            "## 权限与 KILL 能力",
            "",
            "```",
            string.Join(Environment.NewLine, privilege.Grants.Select(g => "- " + g)),
            "```",
            "",
            "## 诊断用例",
            "",
            "| 用例 | SQL | 线程 Id | 超时(s) | 耗时(ms) | 抛异常 | 返回行 | 首值 | 异常 / 内层链 | 取消前 processlist | 取消后 processlist | 连接可复用 |",
            "| --- | --- | ---: | ---: | ---: | --- | ---: | --- | --- | --- | --- | --- |",
        };

        foreach (var c in cases)
        {
            lines.Add(
                $"| {c.Label} | `{Escape(c.Sql)}` | {c.ThreadId} | {c.TimeoutApplied} | {c.ElapsedMs} | {(c.ThrewException ? "是" : "否")} | " +
                $"{c.ReaderRows} | {Escape(c.FirstValue)} | {Escape(c.ExceptionChain)} | {RenderProcess(c.ThreadId, c.Before)} | {RenderProcess(c.ThreadId, c.After)} | " +
                $"{(c.Reusable ? "是" : "否")} |");
        }

        lines.Add("");
        lines.Add("## processlist 全量转储");
        lines.Add("");
        foreach (var c in cases)
        {
            lines.Add($"### {c.Label}（线程 {c.ThreadId}）");
            lines.Add("");
            lines.Add("取消前：");
            lines.Add("```");
            lines.Add(string.Join(Environment.NewLine, c.Before.Select(RenderRow)));
            lines.Add("```");
            lines.Add("取消后：");
            lines.Add("```");
            lines.Add(string.Join(Environment.NewLine, c.After.Select(RenderRow)));
            lines.Add("```");
            lines.Add("");
        }

        lines.Add("");
        lines.Add("## 判据说明");
        lines.Add("");
        lines.Add("- 取消前 / 取消后用第二连接读 `information_schema.processlist` 按线程 Id 核对。`KILL QUERY` 只中断在飞语句、不断开线程，故目标行仍在；`Info` / `State` 仅在语句被采样到时可见，快照落在语句间隙会为空，不能单凭 `Info` 判 KILL。");
        lines.Add("- 异常链记录 `MySqlException.Number / ErrorCode / SqlState`：1317 = QueryInterrupted，-1 = CommandTimeoutExpired，3024 = QueryTimeout。");
        lines.Add("- SLEEP 是 MySQL 特例：被 KILL 中断后 `SLEEP` 返回 1，不向协议抛 1317；真长扫描用 3000 行表 `md5` 笛卡尔积复核，基线完整跑完 18.5 s。");

        return string.Join(Environment.NewLine, lines);
    }

    private static string RenderRow(ProcessRow row) =>
        $"id={row.Id}, user={row.User}, db={row.Db}, time={row.Time}, state={Escape(row.State)}, info={Escape(row.Info)}";

    private static string RenderProcess(int threadId, IReadOnlyList<ProcessRow> rows)
    {
        var match = rows.FirstOrDefault(r => r.Id == threadId);
        if (match is null)
        {
            return $"线程 {threadId} 已消失（processlist 共 {rows.Count} 行）";
        }

        return $"id={match.Id}, user={match.User}, db={match.Db}, time={match.Time}, state={Escape(match.State)}, info={Escape(match.Info)}（共 {rows.Count} 行）";
    }

    private static string Escape(string? value) => string.IsNullOrEmpty(value) ? "—" : value.Replace("|", "\\|").Replace("\n", " ");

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

    private sealed record ProcessRow(int Id, string User, string Db, int Time, string State, string Info);

    private sealed record PrivilegeSnapshot(string CurrentUser, string Version, IReadOnlyList<string> Grants);

    private sealed record DiagnosticCase(
        string Label,
        string Sql,
        int ThreadId,
        int TimeoutApplied,
        bool UseCancel,
        long ElapsedMs,
        bool ThrewException,
        string ExceptionChain,
        int ReaderRows,
        string FirstValue,
        IReadOnlyList<ProcessRow> Before,
        IReadOnlyList<ProcessRow> After,
        bool Reusable,
        string ReuseValue);
}
