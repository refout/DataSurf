namespace DataSurf.Desktop.Shell.SelfChecks;

/// <summary>
/// B5 后半（树检索 / 对比 / 停用类）无人值守自检：逐条调用外壳钩子并回读状态行，
/// 每个场景落一张操作前 / 后（或边界态）截图到 artifacts\ui-b5b。
/// 读操作走当前真实会话；导入节拍在会话上真建表、回查存在后清理。
/// </summary>
internal static class Tree5bSelfCheck
{
    public static async Task RunAsync(ShellWindow window)
    {
        for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(500);
        }

        Console.WriteLine("B5B_SEED " + await window.Tree5bSeedProbeForTestAsync());

        // 1. 树顶部过滤框：操作前全量树 → 输入 ds* 命中 → 清空恢复。
        Tree5bSnapshot.Capture(window, "tree-filter-before");
        Console.WriteLine("B5B_FILTER " + window.Tree5bFilterForTest("ds*"));
        Tree5bSnapshot.Capture(window, "tree-filter-applied");
        Console.WriteLine("B5B_FILTER_RESET " + window.Tree5bFilterForTest(string.Empty));

        // 2. 跨对象全文检索：命中列表 + 无命中边界态。
        var keyword = Environment.GetEnvironmentVariable("DS_FT_KEYWORD") ?? "ds_b5";
        Console.WriteLine("B5B_FULLTEXT " + await window.Tree5bFullTextForTestAsync(keyword));
        if (window.LastFullTextWindow is { } fullText)
        {
            fullText.Show();
            await Task.Delay(300);
            Tree5bSnapshot.Capture(fullText, "fulltext-result");
            await fullText.RunForTestAsync("zzz_no_such_object");
            Tree5bSnapshot.Capture(fullText, "fulltext-zero-hit");
        }

        // 3. 从编辑器定位结构树：定位后主窗口高亮选中节点。
        Console.WriteLine("B5B_SCROLL " + await window.Tree5bScrollForTestAsync("select * from ds_b5_ft_view", 20));
        Tree5bSnapshot.Capture(window, "scroll-located");

        // 4. 结构对比：自比无差异结论。
        Console.WriteLine("B5B_COMPARE " + await window.Tree5bCompareForTestAsync(0, 0));
        if (window.LastCompareWindow is { } compare)
        {
            compare.Show();
            await Task.Delay(300);
            Tree5bSnapshot.Capture(compare, "compare-no-diff");
        }

        // 5. 结构导入向导：预览语句 → 执行回查（窗口内两张截图由导入节拍落盘）。
        Console.WriteLine("B5B_IMPORT " + await window.Tree5bImportForTestAsync());

        // 6. 停用 / 激活：占位名边界态，校验设置口径与灰显回读。
        var deactivateName = Environment.GetEnvironmentVariable("DS_DEACT_NAME") ?? "ds-b5-deactivated";
        Console.WriteLine("B5B_DEACTIVATE " + window.Tree5bDeactivateForTest(deactivateName));
        Tree5bSnapshot.Capture(window, "deactivate-grayed");
        Console.WriteLine("B5B_REACTIVATE " + window.Tree5bReactivateForTest(deactivateName));
        Tree5bSnapshot.Capture(window, "reactivate-active");

        // 7. SQL 方言页：当前连接方言高亮。
        Console.WriteLine("B5B_DIALECTS " + window.Tree5bDialectsForTest());
        if (window.LastDialectsWindow is { } dialects)
        {
            dialects.Show();
            await Task.Delay(300);
            Tree5bSnapshot.Capture(dialects, "dialects-page");
        }

        // 8. SQL 解析作用域页：文件作用域 + schema 路径开关。
        Console.WriteLine("B5B_SCOPES " + window.Tree5bScopesForTest(true, null));
        if (window.LastScopesWindow is { } scopes)
        {
            scopes.Show();
            await Task.Delay(300);
            Tree5bSnapshot.Capture(scopes, "scopes-page");
        }

        Console.WriteLine("B5B_TEARDOWN " + await window.Tree5bTeardownProbeForTestAsync());
    }
}
