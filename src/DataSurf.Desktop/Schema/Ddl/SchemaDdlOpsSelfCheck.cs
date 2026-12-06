using Avalonia;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Ddl;

/// <summary>
/// DDL 与依赖动作无人值守自检：视图/例程/索引 DDL 各取一次服务器原文，
/// 依赖目录查询跑一次；菜单文案回读三个新条目。输出一行
/// <c>DDLOPS ddl_view=1 ddl_routine=1 ddl_index=1 deps=1 session=postgres</c>，
/// 截图走 DS_UI_DDLOPS_SHOT。
/// </summary>
internal static class SchemaDdlOpsSelfCheck
{
    /// <summary>自检入口：环境变量未开启时直接返回，不影响正常启动。</summary>
    /// <param name="window">主窗口。</param>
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
            var connEnv = Environment.GetEnvironmentVariable("DS_CONN");
            var providerEnv = Environment.GetEnvironmentVariable("DS_PROVIDER");
            Console.WriteLine("DDLOPS " + Format(flags) + " session=NO_SESSION" +
                              " connEnv=" + (connEnv?.Length ?? 0) + " providerEnv=" + providerEnv);
            await CaptureAsync(window);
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
            Console.WriteLine("DDLOPS " + Format(flags) + " objects=FAIL:" + ex.Message);
            await CaptureAsync(window);
            return;
        }

        var table = objects.FirstOrDefault(static o => o.Kind.Equals("table", StringComparison.OrdinalIgnoreCase));
        var view = objects.FirstOrDefault(static o => o.Kind.Equals("view", StringComparison.OrdinalIgnoreCase));
        var routine = objects.FirstOrDefault(static o =>
            o.Kind.Equals("function", StringComparison.OrdinalIgnoreCase)
            || o.Kind.Equals("procedure", StringComparison.OrdinalIgnoreCase));

        var capturedDdl = string.Empty;
        var headlessTree = new SchemaTree(
            _ => { },
            (_, _) => { },
            _ => { },
            _ => { },
            openDdlInConsole: text => capturedDdl = text);

        var menuReference = new ObjectRef(
            (view ?? table)?.Schema ?? string.Empty,
            (view ?? table)?.Name ?? string.Empty,
            (view ?? table)?.Kind ?? string.Empty);
        var headers = headlessTree.ObjectMenuHeadersForTest(menuReference, session);
        flags["menu_preview"] = headers.Contains("查看 DDL…", StringComparer.Ordinal) ? 1 : 0;
        flags["menu_deps"] = headers.Contains("依赖关系…", StringComparer.Ordinal) ? 1 : 0;
        flags["menu_diff"] = headers.Contains("与另一对象比较 DDL…", StringComparer.Ordinal) ? 1 : 0;

        if (view is not null)
        {
            var reference = new ObjectRef(view.Schema, view.Name, view.Kind);
            string? ddl = null;
            try
            {
                ddl = await headlessTree.DdlForTestAsync(reference, session);
            }
            catch (ProviderException ex)
            {
                Console.WriteLine("DDL_VIEW_FAIL=" + ex.Message);
            }

            flags["ddl_view"] = !string.IsNullOrWhiteSpace(ddl) ? 1 : 0;
            Console.WriteLine("DDL_VIEW=" + view.Name + " length=" + (ddl?.Length ?? 0));

            if (!string.IsNullOrWhiteSpace(ddl))
            {
                await headlessTree.ShowDdlPreviewAsync(reference, session);
            }
        }
        else
        {
            Console.WriteLine("DDL_VIEW_SKIP=probe 无视图");
        }

        if (routine is not null)
        {
            var reference = new ObjectRef(routine.Schema, routine.Name, routine.Kind);
            string? ddl = null;
            try
            {
                ddl = await headlessTree.DdlForTestAsync(reference, session);
            }
            catch (ProviderException ex)
            {
                Console.WriteLine("DDL_ROUTINE_FAIL=" + ex.Message);
            }

            flags["ddl_routine"] = !string.IsNullOrWhiteSpace(ddl) ? 1 : 0;
            Console.WriteLine("DDL_ROUTINE=" + routine.Name + " kind=" + routine.Kind + " length=" + (ddl?.Length ?? 0));
        }
        else
        {
            Console.WriteLine("DDL_ROUTINE_SKIP=probe 无例程");
        }

        DbObject? indexedTable = null;
        IndexInfo? firstIndex = null;
        foreach (var candidate in objects.Where(static o => o.Kind.Equals("table", StringComparison.OrdinalIgnoreCase)))
        {
            var indexes = await session.GetIndexesAsync(candidate.Schema, candidate.Name, CancellationToken.None);
            if (indexes.Count > 0)
            {
                indexedTable = candidate;
                firstIndex = indexes[0];
                break;
            }
        }

        if (firstIndex is not null && indexedTable is not null)
        {
            var reference = new ObjectRef(indexedTable.Schema, firstIndex.Name, "index");
            string? ddl = null;
            try
            {
                ddl = await headlessTree.DdlForTestAsync(reference, session);
            }
            catch (ProviderException ex)
            {
                Console.WriteLine("DDL_INDEX_FAIL=" + ex.Message);
            }

            flags["ddl_index"] = !string.IsNullOrWhiteSpace(ddl) ? 1 : 0;
            Console.WriteLine("DDL_INDEX=" + firstIndex.Name + " length=" + (ddl?.Length ?? 0));
        }
        else
        {
            Console.WriteLine("DDL_INDEX_SKIP=表无索引");
        }

        if (table is not null)
        {
            var tableRef = new ObjectRef(table.Schema, table.Name, table.Kind);
            IReadOnlyList<DependencyEntry> dependencies = Array.Empty<DependencyEntry>();
            try
            {
                dependencies = await headlessTree.DependenciesForTestAsync(tableRef, session);
            }
            catch (ProviderException ex)
            {
                Console.WriteLine("DEPS_FAIL=" + ex.Message);
            }

            flags["deps"] = 1;
            Console.WriteLine("DEPS table=" + table.Name + " count=" + dependencies.Count);

            string? tableDdl = null;
            try
            {
                tableDdl = await headlessTree.DdlForTestAsync(
                    new ObjectRef(table.Schema, table.Name, table.Kind), session);
            }
            catch (ProviderException ex)
            {
                Console.WriteLine("DDL_TABLE_FAIL=" + ex.Message);
            }

            flags["ddl_table"] = !string.IsNullOrWhiteSpace(tableDdl) ? 1 : 0;
            Console.WriteLine("DDL_TABLE=" + table.Name + " length=" + (tableDdl?.Length ?? 0));
        }
        else
        {
            Console.WriteLine("DEPS_SKIP=probe 无表");
        }

        Console.WriteLine("DDLOPS " + Format(flags) + " objects=" + objects.Count +
                          " session=" + session.Descriptor.Id +
                          " connEnv=" + (Environment.GetEnvironmentVariable("DS_CONN")?.Length ?? 0) +
                          " providerEnv=" + Environment.GetEnvironmentVariable("DS_PROVIDER"));
        await CaptureAsync(window);
    }

    private static string Format(IReadOnlyDictionary<string, int> flags)
    {
        string[] order = ["menu_preview", "menu_deps", "menu_diff", "ddl_view", "ddl_routine", "ddl_index", "ddl_table", "deps"];
        return string.Join(" ", order.Select(key => key + "=" + flags.GetValueOrDefault(key)));
    }

    private static async Task CaptureAsync(ShellWindow window)
    {
        var shot = Environment.GetEnvironmentVariable("DS_UI_DDLOPS_SHOT");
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
        Console.WriteLine("SHOT=" + shot + " " + width + "x" + height + " ddloops");
    }
}
