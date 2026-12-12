using DataSurf.Abstractions;
using DataSurf.Agent;
using DataSurf.Core;
using DataSurf.Desktop.Diagnostics;
using DataSurf.Desktop.Shell.Chrome;
using DataSurf.Providers.Postgres;
using DataSurf.Providers.MySql;
using DataSurf.Providers.Redis;
using DataSurf.Providers.Sqlite;
#if SQLSERVER_PROVIDER
using DataSurf.Providers.SqlServer;
#endif
#if DEBUG || ENABLE_SELF_CHECKS
using DataSurf.Desktop.SelfChecks.App;
#endif

namespace DataSurf;

internal static class Program
{
    // 桌面模式必须在入口线程起 UI，剪贴板走 OLE 要求这个线程是 STA；
    // 所以 Main 不标 async，只有非界面的模式才转到异步分支。
    [STAThread]
    private static int Main(string[] args)
    {
        var factories = new IProviderFactory[]
        {
            new PostgresProviderFactory(),
            new MySqlProviderFactory(),
#if SQLSERVER_PROVIDER
            new SqlServerProviderFactory(),
#endif
            new SqliteProviderFactory(),
            new RedisProviderFactory()
        };

        var mode = args.Length == 0 ? "desktop" : args[0].ToLowerInvariant();
        var rest = args.Length <= 1 ? Array.Empty<string>() : args[1..];

        // GB18030 等代码页在 .NET 里要显式注册解析器，导入时才能按声明编码读文件
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

        DataSurf.Core.Diagnostics.Log.Initialize();
        DataSurf.Core.Diagnostics.CrashReporter.Hook(mode);
        StartupTrace.Mark("entry");

        if (mode == "desktop")
        {
            var host = new SessionHost(factories);
            StartupTrace.Mark("host_ready");
            try
            {
#if DEBUG || ENABLE_SELF_CHECKS
                return DesktopShell.Run(host, SelfCheckRunner.RunAsync);
#else
                return DesktopShell.Run(host);
#endif
            }
            finally
            {
                host.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }

        return RunCommandAsync(mode, rest, factories).GetAwaiter().GetResult();
    }

    private static async Task<int> RunCommandAsync(string mode, string[] rest, IProviderFactory[] factories)
    {
        await using var host = new SessionHost(factories);

        switch (mode)
        {
            case "cli":
                return await CliRunner.RunAsync(rest, host, CancellationToken.None);

            case "selftest":
                return await RunSelfTestAsync(host, CancellationToken.None);

            case "mcp":
                return await McpEntry.RunAsync(factories);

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
