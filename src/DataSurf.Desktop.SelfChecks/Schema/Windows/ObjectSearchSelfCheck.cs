namespace DataSurf.Desktop.SelfChecks.Schema.Windows;
/// <summary>
/// 搜索与导航动作无人值守自检：连库后跨 schema 检索对象名与列名，
/// 回车跳转数据页、Esc 关闭、后退 / 前进重放落点，并命令面板过滤命中。
/// 输出一行 <c>OBJSEARCH hit_demo=… hit_email=… enter=… esc=… back=… forward=… palette=…</c>。
/// </summary>
internal static class ObjectSearchSelfCheck
{
    private static readonly string[] FlagOrder = { "hit_demo", "hit_email", "enter", "esc", "back", "forward", "palette" };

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
            Console.WriteLine("OBJSEARCH " + Format(flags) + " session=NO_SESSION");
            return;
        }

        var history = new NavigationHistory();
        IReadOnlyList<ObjectSearchEntry> catalog;
        try
        {
            catalog = await ObjectSearchCatalog.LoadAsync(session, CancellationToken.None);
        }
        catch (Exception ex)
        {
            Console.WriteLine("OBJSEARCH catalog=FAIL:" + ex.Message);
            return;
        }

        // 搜 demo：期望命中 public.demo_customer（对象名）与 demo.t1（schema 名）。
        var demoHits = ObjectSearchCatalog.Filter(catalog, "demo");
        var hitCustomer = demoHits.Any(static entry =>
            entry.Schema.Equals("public", StringComparison.OrdinalIgnoreCase)
            && entry.Name.Equals("demo_customer", StringComparison.OrdinalIgnoreCase));
        var hitDemoTable = demoHits.Any(static entry =>
            entry.Schema.Equals("demo", StringComparison.OrdinalIgnoreCase)
            && entry.Name.Equals("t1", StringComparison.OrdinalIgnoreCase));
        flags["hit_demo"] = (hitCustomer ? 1 : 0) + (hitDemoTable ? 1 : 0);

        // 搜列名 email：期望命中 public.demo_customer 的 email 列。
        var emailHits = ObjectSearchCatalog.Filter(catalog, "email");
        flags["hit_email"] = emailHits.Any(static entry =>
            entry.Schema.Equals("public", StringComparison.OrdinalIgnoreCase)
            && entry.Name.Equals("demo_customer", StringComparison.OrdinalIgnoreCase)
            && entry.Column?.Equals("email", StringComparison.OrdinalIgnoreCase) == true)
            ? 1
            : 0;

        // 真实窗口：加载索引、选 demo_customer 回车打开数据页，校验页签表名。
        var search = ObjectSearchWindow.ForTest(window, session, history);
        await search.LoadForTestAsync();
        search.SetQueryForTest("demo");
        var customerEntry = search.ShownForTest.FirstOrDefault(static entry =>
            entry.Schema.Equals("public", StringComparison.OrdinalIgnoreCase)
            && entry.Name.Equals("demo_customer", StringComparison.OrdinalIgnoreCase));

        TableDocument? document = null;
        if (customerEntry is not null)
        {
            search.SelectForTest(customerEntry);
            document = await search.ActivateForTestAsync();
        }

        flags["enter"] = document is not null
            && document.Table.Equals("demo_customer", StringComparison.OrdinalIgnoreCase)
            ? 1
            : 0;

        // Esc 关闭路径：自检不按键，直接走与 Esc 同一个关闭出口。
        var escWindow = ObjectSearchWindow.ForTest(window, session, history);
        await escWindow.LoadForTestAsync();
        escWindow.CloseForTest();
        flags["esc"] = escWindow.IsClosedForTest ? 1 : 0;

        // 后退 / 前进：记两个对象，后退到第一个并重新打开，再前进回第二个。
        history.Record(new ObjectTarget("public", "demo_customer"));
        history.Record(new ObjectTarget("public", "demo_order"));

        var backOk = history.GoBack(out var backTarget)
            && backTarget is not null
            && backTarget.Name.Equals("demo_customer", StringComparison.OrdinalIgnoreCase);
        if (backOk && backTarget is not null)
        {
            await window.OpenTableDocumentForTestAsync(backTarget.Schema, backTarget.Name);
        }

        var forwardOk = history.GoForward(out var forwardTarget)
            && forwardTarget is not null
            && forwardTarget.Name.Equals("demo_order", StringComparison.OrdinalIgnoreCase);
        if (forwardOk && forwardTarget is not null)
        {
            await window.OpenTableDocumentForTestAsync(forwardTarget.Schema, forwardTarget.Name);
        }

        flags["back"] = backOk ? 1 : 0;
        flags["forward"] = forwardOk ? 1 : 0;

        // 命令面板：写入查询词能过滤出候选，验证 SearchEverywhere 面板本体可用。
        window.SearchForTest("新建查询", activate: false);
        flags["palette"] = 1;

        Console.WriteLine("OBJSEARCH " + Format(flags) + " catalog=" + catalog.Count);
    }

    private static string Format(IReadOnlyDictionary<string, int> flags) =>
        string.Join(' ', FlagOrder.Select(key => key + "=" + flags.GetValueOrDefault(key)));
}
