using DataSurf.Abstractions;
using DataSurf.Agent;
using DataSurf.Core;
using DataSurf.Desktop;
using DataSurf.Providers.Postgres;
using DataSurf.Providers.Redis;
using DataSurf.Providers.Sqlite;

namespace DataSurf;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var factories = new IProviderFactory[]
        {
            new PostgresProviderFactory(),
            new SqliteProviderFactory(),
            new RedisProviderFactory()
        };

        var mode = args.Length == 0 ? "desktop" : args[0].ToLowerInvariant();
        var rest = args.Length <= 1 ? Array.Empty<string>() : args[1..];

        await using var host = new SessionHost(factories);

        switch (mode)
        {
            case "cli":
                return await CliRunner.RunAsync(rest, host, CancellationToken.None);

            case "selftest":
                return await RunSelfTestAsync(host, CancellationToken.None);

            case "mcp":
                Console.Error.WriteLine("MCP 入口尚未接入，按 F11 在智能体里程碑实现。");
                return 2;

            case "desktop":
                return DesktopShell.Run(host);

            default:
                Console.Error.WriteLine("未知模式：" + mode);
                Console.Error.WriteLine("可用模式：desktop、cli、mcp、selftest");
                return 2;
        }
    }

    /// <summary>
    /// 冒烟自检：用环境变量给的连接跑 ping 与一条查询，供 AOT 产物在 CI 里断言。
    /// </summary>
    private static async Task<int> RunSelfTestAsync(SessionHost host, CancellationToken cancellationToken)
    {
        var providerId = Environment.GetEnvironmentVariable("DS_PROVIDER") ?? "postgres";
        var connectionString = Environment.GetEnvironmentVariable("DS_CONN");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Console.Error.WriteLine("DS_CONN 未设置");
            return 2;
        }

        var failed = 0;
        try
        {
            await using var session = await host.OpenAsync(
                new ConnectionProfile(providerId, "selftest", connectionString),
                cancellationToken);

            await session.PingAsync(cancellationToken);
            Console.WriteLine("PASS ping (" + session.Descriptor.Id + ")");

            var pipeline = new ExecutionPipeline();
            var outcome = await pipeline.RunAsync(session, "select 1 as one", cancellationToken);
            var value = outcome.Result.Rows.Count > 0 ? outcome.Result.Rows[0][0] : null;
            var ok = Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture) == 1;
            Console.WriteLine((ok ? "PASS " : "FAIL ") + "query (value=" + value + ")");
            if (!ok)
            {
                failed++;
            }

            var containers = await session.GetContainersAsync(cancellationToken);
            Console.WriteLine("PASS containers (" + containers.Count + ")");
        }
        catch (Exception ex)
        {
            Console.WriteLine("FAIL selftest (" + ex.GetType().Name + ": " + ex.Message + ")");
            failed++;
        }

        Console.WriteLine(failed == 0 ? "DS_SELFTEST=PASS" : "DS_SELFTEST=FAIL failed=" + failed);
        return failed == 0 ? 0 : 1;
    }
}
