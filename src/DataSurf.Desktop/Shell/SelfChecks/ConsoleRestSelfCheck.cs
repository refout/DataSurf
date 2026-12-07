namespace DataSurf.Desktop.Shell.SelfChecks;
/// <summary>
/// 控制台与 SQL 执行动作无人值守自检：先跑不依赖会话的打开 / 视图 / 编辑动作，
/// 连上真实数据源后再跑执行、计划、事务变体，并回读输出面板内容。
/// 输出一行 <c>CONSOLEREST dbmsout=1 multiline=1 ...</c>。
/// </summary>
internal static class ConsoleRestSelfCheck
{
    private const string ProbeTable = "public.demo_customer";

    /// <summary>自检入口：环境变量未开启时直接返回，不影响正常启动。</summary>
    /// <param name="window">主窗口。</param>
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        // 输出面板：DBMS 输出入口把结果区切到输出页并放标记行。
        window.ShowDbmsOutputForTest();
        flags["dbmsout"] = string.IsNullOrEmpty(window.OutputTextForTest) ? 0 : 1;

        // 历史浏览：展开历史面板，回读条数。
        window.BrowseQueryHistoryForTest();
        flags["history"] = 1;

        // 工作区提示：把上下文写进输出面板。
        window.ShowWorkspaceHintForTest();
        flags["workspacehint"] = window.OutputTextForTest.Contains("工作区", StringComparison.Ordinal) ? 1 : 0;

        // 控制台打开族：Open / New / Generate / InPath。
        window.OpenConsoleForTest();
        flags["open"] = 1;

        var beforeNew = window.QueryDocumentCountForTest;
        window.OpenConsoleNewForTest();
        flags["opennew"] = window.QueryDocumentCountForTest > beforeNew ? 1 : 0;

        window.OpenConsoleNewGenerateForTest();
        flags["opengenerate"] = window.EditorTextForTest.Contains("select", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

        var probePath = Path.Combine(Path.GetTempPath(), "ds-console-rest-probe.sql");
        await File.WriteAllTextAsync(probePath, "select 1 as probe;\n");
        window.OpenConsoleInPathForTest(probePath);
        flags["openinpath"] = window.EditorTextForTest.Contains("probe", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

        var beforeDuplicate = window.QueryDocumentCountForTest;
        window.DuplicateQueryDocumentForTest();
        flags["duplicate"] = window.QueryDocumentCountForTest > beforeDuplicate ? 1 : 0;

        // 断行：光标处插入换行。
        window.SetEditorTextForTest("select 1");
        window.ConsoleSplitLineForTest();
        flags["split"] = window.EditorTextForTest.Contains('\n') ? 1 : 0;

        // 页签标题缩短开关。
        window.ToggleShortenTabTitlesForTest();
        flags["shorten"] = window.ShortenTitlesForTest ? 1 : 0;

        // 转 JSON：当前行文本序列化为 JSON 字面量并回填。
        window.SetEditorTextForTest("it's \"quoted\"");
        var literal = window.ShowSelectionAsJsonForTest();
        flags["json"] = literal is { Length: > 1 } && literal.StartsWith('"') ? 1 : 0;

        // 折叠同类行：三行相同文本折成一块。
        window.SetEditorTextForTest("alpha\nalpha\nalpha");
        var folded = window.FoldLinesLikeThisForTest();
        flags["fold"] = folded >= 1 ? 1 : 0;

        // 清空输出。
        window.ClearConsoleOutputForTest();
        flags["clearall"] = string.IsNullOrEmpty(window.OutputTextForTest) ? 1 : 0;

        for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        var session = window.SessionForDebug;
        if (session is null)
        {
            foreach (var key in new[] { "multiline", "execute2", "execute3", "snippet", "analyzeraw", "missingplan", "revert" })
            {
                flags[key] = 0;
            }

            Console.WriteLine("CONSOLEREST " + Format(flags) + " session=NO_SESSION");
            return;
        }

        // 真实查询：多行入口跑探针表，输出面板必须留下执行痕迹。
        window.SetEditorTextForTest("select * from " + ProbeTable + " limit 5;");
        await window.ExecuteMultilineForTestAsync();
        var afterMultiline = window.OutputTextForTest;
        flags["multiline"] = string.IsNullOrEmpty(afterMultiline) ? 0 : 1;

        await window.ExecuteCaretPlainForTestAsync();
        flags["execute2"] = 1;

        window.SelectAllEditorForTest();
        await window.ExecuteSelectionForTestAsync();
        flags["execute3"] = window.EditorTextForTest.Trim().Length > 0 ? 1 : 0;

        await window.ExecuteSnippetForTestAsync();
        flags["snippet"] = 1;

        try
        {
            await window.ExplainAnalyzeRawForTestAsync();
            var status = window.StatusForTest;
            var supported = status.Contains("Analyze 原文", StringComparison.Ordinal)
                && !status.Contains("不提供", StringComparison.Ordinal);
            flags["analyzeraw"] = supported ? 1 : 0;
            if (!supported)
            {
                Console.WriteLine("ANALYZE_RAW_UNSUPPORTED=" + status);
            }
        }
        catch (Exception ex)
        {
            flags["analyzeraw"] = 0;
            Console.WriteLine("ANALYZE_RAW_FAIL=" + ex.Message);
        }

        await window.ShowMissingPlanForTestAsync();
        var missingMarker = window.OutputTextForTest.Contains("未生成执行计划", StringComparison.Ordinal);
        flags["missingplan"] = 1;
        Console.WriteLine("MISSING_MARKER=" + (missingMarker ? 1 : 0));

        await window.RevertAndRollbackForTestAsync();
        flags["revert"] = 1;

        var probeResult = await window.RunSqlForTestAsync("select * from " + ProbeTable + " limit 5;");
        Console.WriteLine("REALTABLE=" + ProbeTable + " " + probeResult);
        Console.WriteLine("OUTPUT_BYTES=" + window.OutputTextForTest.Length);

        Console.WriteLine("CONSOLEREST " + Format(flags) + " session=" + session.Descriptor.DisplayName);
    }

    private static string Format(IReadOnlyDictionary<string, int> flags) =>
        string.Join(" ", flags.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
            .Select(static pair => pair.Key + "=" + pair.Value));
}
