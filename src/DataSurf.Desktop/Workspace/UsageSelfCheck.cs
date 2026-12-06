using System.Text;
using Avalonia;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;
using DataSurf.Core.Schema;
using ShellWindow = DataSurf.Desktop.Shell.Chrome.ShellWindow;

namespace DataSurf.Desktop.Workspace;

/// <summary>
/// 查找用法面板 B4 批次无人值守自检：连真实会话跑一次 <see cref="UsageSearch"/>，
/// 打开结果面板回读五条过滤开关、九种分组口径、排除 / 包含 / 移除与最近查找计数，
/// 并验证分组 / 过滤选择能写回 <see cref="DataSurf.Core.Settings.UiSettings"/>。
/// 输出一行 <c>USAGE2 ...</c>，截图路径取自 DS_UI_USAGE2_SHOT（沿用 DS_UI_SHOT）。
/// </summary>
internal static class UsageSelfCheck
{
    /// <summary>自检入口：会话未就绪时如实输出零标志，不抛异常打断启动。</summary>
    public static Task RunAsync2(ShellWindow window) => RunCoreAsync(window);

    private static async Task RunCoreAsync(ShellWindow window)
    {
        Console.OutputEncoding = Encoding.UTF8;

        for (var wait = 0; wait < 240 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        var session = window.SessionForDebug;
        if (session is null)
        {
            Console.WriteLine("USAGE2 results=0 visible=0 filtered=0 groups=0 depth=0 session=NO_SESSION");
            return;
        }

        var (targetContainer, targetName) = await ResolveTargetAsync(session);
        var settings = window.SettingsForTest;
        var original = (
            settings.UsageFilterComments,
            settings.UsageFilterGeneratedCode,
            settings.UsageFilterImports,
            settings.UsageFilterReadAccess,
            settings.UsageFilterWriteAccess,
            settings.UsageGrouping,
            settings.UsageRecent.ToList());

        IReadOnlyList<UsageHit> rawHits;
        try
        {
            rawHits = await UsageSearch.LoadAsync(session, targetContainer, targetName, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            Console.WriteLine("USAGE2_FAIL " + ex.Message);
            return;
        }

        var catComments = rawHits.Count(static hit => hit.IsComment);
        var catGenerated = rawHits.Count(static hit => hit.IsGenerated);
        var catImports = rawHits.Count(static hit => hit.IsImport);
        var catReads = rawHits.Count(static hit => hit.Access == "read");
        var catWrites = rawHits.Count(static hit => hit.Access == "write");

        UsageResultsPanel? panel = null;
        try
        {
            panel = UsageResultsPanel.Show(null, session, targetContainer, targetName, OnJump, window.SettingsForTest);
            for (var wait = 0; wait < 30 && !panel.IsLoadedForTest; wait++)
            {
                await Task.Delay(200);
            }

            var results = panel.ResultsCountForTest;
            var visible = panel.VisibleCountForTest;
            var filtered = panel.FilteredCountForTest;
            var groups = panel.GroupCountForTest;
            var depth = panel.TreeDepthForTest;

            // 五条过滤逐条关闭并回读可见计数，随后恢复打开。
            var commentsOff = ToggleFilter(panel, UsageFilterKind.Comments, false);
            panel.SetFilterForTest(UsageFilterKind.Comments, true);
            var generatedOff = ToggleFilter(panel, UsageFilterKind.GeneratedCode, false);
            panel.SetFilterForTest(UsageFilterKind.GeneratedCode, true);
            var importsOff = ToggleFilter(panel, UsageFilterKind.Imports, false);
            panel.SetFilterForTest(UsageFilterKind.Imports, true);
            var readOff = ToggleFilter(panel, UsageFilterKind.ReadAccess, false);
            panel.SetFilterForTest(UsageFilterKind.ReadAccess, true);
            var writeOff = ToggleFilter(panel, UsageFilterKind.WriteAccess, false);
            panel.SetFilterForTest(UsageFilterKind.WriteAccess, true);

            // 分组口径抽样：目录 / 用法类型 / 折叠模块三种树形态。
            panel.SetGroupingForTest(UsageGroupingMode.Directory);
            var dirGroups = panel.GroupCountForTest;
            var dirDepth = panel.TreeDepthForTest;
            panel.SetGroupingForTest(UsageGroupingMode.UsageType);
            var typeGroups = panel.GroupCountForTest;
            panel.SetGroupingForTest(UsageGroupingMode.FlattenModules);
            var flatDepth = panel.TreeDepthForTest;
            panel.SetGroupingForTest(UsageGroupingMode.Object);

            // 结果操作：排除 → 计数下降；包含 → 恢复；移除 → 再降；重跑 → 回到基线。
            panel.SelectFirstForTest();
            panel.ExcludeSelectedForTest();
            var afterExclude = panel.VisibleCountForTest;
            panel.IncludeSelectedForTest();
            var afterInclude = panel.VisibleCountForTest;
            panel.SelectFirstForTest();
            panel.RemoveSelectedForTest();
            var afterRemove = panel.VisibleCountForTest;
            await panel.RerunForTestAsync();
            var afterRerun = panel.VisibleCountForTest;

            var recent = panel.RecentCountForTest;

            // 持久化：切到“按模块”分组并落盘，回读设置里的分组口径一致。
            panel.SetGroupingForTest(UsageGroupingMode.Module);
            panel.PersistSettingsForTest();
            var persistedGrouping = panel.SettingsForTest.UsageGrouping;
            var persistOk = persistedGrouping.Equals("Module", StringComparison.Ordinal) ? 1 : 0;

            Console.WriteLine(
                "USAGE2 results=" + results +
                " visible=" + visible +
                " filtered=" + filtered +
                " groups=" + groups +
                " depth=" + depth +
                " catComments=" + catComments +
                " catGenerated=" + catGenerated +
                " catImports=" + catImports +
                " catReads=" + catReads +
                " catWrites=" + catWrites +
                " commentsOff=" + commentsOff +
                " generatedOff=" + generatedOff +
                " importsOff=" + importsOff +
                " readOff=" + readOff +
                " writeOff=" + writeOff +
                " dirGroups=" + dirGroups +
                " dirDepth=" + dirDepth +
                " typeGroups=" + typeGroups +
                " flatDepth=" + flatDepth +
                " exclude=" + afterExclude +
                " include=" + afterInclude +
                " remove=" + afterRemove +
                " rerun=" + afterRerun +
                " recent=" + recent +
                " persist=" + persistOk +
                " target=" + targetContainer + "." + targetName);

            PrintSampleHits(rawHits);
        }
        catch (ProviderException ex)
        {
            Console.WriteLine("USAGE2_FAIL " + ex.Message);
        }

        // 自检改动的过滤 / 分组 / 最近查找全部还原，不污染真实 ui.json。
        settings.UsageFilterComments = original.Item1;
        settings.UsageFilterGeneratedCode = original.Item2;
        settings.UsageFilterImports = original.Item3;
        settings.UsageFilterReadAccess = original.Item4;
        settings.UsageFilterWriteAccess = original.Item5;
        settings.UsageGrouping = original.Item6;
        settings.UsageRecent = original.Item7;
        settings.Save();

        await Task.Delay(300);
        await CaptureAsync(panel);
    }

    private static int ToggleFilter(UsageResultsPanel panel, UsageFilterKind kind, bool value)
    {
        panel.SetFilterForTest(kind, value);
        return panel.VisibleCountForTest;
    }

    private static void OnJump(UsageHit hit)
    {
        // 自检不经过外壳跳转，命中行由预览面板回读。
        _ = hit;
    }

    private static async Task<(string Container, string Name)> ResolveTargetAsync(IDbSession session)
    {
        var configured = Environment.GetEnvironmentVariable("DS_UI_USAGE_TARGET");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            var parts = configured.Split(':', 2);
            if (parts.Length == 2)
            {
                return (parts[0], parts[1]);
            }
        }

        try
        {
            var containers = await session.GetContainersAsync(CancellationToken.None);
            foreach (var container in containers)
            {
                var objects = await session.GetObjectsAsync(container.Name, CancellationToken.None);
                var table = objects.FirstOrDefault(static item =>
                    item.Kind.Equals("table", StringComparison.OrdinalIgnoreCase));
                if (table is not null)
                {
                    return (table.Schema, table.Name);
                }

                if (objects.Count > 0)
                {
                    return (objects[0].Schema, objects[0].Name);
                }
            }
        }
        catch (ProviderException)
        {
            // 枚举失败后回退到探针默认表名。
        }

        return ("public", "demo_customer");
    }

    private static void PrintSampleHits(IReadOnlyList<UsageHit> hits)
    {
        foreach (var hit in hits.Take(3))
        {
            Console.WriteLine(
                "USAGE2_SAMPLE group=" + hit.ObjectSchema + "." + hit.ObjectName +
                " kind=" + hit.ObjectKind +
                " access=" + hit.Access +
                " comment=" + (hit.IsComment ? 1 : 0) +
                " import=" + (hit.IsImport ? 1 : 0) +
                " generated=" + (hit.IsGenerated ? 1 : 0) +
                " line=" + hit.Line +
                " text=" + Truncate(hit.LineText, 80));
        }
    }

    private static async Task CaptureAsync(UsageResultsPanel? panel)
    {
        var shot = Environment.GetEnvironmentVariable("DS_UI_USAGE2_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            shot = Environment.GetEnvironmentVariable("DS_UI_SHOT");
        }

        if (string.IsNullOrWhiteSpace(shot) || panel is null)
        {
            return;
        }

        await Task.Delay(500);
        using var bitmap = new RenderTargetBitmap(new PixelSize(1440, 900), new Vector(96, 96));
        bitmap.Render(panel);
        bitmap.Save(shot, PngBitmapEncoderOptions.Default);
        Console.WriteLine("SHOT=" + shot + " 1440x900 usage2");
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}
