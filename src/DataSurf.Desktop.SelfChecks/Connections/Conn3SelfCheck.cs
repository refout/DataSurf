using Avalonia;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;
using DataSurf.Core.Actions;
using DataSurf.Core.Connections;

namespace DataSurf.Desktop.SelfChecks.Connections;

/// <summary>
/// B-EMPTY-DEMO / B-LINKED / B-SCRIPTDIR 批次无人值守自检：
/// 门控 DS_UI_CONN3=1 时跑空状态入口、示例库装配、映射持久化与脚本目录分组，
/// 输出 flag 与明细；探针连接、映射与临时动作在收尾一律还原。
/// </summary>
internal static class Conn3SelfCheck
{
    private const string ProbeName = "ds-conn3-probe";
    private const string AggActionId = "act-conn3-agg";
    private const string ExtActionId = "act-conn3-ext";
    private const string GenActionId = "act-conn3-gen";

    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        // 1. 空状态一键入口：5 条 action 对应链接全部挂出。
        var emptyPanel = new EmptyStatePanel();
        flags["empty"] = emptyPanel.LinkCount == EmptyStateLinks.All.Count ? 1 : 0;
        Console.WriteLine("EMPTY_LINKS=" + string.Join(",", emptyPanel.LinkTitles));

        // 2. 内置 SQLite 示例库：建表插样例后回读表名与行数。
        DemoSeedResult? seed = null;
        try
        {
            seed = await DemoSeeder.EnsureSeededAsync(window.OpenDemoSessionForTestAsync, force: true);
            flags["demo"] = seed.Tables.Count > 0 ? 1 : 0;
            Console.WriteLine("DEMO_TABLES=" + string.Join(",", seed.Tables.Select(static table => table.Name + ":" + table.Rows)));
        }
        catch (Exception ex)
        {
            flags["demo"] = 0;
            Console.WriteLine("DEMO_FAIL=" + ex.Message);
        }

        // 3. 链接数据源 / DDL 映射：选源表与目标表、对齐列、预览 DDL 并落盘重载。
        var linkedBefore = LinkedMappingStore.Default.Count;
        string? sourceName = null;
        const string targetName = DemoSeeder.DemoConnectionName;
        try
        {
            sourceName = await EnsureProbeConnectionAsync();
            await EnsureDemoConnectionAsync(seed);

            var panel = new LinkedDataSourcePanel(
                ConnectionStore.Default.List(),
                window.OpenLinkedSessionForTestAsync,
                LinkedMappingStore.Default);
            var sourceTables = await panel.TableNamesForTestAsync(sourceName);
            var targetTables = await panel.TableNamesForTestAsync(targetName);
            if (sourceTables.Length > 0 && targetTables.Length > 0)
            {
                await panel.LoadForTestAsync(sourceName, sourceTables[0], targetName, targetTables[0]);
                await panel.PersistMappingForTestAsync();
            }

            var after = LinkedMappingStore.Default.Count;
            flags["linked"] = panel.MappingRowCount > 0 && after > linkedBefore ? 1 : 0;
            Console.WriteLine("LINKED rows=" + panel.MappingRowCount
                + " same=" + (panel.SameStructureForTest ? 1 : 0)
                + " mappings=" + after);
            Console.WriteLine("LINKED_DDL=" + panel.DdlPreviewForTest.Replace("\r\n", " | ").Replace("\n", " | "));
        }
        catch (Exception ex)
        {
            flags["linked"] = 0;
            Console.WriteLine("LINKED_FAIL=" + ex.Message);
        }

        // 4. 脚本目录导航：把真实动作按聚合器 / 提取器 / 通用分组。
        SeedProbeActions();
        var groups = ScriptDirectoryNavigator.Group(CustomActionStore.Default.List());
        flags["scriptdir"] = groups.Count == 3 ? 1 : 0;
        Console.WriteLine("SCRIPTDIR=" + string.Join(" | ", groups.Select(static group => group.Title + "=" + group.Actions.Count)));

        Console.WriteLine("CONN3 " + string.Join(" ", flags.Select(static kv => kv.Key + "=" + kv.Value)));

        await CaptureAsync(window);
        await CleanupAsync(sourceName);
    }

    private static async Task<string> EnsureProbeConnectionAsync()
    {
        var connectionString = Environment.GetEnvironmentVariable("DS_CONN");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return DemoSeeder.DemoConnectionName;
        }

        var providerId = Environment.GetEnvironmentVariable("DS_PROVIDER") ?? "postgres";
        var existing = ConnectionStore.Default.Find(ProbeName);
        ConnectionStore.Default.Save(
            new SavedConnection(existing?.Id ?? string.Empty, ProbeName, providerId, connectionString),
            databasePassword: null);
        await Task.CompletedTask;
        return ProbeName;
    }

    private static async Task EnsureDemoConnectionAsync(DemoSeedResult? seed)
    {
        seed ??= await DemoSeeder.EnsureSeededAsync(
            profile => SessionHostOpenAsync(profile),
            force: false);
        var existing = ConnectionStore.Default.Find(DemoSeeder.DemoConnectionName);
        ConnectionStore.Default.Save(
            new SavedConnection(
                existing?.Id ?? string.Empty,
                DemoSeeder.DemoConnectionName,
                "sqlite",
                seed.ConnectionString),
            databasePassword: null);
        await Task.CompletedTask;
    }

    private static Task<IDbSession> SessionHostOpenAsync(ConnectionProfile profile)
    {
        if (DataSurf.Desktop.App.Host is null)
        {
            throw new ProviderException(ProviderErrorKind.Unknown, "会话宿主未注入");
        }

        return DataSurf.Desktop.App.Host.OpenAsync(profile, CancellationToken.None);
    }

    private static void SeedProbeActions()
    {
        var store = CustomActionStore.Default;
        store.Save(new CustomAction(
            AggActionId, "聚合订单金额", "按客户汇总订单金额", "connection", null, null, null,
            "select customer_id, sum(amount) from orders group by customer_id"));
        store.Save(new CustomAction(
            ExtActionId, "提取邮箱列", "从文本列抽取邮箱", "connection", null, null, null,
            "提取收件人邮箱地址"));
        store.Save(new CustomAction(
            GenActionId, "通用连通查询", "通用查询脚本", "connection", null, null, null,
            "select 1"));
    }

    private static async Task CleanupAsync(string? sourceName)
    {
        try
        {
            LinkedMappingStore.Default.ClearForConnection(ProbeName);
            LinkedMappingStore.Default.ClearForConnection(DemoSeeder.DemoConnectionName);
            ConnectionStore.Default.Remove(ProbeName);
            ConnectionStore.Default.Remove(DemoSeeder.DemoConnectionName);

            var actionStore = CustomActionStore.Default;
            actionStore.Remove(AggActionId);
            actionStore.Remove(ExtActionId);
            actionStore.Remove(GenActionId);
        }
        catch (Exception ex)
        {
            Console.WriteLine("CLEANUP_WARN=" + ex.Message);
        }

        if (sourceName is not null && !sourceName.Equals(ProbeName, StringComparison.OrdinalIgnoreCase))
        {
            await Task.CompletedTask;
        }
    }

    private static async Task CaptureAsync(ShellWindow window)
    {
        var shot = Environment.GetEnvironmentVariable("DS_UI_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        await Task.Delay(400);
        using var bitmap = new RenderTargetBitmap(new PixelSize(1440, 900), new Vector(96, 96));
        bitmap.Render(window);
        bitmap.Save(shot, PngBitmapEncoderOptions.Default);
        Console.WriteLine("SHOT=" + shot + " 1440x900 conn3");
    }
}
