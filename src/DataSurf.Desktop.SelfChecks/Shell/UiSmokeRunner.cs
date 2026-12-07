using System.Globalization;
using System.Text;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.SelfChecks.Shell;

/// <summary>
/// UI 冒烟主控：按固定顺序跑十个界面步骤，每步输出一行
/// <c>SMOKE step=&lt;name&gt; ok=&lt;0/1&gt; detail=...</c>，截图落产物目录，
/// 最后汇总 <c>SMOKE total=N pass=M fail=K</c>。只做驱动与断言，不改业务行为。
/// </summary>
internal static class UiSmokeRunner
{
    private const string ProbeName = "ds-smoke-pg";
    private const string ProbeTable = "ds_smoke_probe";
    private const string ProbeSchema = "public";

    private static readonly string DefaultPg =
        "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe";

    /// <summary>跑完全部步骤，返回失败步数；非 0 时调度侧把自检判为失败。</summary>
    public static async Task<int> RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var outDir = Environment.GetEnvironmentVariable("DS_UI_SMOKE_OUT");
        if (string.IsNullOrWhiteSpace(outDir))
        {
            outDir = Path.Combine("artifacts", "ui-smoke", DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture));
        }

        Directory.CreateDirectory(outDir);
        var pgConnection = Environment.GetEnvironmentVariable("DS_SMOKE_PG") ?? DefaultPg;

        var steps = new (string Name, Func<Task<(bool Ok, string Detail)>> Run)[]
        {
            ("connect", () => UiSmokeSteps.ConnectAsync(window, outDir, pgConnection)),
            ("connect-fail", () => UiSmokeSteps.ConnectFailAsync(window, outDir)),
            ("tree", () => UiSmokeSteps.TreeAsync(window, outDir)),
            ("open-table", () => UiSmokeSteps.OpenTableAsync(window, outDir)),
            ("grid-sort", () => UiSmokeSteps.GridSortAsync(window, outDir)),
            ("grid-filter", () => UiSmokeSteps.GridFilterAsync(window, outDir)),
            ("grid-edit", () => UiSmokeSteps.GridEditAsync(window, outDir)),
            ("settings", () => UiSmokeSteps.SettingsAsync(window, outDir)),
            ("console", () => UiSmokeSteps.ConsoleAsync(window, outDir)),
            ("error", () => UiSmokeSteps.ErrorAsync(window, outDir)),
        };

        var lines = new List<string>();
        var pass = 0;
        var fail = 0;
        foreach (var (name, run) in steps)
        {
            (bool Ok, string Detail) result;
            try
            {
                result = await run();
            }
            catch (Exception ex)
            {
                result = (false, "EX=" + ex.GetType().Name + ":" + ex.Message);
            }

            if (result.Ok)
            {
                pass++;
            }
            else
            {
                fail++;
            }

            var line = "SMOKE step=" + name + " ok=" + (result.Ok ? 1 : 0) + " detail=" + result.Detail;
            Console.WriteLine(line);
            lines.Add(line);
        }

        var summary = "SMOKE total=" + steps.Length + " pass=" + pass + " fail=" + fail;
        Console.WriteLine(summary);
        lines.Add(summary);
        File.WriteAllLines(Path.Combine(outDir, "smoke-result.txt"), lines, Encoding.UTF8);

        UiSmokeSteps.Cleanup();
        return fail;
    }

    /// <summary>确保主会话已连上探针库；连不上返回 null，由各步如实判 FAIL。</summary>
    internal static async Task<IDbSession?> EnsureSessionAsync(ShellWindow window, string pgConnection)
    {
        if (window.SessionForDebug is { } existing)
        {
            return existing;
        }

        await window.DebugConnectForTestAsync("postgres", pgConnection);
        for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        return window.SessionForDebug;
    }

    /// <summary>重建探针表，给排序/筛选/编辑/控制台步骤提供稳定行数。</summary>
    internal static async Task SeedProbeAsync(IDbSession session)
    {
        await session.ExecuteAsync("drop table if exists " + ProbeTable, CancellationToken.None);
        await session.ExecuteAsync(
            "create table " + ProbeTable + "(id int primary key, label varchar(50))",
            CancellationToken.None);
        await session.ExecuteAsync(
            "insert into " + ProbeTable + " values (1,'alpha'),(2,'beta'),(3,'gamma'),(4,'delta')",
            CancellationToken.None);
    }

    internal static async Task<string> ScalarAsync(IDbSession session, string sql)
    {
        var result = await session.ExecuteAsync(sql, CancellationToken.None);
        return result.Rows.Count == 0 || result.Rows[0].Length == 0
            ? string.Empty
            : Convert.ToString(result.Rows[0][0], CultureInfo.InvariantCulture) ?? string.Empty;
    }

    internal static void Shoot(string outDir, string step, Avalonia.Controls.Control? target, string kind)
    {
        UiSmokeCapture.Png(target, Path.Combine(outDir, step + "-" + kind + ".png"), step + ":" + kind);
    }

    /// <summary>收尾三张：after 为动作后状态；通过补 edge，失败补 error。</summary>
    internal static void ShootFinal(string outDir, string step, Avalonia.Controls.Control? target, bool ok)
    {
        Shoot(outDir, step, target, "after");
        Shoot(outDir, step, target, ok ? "edge" : "error");
    }

    internal static string ProbeTableName => ProbeTable;

    internal static string ProbeSchemaName => ProbeSchema;

    internal static string ProbeConnectionName => ProbeName;
}
