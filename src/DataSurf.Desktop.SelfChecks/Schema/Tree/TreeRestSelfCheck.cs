using Avalonia;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.SelfChecks.Schema.Tree;
/// <summary>
/// 结构浏览剩余动作无人值守自检：复制未限定名、控制台打开 DDL、面板重新生成 DDL、
/// 对象级刷新重读列、结构树定位对象。输出一行
/// <c>TREEREST unqualify=1 openddl=1 regen=1 fragment=1 locate=1 session=postgres</c>，
/// 截图走 DS_UI_TREEREST_SHOT。
/// </summary>
internal static class TreeRestSelfCheck
{
    /// <summary>自检入口：环境变量未开启时直接返回，不影响正常启动。</summary>
    /// <param name="window">主窗口。</param>
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        var session = window.SessionForDebug;
        if (session is null)
        {
            Console.WriteLine("TREEREST " + Format(flags) + " session=NO_SESSION");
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
            Console.WriteLine("TREEREST " + Format(flags) + " objects=FAIL:" + ex.Message);
            await CaptureAsync(window);
            return;
        }

        var table = objects.FirstOrDefault(static o => o.Kind.Equals("table", StringComparison.OrdinalIgnoreCase))
                    ?? objects.FirstOrDefault(static o => o.Kind.Equals("view", StringComparison.OrdinalIgnoreCase))
                    ?? objects.FirstOrDefault();

        var capturedDdl = string.Empty;
        var headlessTree = new SchemaTree(
            _ => { },
            (_, _) => { },
            _ => Task.CompletedTask,
            _ => { },
            openDdlInConsole: text => capturedDdl = text);

        if (table is not null)
        {
            var reference = new ObjectRef(table.Schema, table.Name, table.Kind);

            // 菜单文案回读：新条目必须真的挂进对象右键菜单。
            var headers = headlessTree.ObjectMenuHeadersForTest(reference, session);
            flags["unqualify"] = headers.Contains("复制未限定名", StringComparer.Ordinal) ? 1 : 0;
            flags["openddl"] = headers.Contains("在控制台打开 DDL", StringComparer.Ordinal) ? 1 : 0;

            // 在控制台打开 DDL：装配正文并经控制台回调送出，回读非空即链路跑通。
            await headlessTree.OpenDdlInConsoleForTestAsync(reference, session);
            if (string.IsNullOrWhiteSpace(capturedDdl))
            {
                flags["openddl"] = 0;
                Console.WriteLine("OPENDDL_FAIL=回调未收到 DDL");
            }

            // 对象级刷新：重读该对象列元数据，列数大于 0 即跑通。
            try
            {
                var columnCount = await headlessTree.RefreshObjectFragmentAsync(reference, session);
                flags["fragment"] = columnCount > 0 ? 1 : 0;
                Console.WriteLine("FRAGMENT columns=" + columnCount);
            }
            catch (ProviderException ex)
            {
                flags["fragment"] = 0;
                Console.WriteLine("FRAGMENT_FAIL=" + ex.Message);
            }

            // 定位：树加载后按名命中并选中节点。
            await headlessTree.LoadAsync(session, "自检");
            var located = await headlessTree.RevealAsync(table.Schema, table.Name);
            flags["locate"] = located ? 1 : 0;
        }
        else
        {
            Console.WriteLine("LOCATE_SKIP=probe 无对象");
        }

        // 面板重新生成 DDL：清缓存后重读服务器定义，正文非空即跑通。
        if (table is not null)
        {
            var panel = new ObjectPanel();
            await panel.ShowAsync(session, table.Schema, table.Name, table.Kind);
            await panel.ShowDdlAsync();
            await panel.RegenerateDdlAsync();
            flags["regen"] = !string.IsNullOrWhiteSpace(panel.CurrentDdlForTest) ? 1 : 0;
        }
        else
        {
            flags["regen"] = 0;
        }

        Console.WriteLine("TREEREST " + Format(flags) + " objects=" + objects.Count + " session=" + session.Descriptor.Id);
        await CaptureAsync(window);
    }

    private static string Format(IReadOnlyDictionary<string, int> flags)
    {
        string[] order = ["unqualify", "openddl", "regen", "fragment", "locate"];
        return string.Join(" ", order.Select(key => key + "=" + flags.GetValueOrDefault(key)));
    }

    private static async Task CaptureAsync(ShellWindow window)
    {
        var shot = Environment.GetEnvironmentVariable("DS_UI_TREEREST_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        await Task.Delay(500);
        var width = (int)Math.Max(window.Bounds.Width, 320);
        var height = (int)Math.Max(window.Bounds.Height, 240);
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        bitmap.Render(window);
        bitmap.Save(shot, PngBitmapEncoderOptions.Default);
        Console.WriteLine("SHOT=" + shot + " " + width + "x" + height + " treerest");
    }
}
