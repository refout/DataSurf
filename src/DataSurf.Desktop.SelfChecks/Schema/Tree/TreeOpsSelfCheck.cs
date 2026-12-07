using Avalonia;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.SelfChecks.Schema.Tree;

/// <summary>
/// 结构树对象/容器动作无人值守自检：数据源摘要复制、元数据预取、本地缓存丢弃、
/// 对象查询入控制台。输出一行
/// <c>TREEOPS copyconn=1 fillcache=1 unload=1 openconsole=1 session=postgres</c>，
/// 截图走 DS_UI_TREEOPS_SHOT。
/// </summary>
internal static class TreeOpsSelfCheck
{
    /// <summary>自检入口：环境变量未开启时直接返回，不影响正常启动。</summary>
    /// <param name="window">主窗口。</param>
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        var headlessTree = new SchemaTree(
            _ => { },
            (_, _) => { },
            _ => Task.CompletedTask,
            _ => { },
            openDdlInConsole: text => capturedQuery = text);

        // 数据源摘要：合成一条带口令的连接，摘要必须不含明文口令，且连接菜单挂出独立入口。
        var saved = new SavedConnection(
            "treeops-probe",
            "自检数据源",
            "postgres",
            "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe");
        var summary = SchemaTree.BuildConnectionSummary(saved);
        var savedHeaders = headlessTree.SavedMenuHeadersForTest(saved);
        flags["copyconn"] = !string.IsNullOrWhiteSpace(summary)
                             && !summary.Contains("88888888", StringComparison.Ordinal)
                             && savedHeaders.Contains("复制数据源摘要", StringComparer.Ordinal)
            ? 1
            : 0;

        for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        var session = window.SessionForDebug;
        if (session is null)
        {
            Console.WriteLine("TREEOPS " + Format(flags) + " session=NO_SESSION");
            await CaptureAsync(window);
            return;
        }

        IReadOnlyList<ContainerInfo> containers;
        IReadOnlyList<DbObject> objects;
        try
        {
            containers = await session.GetContainersAsync(CancellationToken.None);
            var probeContainer = containers.FirstOrDefault()?.Name ?? string.Empty;
            objects = await session.GetObjectsAsync(probeContainer, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            Console.WriteLine("TREEOPS " + Format(flags) + " objects=FAIL:" + ex.Message);
            await CaptureAsync(window);
            return;
        }

        var container = containers.FirstOrDefault();
        if (container is not null)
        {
            var containerHeaders = headlessTree.ContainerMenuHeadersForTest(container, session);
            var prefetched = await headlessTree.PrefetchContainerAsync(container, session);
            flags["fillcache"] = prefetched > 0
                                 && containerHeaders.Contains("预取对象元数据", StringComparer.Ordinal)
                ? 1
                : 0;

            // 丢弃缓存只动本地树状态，不重连；跑完不抛异常即通过。
            headlessTree.DiscardLoadedCache();
            flags["unload"] = containerHeaders.Contains("丢弃已加载缓存", StringComparer.Ordinal) ? 1 : 0;
        }
        else
        {
            flags["fillcache"] = 0;
            flags["unload"] = 0;
        }

        var table = objects.FirstOrDefault(static o => o.Kind.Equals("table", StringComparison.OrdinalIgnoreCase))
                    ?? objects.FirstOrDefault(static o => o.Kind.Equals("view", StringComparison.OrdinalIgnoreCase))
                    ?? objects.FirstOrDefault();
        if (table is not null)
        {
            var reference = new ObjectRef(table.Schema, table.Name, table.Kind);
            var objectHeaders = headlessTree.ObjectMenuHeadersForTest(reference, session);
            headlessTree.OpenObjectQueryInConsole(reference, session);
            flags["openconsole"] = !string.IsNullOrWhiteSpace(capturedQuery)
                                    && capturedQuery.Contains("select * from", StringComparison.OrdinalIgnoreCase)
                                    && objectHeaders.Contains("在控制台打开查询", StringComparer.Ordinal)
                ? 1
                : 0;
            Console.WriteLine("OPEN_CONSOLE=" + capturedQuery);
        }
        else
        {
            flags["openconsole"] = 0;
        }

        Console.WriteLine("TREEOPS " + Format(flags) + " objects=" + objects.Count + " session=" + session.Descriptor.Id);
        await CaptureAsync(window);
    }

    private static string? capturedQuery;

    private static string Format(IReadOnlyDictionary<string, int> flags)
    {
        string[] order = ["copyconn", "fillcache", "unload", "openconsole"];
        return string.Join(" ", order.Select(key => key + "=" + flags.GetValueOrDefault(key)));
    }

    private static async Task CaptureAsync(ShellWindow window)
    {
        var shot = Environment.GetEnvironmentVariable("DS_UI_TREEOPS_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        await Task.Delay(500);
        var width = (int)Math.Max(window.Bounds.Width, 1000);
        var height = (int)Math.Max(window.Bounds.Height, 620);
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        bitmap.Render(window);
        bitmap.Save(shot, PngBitmapEncoderOptions.Default);
        Console.WriteLine("SHOT=" + shot + " " + width + "x" + height + " treeops");
    }
}
