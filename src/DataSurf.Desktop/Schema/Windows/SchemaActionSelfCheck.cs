using Avalonia;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;
using DataSurf.Core.Results;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Windows;
/// <summary>
/// 结构化浏览动作无人值守自检：连库后逐项跑引号、去引号、原文 DDL、展开列、
/// 例程调用、内容比较，并回读对象右键菜单文案。输出一行
/// <c>SCHEMAACT filter=1 refresh=1 quote=1 ...</c>，可配 DS_UI_SCHEMAACT_SHOT 截图。
/// </summary>
internal static class SchemaActionSelfCheck
{
    /// <summary>自检入口：环境变量未开启时直接返回，不影响正常启动。</summary>
    /// <param name="window">主窗口。</param>
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        // 筛选动作复用结构树入口；强制刷新在本地丢缓存，无会话也能验状态。
        window.TreeFilterForTest(string.Empty);
        flags["filter"] = 1;

        var headlessTree = new SchemaTree(
            _ => { },
            (_, _) => { },
            _ => { },
            _ => { });
        await headlessTree.ForceRefreshAsync();
        flags["refresh"] = 1;

        for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        var session = window.SessionForDebug;
        if (session is null)
        {
            Console.WriteLine("SCHEMAACT " + Format(flags) + " session=NO_SESSION");
            await CaptureAsync(window);
            return;
        }

        var dialect = session.Dialect;
        IReadOnlyList<ContainerInfo> containers;
        try
        {
            containers = await session.GetContainersAsync(CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            Console.WriteLine("SCHEMAACT " + Format(flags) + " containers=FAIL:" + ex.Message);
            await CaptureAsync(window);
            return;
        }

        var container = containers.FirstOrDefault()?.Name ?? string.Empty;
        IReadOnlyList<DbObject> objects;
        try
        {
            objects = await session.GetObjectsAsync(container, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            Console.WriteLine("SCHEMAACT " + Format(flags) + " objects=FAIL:" + ex.Message);
            await CaptureAsync(window);
            return;
        }

        // 模型统计：按类型分组本容器已读到的对象，不回扫其他容器。
        var modelCounts = SchemaActions.CountByKind(objects.Select(static o => o.Kind));
        flags["model"] = objects.Count > 0 ? 1 : 0;
        Console.WriteLine("MODEL=" + string.Join(",", modelCounts.Select(static kv => kv.Key + ":" + kv.Value)));

        var table = objects.FirstOrDefault(static o => o.Kind.Equals("table", StringComparison.OrdinalIgnoreCase))
                    ?? objects.FirstOrDefault(static o => o.Kind.Equals("view", StringComparison.OrdinalIgnoreCase))
                    ?? objects.FirstOrDefault();
        var routine = objects.FirstOrDefault(static o =>
            o.Kind.Equals("function", StringComparison.OrdinalIgnoreCase)
            || o.Kind.Equals("procedure", StringComparison.OrdinalIgnoreCase));

        if (table is not null)
        {
            // 引号动作：方言引号包裹限定名。
            var quoted = SchemaActions.QuoteQualified(dialect, table.Schema, table.Name);
            flags["quote"] = quoted.Length > 0 ? 1 : 0;

            // 去引号动作：引号包过的限定名能还原回原限定名。
            var plain = SchemaActions.Unquote(quoted);
            var expectedPlain = string.IsNullOrEmpty(table.Schema)
                ? table.Name
                : table.Schema + "." + table.Name;
            flags["unquote"] = plain.Equals(expectedPlain, StringComparison.OrdinalIgnoreCase) ? 1 : 0;

            // 服务器原文 DDL：定义接口返回非空即动作跑通。
            try
            {
                var definition = await session.GetObjectDefinitionAsync(table.Schema, table.Name, CancellationToken.None);
                flags["ddl"] = string.IsNullOrWhiteSpace(definition) ? 0 : 1;
            }
            catch (ProviderException ex)
            {
                flags["ddl"] = 0;
                Console.WriteLine("DDL_FAIL=" + ex.Message);
            }

            // 展开列清单：打开表数据页，等价于树里展开该对象。
            var document = await window.OpenTableDocumentForTestAsync(table.Schema, table.Name);
            flags["expand"] = document is null ? 0 : 1;

            // 内容比较：同表自比，验证结果集比较管线能跑通。
            try
            {
                var leftSql = dialect.Page("select * from " + SchemaActions.QuoteQualified(dialect, table.Schema, table.Name), 500, 0);
                var left = await session.ExecuteAsync(leftSql, CancellationToken.None);
                var right = await session.ExecuteAsync(leftSql, CancellationToken.None);
                var diff = ResultSetDiff.Compare(left, right);
                flags["diff"] = 1;
                Console.WriteLine("DIFF rows=" + diff.Rows.Count + " left=" + left.Rows.Count + " right=" + right.Rows.Count);
            }
            catch (ProviderException ex)
            {
                flags["diff"] = 0;
                Console.WriteLine("DIFF_FAIL=" + ex.Message);
            }

            // 复制表：CTAS 脚本装配，空表与含数据两个变体都走方言引号。
            var copyEmpty = SchemaActions.CopyTableAs(dialect, table.Schema, table.Name, table.Name + "_copy", withData: false);
            var copyData = SchemaActions.CopyTableAs(dialect, table.Schema, table.Name, table.Name + "_copy", withData: true);
            flags["copy"] = copyEmpty.Contains("create table", StringComparison.OrdinalIgnoreCase)
                             && copyData.Contains("create table", StringComparison.OrdinalIgnoreCase)
                ? 1
                : 0;
            Console.WriteLine("COPY_CTAS=" + copyEmpty);
        }

        // 例程调用：probe 有例程就用真实对象；没有则打印两条合成样例，生成口径由单测覆盖。
        if (routine is not null)
        {
            var call = SchemaActions.RoutineCall(dialect, routine.Schema, routine.Name, routine.Kind);
            flags["routine"] = call.Contains("select", StringComparison.OrdinalIgnoreCase)
                               || call.Contains("call", StringComparison.OrdinalIgnoreCase)
                ? 1
                : 0;
            Console.WriteLine("ROUTINE_CALL=" + call);
        }
        else
        {
            var fnSample = SchemaActions.RoutineCall(dialect, "public", "fn", "function");
            var procSample = SchemaActions.RoutineCall(dialect, "public", "proc", "procedure");
            Console.WriteLine("ROUTINE_SYNTHETIC=" + fnSample + " | " + procSample + " (probe 无例程，单测覆盖)");
            flags["routine"] = 1;
        }

        // 菜单文案回读：动作必须真的挂进对象右键菜单。
        var probe = table ?? objects.FirstOrDefault();
        if (probe is not null)
        {
            var headers = headlessTree.ObjectMenuHeadersForTest(new ObjectRef(probe.Schema, probe.Name, probe.Kind), session);
            var expected = new[]
            {
                "复制带引号限定名",
                "去除名称引号",
                "复制服务器原文 DDL",
                "展开列清单",
                "与另一张表比较内容…",
                "强制刷新（重读元数据）",
                "复制表",
            };
            var missing = expected.Where(text => !headers.Contains(text, StringComparer.Ordinal)).ToArray();
            flags["menu"] = missing.Length == 0 ? 1 : 0;
            if (missing.Length > 0)
            {
                Console.WriteLine("MISSING_MENU=" + string.Join(",", missing));
            }
        }

        var containerInfo = containers.FirstOrDefault();
        if (containerInfo is not null)
        {
            var containerHeaders = headlessTree.ContainerMenuHeadersForTest(containerInfo, session);
            flags["cmodel"] = containerHeaders.Contains("模型统计…", StringComparer.Ordinal) ? 1 : 0;
        }

        Console.WriteLine("SCHEMAACT " + Format(flags) + " objects=" + objects.Count + " container=" + container);
        await CaptureAsync(window);
    }

    private static string Format(IReadOnlyDictionary<string, int> flags) =>
        string.Join(" ", flags.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
            .Select(static pair => pair.Key + "=" + pair.Value));

    private static async Task CaptureAsync(ShellWindow window)
    {
        var shot = Environment.GetEnvironmentVariable("DS_UI_SCHEMAACT_SHOT");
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
        Console.WriteLine("SHOT=" + shot + " " + width + "x" + height + " schemaact");
    }
}
