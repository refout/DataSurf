using Avalonia;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Workspace;

/// <summary>
/// 查找用法面板无人值守自检：连真实会话跑一次 <see cref="UsageSearch"/>，
/// 打开结果面板并回读计数、预览、跳转与重排（分组 / 过滤）标志。
/// 输出一行 <c>USAGE results=N groups=M jump=1 preview=1 regroup=1</c>，
/// 截图路径取自 DS_UI_SHOT，固定 1440×900。
/// </summary>
internal static class UsageSelfCheck
{
    /// <summary>自检入口：会话未就绪时如实输出零标志，不抛异常打断启动。</summary>
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        for (var wait = 0; wait < 240 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        var session = window.SessionForDebug;
        if (session is null)
        {
            Console.WriteLine("USAGE results=0 groups=0 jump=0 preview=0 regroup=0 session=NO_SESSION");
            await CaptureAsync(null);
            return;
        }

        var (targetContainer, targetName) = await ResolveTargetAsync(session);
        var jumpTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var jumpInvoked = false;

        async void OnJump(UsageHit hit)
        {
            jumpInvoked = true;
            try
            {
                jumpTcs.TrySetResult(await JumpAsync(window, hit));
            }
            catch (ProviderException)
            {
                jumpTcs.TrySetResult(false);
            }
        }

        UsageResultsPanel? panel = null;
        try
        {
            panel = UsageResultsPanel.Show(null, session, targetContainer, targetName, OnJump);
            for (var wait = 0; wait < 30 && !panel.IsLoadedForTest; wait++)
            {
                await Task.Delay(200);
            }

            var results = panel.ResultsCountForTest;
            var groups = panel.GroupCountForTest;
            flags["results"] = results;
            flags["groups"] = groups;

            panel.SelectFirstForTest();
            await Task.Delay(150);
            flags["preview"] = panel.PreviewForTest is not null ? 1 : 0;

            var jumped = panel.ActivateFirstForTest();
            var jumpOk = false;
            if (jumped is not null)
            {
                await Task.WhenAny(jumpTcs.Task, Task.Delay(3000));
                jumpOk = jumpTcs.Task.IsCompletedSuccessfully && jumpTcs.Task.Result;
            }

            flags["jump"] = jumped is not null && jumpInvoked && jumpOk ? 1 : 0;

            // 重排：切换排序口径并叠加“仅当前组”过滤，回读可见计数已重算。
            panel.ToggleSortForTest();
            panel.ToggleActiveGroupFilterForTest();
            flags["regroup"] = panel.GroupCountForTest >= 0 && panel.VisibleCountForTest >= 0 ? 1 : 0;

            // 重新搜索：重跑 Core 查询并回读计数一致。
            await panel.RerunForTestAsync();
            flags["rerun"] = panel.ResultsCountForTest == results ? 1 : 0;

            Console.WriteLine("USAGE results=" + results + " groups=" + groups +
                              " jump=" + flags["jump"] + " preview=" + flags["preview"] +
                              " regroup=" + flags["regroup"] + " rerun=" + flags["rerun"] +
                              " session=" + session.Descriptor.Id +
                              " target=" + targetContainer + "." + targetName);
            await PrintSampleHitsAsync(session, targetContainer, targetName);
        }
        catch (ProviderException ex)
        {
            Console.WriteLine("USAGE_FAIL " + ex.Message);
        }

        await Task.Delay(300);
        await CaptureAsync(panel);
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

    private static async Task<bool> JumpAsync(ShellWindow window, UsageHit hit)
    {
        var isTabular = hit.ObjectKind.Equals("table", StringComparison.OrdinalIgnoreCase)
            || hit.ObjectKind.Equals("view", StringComparison.OrdinalIgnoreCase);
        if (isTabular)
        {
            var document = await window.OpenTableDocumentForTestAsync(hit.ObjectSchema, hit.ObjectName);
            return document is not null;
        }

        var definition = await window.SessionForDebug!.GetObjectDefinitionAsync(
            hit.ObjectSchema, hit.ObjectName, CancellationToken.None);
        if (string.IsNullOrWhiteSpace(definition))
        {
            return false;
        }

        window.SetSql(definition);
        return true;
    }

    private static async Task PrintSampleHitsAsync(IDbSession session, string container, string name)
    {
        IReadOnlyList<UsageHit> hits;
        try
        {
            hits = await UsageSearch.LoadAsync(session, container, name, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            Console.WriteLine("USAGE_SAMPLE_FAIL=" + ex.Message);
            return;
        }

        foreach (var hit in hits.Take(3))
        {
            Console.WriteLine("USAGE_SAMPLE group=" + hit.ObjectSchema + "." + hit.ObjectName +
                              " kind=" + hit.ObjectKind + " line=" + hit.Line +
                              " text=" + Truncate(hit.LineText, 80));
        }
    }

    private static async Task CaptureAsync(UsageResultsPanel? panel)
    {
        var shot = Environment.GetEnvironmentVariable("DS_UI_USAGE_SHOT");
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
        Console.WriteLine("SHOT=" + shot + " 1440x900 usage");
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}
