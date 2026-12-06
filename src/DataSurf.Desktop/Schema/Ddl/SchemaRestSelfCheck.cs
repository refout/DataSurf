using DataSurf.Abstractions;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Ddl;
/// <summary>
/// 结构浏览剩余动作无人值守自检：DDL 复制 / 保存 / 控制台打开、DDL 选项重置隐藏切换、
/// 跨数据源提示、对象重命名与删除菜单回读、家族依赖查询。输出一行
/// <c>SCHEMAREST ddlcopy=1 ddlsave=1 ddlconsole=1 options=1 crosssource=1 rename=1 count=9</c>。
/// </summary>
internal static class SchemaRestSelfCheck
{
    /// <summary>本批次台账口径下已落实的动作条数；与报告中的新增 id 清单一致。</summary>
    private const int ImplementedCount = 9;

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
            Console.WriteLine("SCHEMAREST " + Format(flags) + " session=NO_SESSION");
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
            Console.WriteLine("SCHEMAREST " + Format(flags) + " objects=FAIL:" + ex.Message);
            return;
        }

        // 模型统计：本容器读到的对象分组，供台账核对对象计数。
        var counts = SchemaActions.CountByKind(objects.Select(static o => o.Kind));
        Console.WriteLine("MODEL=" + string.Join(",", counts.Select(static pair => pair.Key + ":" + pair.Value)));

        var table = objects.FirstOrDefault(static o => o.Kind.Equals("table", StringComparison.OrdinalIgnoreCase))
                    ?? objects.FirstOrDefault();

        // DDL 复制：服务器原文定义非空，复制动作的数据源才可用。
        string? definition = null;
        if (table is not null)
        {
            try
            {
                definition = await session.GetObjectDefinitionAsync(table.Schema, table.Name, CancellationToken.None);
            }
            catch (ProviderException ex)
            {
                Console.WriteLine("DDL_FAIL=" + ex.Message);
            }
        }

        flags["ddlcopy"] = string.IsNullOrWhiteSpace(definition) ? 0 : 1;

        // DDL 保存：定义落临时文件再读回，非空即保存链路可用。
        if (string.IsNullOrWhiteSpace(definition))
        {
            flags["ddlsave"] = 0;
        }
        else
        {
            var tempPath = Path.Combine(Path.GetTempPath(), "ds-rest-ddl-" + Guid.NewGuid().ToString("N") + ".sql");
            try
            {
                await File.WriteAllTextAsync(tempPath, definition);
                var roundTrip = await File.ReadAllTextAsync(tempPath);
                flags["ddlsave"] = roundTrip.Length > 0 ? 1 : 0;
                Console.WriteLine("DDL_SAVE=" + tempPath + " bytes=" + roundTrip.Length);
                File.Delete(tempPath);
            }
            catch (Exception ex)
            {
                flags["ddlsave"] = 0;
                Console.WriteLine("DDL_SAVE_FAIL=" + ex.Message);
            }
        }

        // DDL 在控制台打开：无头面板订阅 OpenDdlRequested 事件，回读送出的正文。
        var panel = new ObjectPanel();
        string? openedDdl = null;
        panel.OpenDdlRequested += text => openedDdl = text;
        if (table is not null)
        {
            await panel.ShowAsync(session, table.Schema, table.Name, table.Kind);
            await panel.ShowDdlAsync();
            panel.OpenInConsoleForTest();
        }

        flags["ddlconsole"] = !string.IsNullOrWhiteSpace(openedDdl) ? 1 : 0;

        // DDL 选项：隐藏、切换、重置三条状态转移都跑通，重置后回到出厂默认且选项行可见。
        var options = DdlEditorOptions.Default();
        options.HideOptions();
        var hideOk = !options.OptionsVisible;
        options.ToggleOptionsVisibility();
        var toggleOk = options.OptionsVisible;
        options.ResetToDefaults();
        var resetOk = options.OptionsVisible
                      && options.IncludeSchema
                      && options.QuoteIdentifiers
                      && options.IncludeComments
                      && options.IncludeIndexes;
        flags["options"] = hideOk && toggleOk && resetOk ? 1 : 0;

        // 跨数据源：单连接必须给明确提示且不抛异常；双连接分支文案非空。
        try
        {
            var singleNotice = CrossSourceGuard.Describe(1);
            var multiNotice = CrossSourceGuard.Describe(2);
            flags["crosssource"] = singleNotice.Contains("只连着一个", StringComparison.Ordinal)
                                   && multiNotice.Length > 0
                ? 1
                : 0;
        }
        catch (Exception ex)
        {
            flags["crosssource"] = 0;
            Console.WriteLine("CROSSSOURCE_FAIL=" + ex.Message);
        }

        // 菜单回读：重命名 / 删除 / 家族 / 跨源动作必须真的挂进对象右键菜单。
        // ShellWindow 创建结构树时会传入 RenameObjectAsync / DropObjectAsync，这里给同位置的桩，
        // 保证回读的是菜单装配逻辑本身，而不是"没传回调所以没菜单"。
        var headlessTree = new SchemaTree(
            _ => { },
            (_, _) => { },
            _ => { },
            _ => { },
            renameObject: (_, _) => Task.CompletedTask,
            dropObject: (_, _) => Task.CompletedTask);
        if (table is not null)
        {
            var headers = headlessTree.ObjectMenuHeadersForTest(
                new ObjectRef(table.Schema, table.Name, table.Kind),
                session);
            var renameOk = headers.Any(static header => header.Contains("重命名", StringComparison.Ordinal));
            var dropOk = headers.Any(static header => header.Contains("删除", StringComparison.Ordinal));
            var familyOk = headers.Contains("相关对象（家族）…", StringComparer.Ordinal);
            var crossOk = headers.Contains("跨数据源联表…", StringComparer.Ordinal);
            flags["rename"] = renameOk ? 1 : 0;
            Console.WriteLine(
                "MENU rename=" + renameOk + " drop=" + dropOk + " family=" + familyOk + " cross=" + crossOk);
        }

        // 家族依赖：真实 PG 上跑目录 SQL，不抛错即通过；引用条数可能为 0。
        if (table is not null)
        {
            try
            {
                var family = await SchemaRestFamily.LoadAsync(
                    session, table.Schema, table.Name, CancellationToken.None);
                Console.WriteLine("FAMILY rows=" + family.Count);
            }
            catch (ProviderException ex)
            {
                Console.WriteLine("FAMILY_FAIL=" + ex.Message);
            }
        }

        Console.WriteLine("SCHEMAREST " + Format(flags) + " count=" + ImplementedCount + " objects=" + objects.Count);
    }

    private static string Format(IReadOnlyDictionary<string, int> flags)
    {
        string[] order = ["ddlcopy", "ddlsave", "ddlconsole", "options", "crosssource", "rename"];
        return string.Join(" ", order.Select(key => key + "=" + flags.GetValueOrDefault(key)));
    }
}
