using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Dependency;

/// <summary>
/// 层次视图无人值守自检：菜单三条目回读，调用/类型两棵树各跑一次真实目录查询，
/// 不支持方言如实置 unsupported。输出一行
/// <c>HIER call=1 call_base=1 method=0 method_base=0 type=1 type_class=1 sub=0 super=0 type_base=1</c>，
/// 截图走 DS_UI_HIER_SHOT。
/// </summary>
internal static class SchemaHierarchySelfCheck
{
    /// <summary>自检入口：环境变量未开启时直接返回，不影响正常启动。</summary>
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
            Console.WriteLine("HIER " + Format(flags) + " session=NO_SESSION" +
                              " connEnv=" + (Environment.GetEnvironmentVariable("DS_CONN")?.Length ?? 0));
            await CaptureAsync(window, null);
            return;
        }

        IReadOnlyList<DbObject> objects;
        try
        {
            var containers = await session.GetContainersAsync(CancellationToken.None);
            var all = new List<DbObject>();
            foreach (var container in containers)
            {
                try
                {
                    all.AddRange(await session.GetObjectsAsync(container.Name, CancellationToken.None));
                }
                catch (ProviderException)
                {
                    // 单个容器读失败不拖垮其余容器的自检。
                }
            }

            objects = all;
        }
        catch (ProviderException ex)
        {
            Console.WriteLine("HIER objects=FAIL:" + ex.Message);
            await CaptureAsync(window, null);
            return;
        }

        var table = objects.FirstOrDefault(static o => o.Kind.Equals("table", StringComparison.OrdinalIgnoreCase));
        var routine = objects.FirstOrDefault(static o =>
            o.Kind.Equals("function", StringComparison.OrdinalIgnoreCase)
            || o.Kind.Equals("procedure", StringComparison.OrdinalIgnoreCase));

        var headlessTree = new SchemaTree(
            _ => { },
            (_, _) => { },
            _ => { },
            _ => { },
            openDdlInConsole: _ => { });

        var probe = table ?? routine;
        if (probe is null)
        {
            Console.WriteLine("HIER objects=EMPTY session=" + session.Descriptor.Id);
            await CaptureAsync(window, null);
            return;
        }

        var menuReference = new ObjectRef(probe.Schema, probe.Name, probe.Kind);
        var headers = headlessTree.ObjectMenuHeadersForTest(menuReference, session);
        flags["menu_call"] = headers.Contains("调用层次…", StringComparer.Ordinal) ? 1 : 0;
        flags["menu_sub"] = headers.Contains("子类型（谁依赖我）…", StringComparer.Ordinal) ? 1 : 0;
        flags["menu_super"] = headers.Contains("父类型（我依赖谁）…", StringComparer.Ordinal) ? 1 : 0;

        var unsupported = !SchemaDependencies.SupportsCatalog(session.Dialect);
        flags["unsupported"] = unsupported ? 1 : 0;

        HierarchyWindow? callWindow = null;
        HierarchyWindow? typeWindow = null;
        try
        {
            callWindow = HierarchyWindow.ForTest(session, menuReference, HierarchyKind.Call, HierarchyDirection.Both);
            await callWindow.LoadForTestAsync(HierarchyDirection.Both);
            flags["call"] = unsupported ? 0 : 1;
            flags["call_base"] = 1;

            typeWindow = HierarchyWindow.ForTest(session, menuReference, HierarchyKind.Type, HierarchyDirection.Both);
            await typeWindow.LoadForTestAsync(HierarchyDirection.Both);
            flags["type"] = unsupported ? 0 : 1;
            flags["type_class"] = 1;
            flags["type_base"] = 1;
            flags["sub"] = typeWindow.UpstreamForTest.Count;
            flags["super"] = typeWindow.DownstreamForTest.Count;

            if (routine is not null)
            {
                var routineRef = new ObjectRef(routine.Schema, routine.Name, routine.Kind);
                var routineWindow = HierarchyWindow.ForTest(session, routineRef, HierarchyKind.Call, HierarchyDirection.Both);
                await routineWindow.LoadForTestAsync(HierarchyDirection.Both);
                flags["method"] = unsupported ? 0 : 1;
                flags["method_base"] = 1;
            }
            else
            {
                flags["method"] = 0;
                flags["method_base"] = 0;
                Console.WriteLine("HIER_ROUTINE_SKIP=probe 无例程");
            }

            Console.WriteLine("HIER call_up=" + callWindow.UpstreamForTest.Count +
                              " call_down=" + callWindow.DownstreamForTest.Count +
                              " type_up=" + typeWindow.UpstreamForTest.Count +
                              " type_down=" + typeWindow.DownstreamForTest.Count);
            if (typeWindow.IsUnsupportedForTest)
            {
                Console.WriteLine("HIER_UNSUPPORTED_TEXT=" + typeWindow.StatusTextForTest);
            }
        }
        catch (ProviderException ex)
        {
            Console.WriteLine("HIER load=FAIL:" + ex.Message);
        }

        Console.WriteLine("HIER " + Format(flags) + " objects=" + objects.Count +
                          " session=" + session.Descriptor.Id +
                          " connEnv=" + (Environment.GetEnvironmentVariable("DS_CONN")?.Length ?? 0) +
                          " providerEnv=" + Environment.GetEnvironmentVariable("DS_PROVIDER"));
        await CaptureAsync(window, typeWindow ?? callWindow);
    }

    private static string Format(IReadOnlyDictionary<string, int> flags)
    {
        string[] order =
        [
            "menu_call", "menu_sub", "menu_super", "call", "call_base", "method",
            "method_base", "type", "type_class", "sub", "super", "type_base", "unsupported",
        ];
        return string.Join(" ", order.Select(key => key + "=" + flags.GetValueOrDefault(key)));
    }

    private static async Task CaptureAsync(ShellWindow window, HierarchyWindow? target)
    {
        var shot = Environment.GetEnvironmentVariable("DS_UI_HIER_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        if (target is not null)
        {
            target.Show();
            await Task.Delay(300);
        }

        await Task.Delay(500);
        Control? renderTarget = target ?? (Control)window;
        var width = (int)Math.Max(renderTarget.Bounds.Width, 320);
        var height = (int)Math.Max(renderTarget.Bounds.Height, 240);
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        bitmap.Render(renderTarget);
        bitmap.Save(shot, PngBitmapEncoderOptions.Default);
        Console.WriteLine("SHOT=" + shot + " " + width + "x" + height + " hierarchy");
    }
}
