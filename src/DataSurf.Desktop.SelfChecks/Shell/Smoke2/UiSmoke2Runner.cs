using System.Diagnostics;
using System.Globalization;
using System.Text;
using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.SelfChecks.Shell.Smoke2;

/// <summary>
/// SMOKE2 全链路回归主控（DS_UI_SMOKE2=1）：把现有 10 步冒烟扩成覆盖已合并功能的
/// ≥30 步端到端闸门。每步输出 <c>SMOKE2 step=&lt;n&gt; name=&lt;x&gt; ok=&lt;0|1&gt; ms=&lt;n&gt;</c>，
/// 失败落原因与截图，末行汇总 <c>SMOKE2 total=N pass=M fail=K</c>。只做驱动与断言，不改业务行为。
/// </summary>
internal static class UiSmoke2Runner
{
    private const string ProbeTable = "ds_smoke2_probe";

    /// <summary>跑完全部步骤，返回失败步数；非 0 时调度侧把自检判为失败。</summary>
    public static async Task<int> RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var provider = NormalizeProvider(Environment.GetEnvironmentVariable("DS_PROVIDER") ?? "postgres");
        var outDir = Environment.GetEnvironmentVariable("DS_UI_SMOKE2_OUT");
        if (string.IsNullOrWhiteSpace(outDir))
        {
            outDir = Path.Combine(
                "artifacts", "ui-smoke2", DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture));
        }

        Directory.CreateDirectory(outDir);
        var connection = Environment.GetEnvironmentVariable("DS_CONN");
        if (string.IsNullOrWhiteSpace(connection))
        {
            connection = DefaultConnection(provider);
        }

        var context = new Smoke2Context(window, provider, connection, outDir);

        var steps = new (string Name, Func<Smoke2Context, Task<(bool Ok, string Detail)>> Run)[]
        {
            ("shell-ready", UiSmoke2Steps.ShellReadyAsync),
            ("connect-ok", UiSmoke2Steps.ConnectOkAsync),
            ("connect-fail", UiSmoke2Steps.ConnectFailAsync),
            ("dialog-fields", UiSmoke2Steps.DialogFieldsAsync),
            ("tree-refresh", UiSmoke2Steps.TreeRefreshAsync),
            ("tree-search", UiSmoke2Steps.TreeSearchAsync),
            ("tree-menu", UiSmoke2Steps.TreeMenuAsync),
            ("ddl-preview", UiSmoke2Steps.DdlPreviewAsync),
            ("dependency", UiSmoke2Steps.DependencyAsync),
            ("er-diagram", UiSmoke2Steps.ErDiagramAsync),
            ("open-table", UiSmoke2Steps.OpenTableAsync),
            ("grid-sort", UiSmoke2Steps.GridSortAsync),
            ("grid-filter", UiSmoke2Steps.GridFilterAsync),
            ("grid-select", UiSmoke2Steps.GridSelectAsync),
            ("grid-edit", UiSmoke2Steps.GridEditAsync),
            ("value-editor", UiSmoke2Steps.ValueEditorAsync),
            ("transpose", UiSmoke2Steps.TransposeAsync),
            ("aggregate", UiSmoke2Steps.AggregateAsync),
            ("export-csv", UiSmoke2Steps.ExportCsvAsync),
            ("export-json", UiSmoke2Steps.ExportJsonAsync),
            ("export-xlsx", UiSmoke2Steps.ExportXlsxAsync),
            ("console-execute", UiSmoke2Steps.ConsoleExecuteAsync),
            ("console-plan", UiSmoke2Steps.ConsolePlanAsync),
            ("console-params", UiSmoke2Steps.ConsoleParamsAsync),
            ("tx-commit", UiSmoke2Steps.TxCommitAsync),
            ("tx-rollback", UiSmoke2Steps.TxRollbackAsync),
            ("history", UiSmoke2Steps.HistoryAsync),
            ("format-sql", UiSmoke2Steps.FormatSqlAsync),
            ("split-stmts", UiSmoke2Steps.SplitStmtsAsync),
            ("settings-persist", UiSmoke2Steps.SettingsPersistAsync),
            ("keymap-conflict", UiSmoke2Steps.KeymapConflictAsync),
            ("settings-reset", UiSmoke2Steps.SettingsResetAsync),
            ("language-switch", UiSmoke2Steps.LanguageSwitchAsync),
            ("help-shortcuts", UiSmoke2Steps.HelpShortcutsAsync),
            ("close-all", UiSmoke2Steps.CloseAllAsync),
        };

        var lines = new List<string>();
        var defects = new List<string>();
        var pass = 0;
        var fail = 0;
        for (var index = 0; index < steps.Length; index++)
        {
            var (name, run) = steps[index];
            var watch = Stopwatch.StartNew();
            (bool Ok, string Detail) result;
            try
            {
                result = await run(context);
            }
            catch (Exception ex)
            {
                var inner = ex.InnerException?.Message;
                result = (false, "EX=" + ex.GetType().Name + ":" + ex.Message
                    + (string.IsNullOrWhiteSpace(inner) ? string.Empty : " | inner=" + inner));
            }

            watch.Stop();
            if (result.Ok)
            {
                pass++;
            }
            else
            {
                fail++;
                defects.Add(name + " :: " + result.Detail);
                Shoot(context.OutDir, name, window, "error");
            }

            var line = "SMOKE2 step=" + (index + 1) + " name=" + name
                     + " ok=" + (result.Ok ? 1 : 0) + " ms=" + watch.ElapsedMilliseconds
                     + " detail=" + result.Detail;
            Console.WriteLine(line);
            lines.Add(line);
        }

        var summary = "SMOKE2 total=" + steps.Length + " pass=" + pass + " fail=" + fail
                    + " provider=" + context.Provider;
        Console.WriteLine(summary);
        lines.Add(summary);
        lines.Add(string.Empty);
        lines.Add("缺陷清单：");
        foreach (var defect in defects)
        {
            lines.Add("- " + defect);
        }

        File.WriteAllLines(Path.Combine(context.OutDir, "smoke2-result.txt"), lines, Encoding.UTF8);
        return fail;
    }

    /// <summary>
    /// 探针前置预置：在主会话打开前，用临时会话到系统目录确保探针库/schema 存在。
    /// 幂等：已存在则不报错；SQLite 走临时文件库、PG 沿用既有 demo schema，均无需预置。
    /// </summary>
    internal static async Task EnsureProbeAsync(Smoke2Context context)
    {
        switch (context.Provider)
        {
            case "mysql":
                await BootstrapAsync(context, StripDatabase(context.Connection),
                    "create database if not exists datasurf_probe character set utf8mb4");
                break;
            case "sqlserver":
                await BootstrapAsync(context, ReplaceDatabase(context.Connection, "master"),
                    "if db_id('datasurf_probe') is null create database datasurf_probe");
                break;
            default:
                return;
        }
    }

    private static async Task BootstrapAsync(Smoke2Context context, string bootstrapConnection, string statement)
    {
        var profile = new ConnectionProfile(context.Provider, "smoke2-bootstrap", bootstrapConnection);
        await using var session = await context.Window.OpenDemoSessionForTestAsync(profile);
        await session.ExecuteAsync(statement, CancellationToken.None);
    }

    /// <summary>从连接串里去掉 Database 段，用于连到服务器本身建库。</summary>
    private static string StripDatabase(string connection) =>
        ReplaceDatabase(connection, null);

    /// <summary>把连接串里的 Database 段换成指定库；<paramref name="database"/> 为 null 时移除该段。</summary>
    private static string ReplaceDatabase(string connection, string? database)
    {
        var kept = new List<string>();
        foreach (var part in connection.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            if (pair[0].Trim().Equals("Database", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            kept.Add(part);
        }

        if (!string.IsNullOrWhiteSpace(database))
        {
            kept.Add("Database=" + database);
        }

        return string.Join(";", kept);
    }

    /// <summary>确保主会话已连上探针库；连不上返回 null，由各步如实判 FAIL。</summary>
    internal static async Task<IDbSession?> EnsureSessionAsync(Smoke2Context context)
    {
        if (context.Window.SessionForDebug is { } existing)
        {
            // 守卫：外壳当前会话的 provider 必须与本次冒烟目标一致；被别的启动路径换成别的库时，
            // 重连到目标 provider，后续步骤不再沿用错会话（错会话本身是业务缺陷，记入报告）。
            if (existing.Descriptor.Id.Equals(context.Provider, StringComparison.OrdinalIgnoreCase))
            {
                return existing;
            }
        }

        await context.Window.DebugConnectForTestAsync(context.Provider, context.Connection);
        for (var wait = 0; wait < 60 && context.Window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        return context.Window.SessionForDebug;
    }

    /// <summary>重建探针表，给排序/筛选/编辑/事务步骤提供稳定行数。</summary>
    internal static async Task SeedProbeAsync(IDbSession session, string schema)
    {
        var dialect = session.Dialect;
        var provider = dialect.Id;
        var qualified = Qualified(dialect, schema, ProbeTable);
        await session.ExecuteAsync("drop table if exists " + qualified, CancellationToken.None);

        var labelType = provider switch
        {
            "sqlserver" => "nvarchar(50)",
            "sqlite" => "text",
            _ => "varchar(50)",
        };
        var idType = provider == "sqlite" ? "integer" : "int";
        await session.ExecuteAsync(
            "create table " + qualified + "(id " + idType + " primary key, label " + labelType + ")",
            CancellationToken.None);
        await session.ExecuteAsync(
            "insert into " + qualified + " values (1,'alpha'),(2,'beta'),(3,'gamma'),(4,'delta')",
            CancellationToken.None);
    }

    internal static async Task<string> ScalarAsync(IDbSession session, string sql)
    {
        var result = await session.ExecuteAsync(sql, CancellationToken.None);
        return result.Rows.Count == 0 || result.Rows[0].Length == 0
            ? string.Empty
            : Convert.ToString(result.Rows[0][0], CultureInfo.InvariantCulture) ?? string.Empty;
    }

    internal static string Qualified(ISqlDialect dialect, string schema, string table)
    {
        if (string.IsNullOrEmpty(schema) || dialect.Id.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
        {
            return dialect.Quote(table);
        }

        return dialect.Quote(schema) + "." + dialect.Quote(table);
    }

    /// <summary>解析当前容器/schema；SQLite 无 schema 概念，置空让限定名退化为裸表名。</summary>
    internal static async Task<string> ResolveSchemaAsync(IDbSession session, string provider)
    {
        if (provider.Equals("sqlite", StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        var containers = await session.GetContainersAsync(CancellationToken.None);
        return containers.FirstOrDefault()?.Name ?? string.Empty;
    }

    internal static string ProbeTableName => ProbeTable;

    internal static void Shoot(string outDir, string step, Control? target, string kind)
    {
        UiSmokeCapture.Png(target, Path.Combine(outDir, step + "-" + kind + ".png"), step + ":" + kind);
    }

    internal static void ShootFinal(string outDir, string step, Control? target, bool ok)
    {
        Shoot(outDir, step, target, "after");
        Shoot(outDir, step, target, ok ? "edge" : "error");
    }

    private static string NormalizeProvider(string provider) => provider.ToLowerInvariant() switch
    {
        "mssql" => "sqlserver",
        _ => provider,
    };

    private static string DefaultConnection(string provider) => provider switch
    {
        "mysql" => "Server=10.0.0.10;Port=33306;Database=datasurf_probe;User ID=root;Password=88888888;SslMode=None;AllowPublicKeyRetrieval=true;Connection Timeout=15",
        "sqlserver" => "Server=10.0.0.10,31433;Database=datasurf_probe;User ID=sa;Password=DataSurf2026x;Encrypt=Optional;TrustServerCertificate=True;Connect Timeout=15",
        "sqlite" => "Data Source=" + Path.Combine(Path.GetTempPath(), "ds-smoke2-" + Guid.NewGuid().ToString("N")[..8] + ".db"),
        _ => "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe",
    };

}

/// <summary>SMOKE2 步骤间共享的上下文：窗口、provider、连接串与产物目录。</summary>
internal sealed class Smoke2Context
{
    public Smoke2Context(ShellWindow window, string provider, string connection, string outDir)
    {
        Window = window;
        Provider = provider;
        Connection = connection;
        OutDir = outDir;
    }

    public ShellWindow Window { get; }

    public string Provider { get; }

    public string Connection { get; }

    public string OutDir { get; }

    /// <summary>连接成功后由步骤回填：当前会话。</summary>
    public IDbSession? Session { get; set; }

    /// <summary>连接成功后由步骤回填：当前 schema/容器。</summary>
    public string Schema { get; set; } = string.Empty;
}
