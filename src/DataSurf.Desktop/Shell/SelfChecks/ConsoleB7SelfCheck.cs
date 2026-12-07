namespace DataSurf.Desktop.Shell.SelfChecks;

/// <summary>
/// B7 控制台残量无人值守自检：选中执行、计划原文、Analyze 真跑、语句切分、
/// 页签复制、任意数据源控制台入口、角色 / 仓库方言明示、补全三类候选。
/// 由 DS_UI_CONSOLE2=1 触发，证据行直接打到标准输出供启动脚本回读。
/// </summary>
internal static class ConsoleB7SelfCheck
{
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        void Emit(string line)
        {
            Console.WriteLine(line);
            Console.Out.Flush();
        }

        // 4. SplitLine：字符串 / 注释 / 块注释 / GO 都不能把语句切错。
        window.SetEditorTextForTest(
            "select 'a;b' as x; -- line; comment\n" +
            "/* block; */ select 2;\n" +
            "GO\n" +
            "select 3;");
        var split = window.SplitConsoleStatementsForTest();
        flags["split"] = split.StartsWith("STMT=3", StringComparison.Ordinal) ? 1 : 0;
        Emit("B7_SPLIT=" + split);

        // 5. Duplicate：内容一致、标题带副本后缀、两页签独立编辑。
        window.SetEditorTextForTest("select 1 as dup;");
        var beforeDuplicate = window.QueryDocumentCountForTest;
        window.DuplicateQueryDocumentForTest();
        var afterDuplicate = window.QueryDocumentCountForTest;
        var originalIndex = beforeDuplicate - 1;
        var copyIndex = afterDuplicate - 1;
        var originalTitle = window.QueryDocTitleForTest(originalIndex);
        var copyTitle = window.QueryDocTitleForTest(copyIndex);
        var copyText = window.QueryDocTextForTest(copyIndex);
        flags["duplicate"] = afterDuplicate > beforeDuplicate
            && copyTitle.Contains("副本", StringComparison.Ordinal)
            && copyText == "select 1 as dup;" ? 1 : 0;

        // 在原始页上改内容，切回副本页，副本文本必须仍是复制时的快照。
        window.ShowQueryDocForTest(originalIndex);
        window.SetEditorTextForTest("select 2 as changed;");
        window.ShowQueryDocForTest(copyIndex);
        var copyAfterEdit = window.QueryDocTextForTest(copyIndex);
        flags["duplicate_independent"] = copyAfterEdit == "select 1 as dup;" ? 1 : 0;
        Emit("B7_DUP count=" + afterDuplicate + " original=" + originalTitle +
                          " copy=" + copyTitle + " copy_text=" + copyAfterEdit);

        // 7. 角色 / 仓库选择器：非 Snowflake 方言必须给方言级明示，不静默隐藏。
        window.ShowRoleWarehouseChooserForTest();
        var roleMessage = window.OutputTextForTest;
        flags["rolechooser"] = roleMessage.Contains("不提供角色与仓库选择", StringComparison.Ordinal) ? 1 : 0;
        Emit("B7_ROLE=" + window.StatusForTest);

        // 8. 补全三类候选（未连库时按空 schema 也应出关键字与函数）。
        window.SetEditorTextForTest("select ");
        var breakdown = await window.CompletionBreakdownForTest();
        flags["completion"] = breakdown.Contains("keyword=", StringComparison.Ordinal) ? 1 : 0;
        Emit("B7_COMPLETION=" + breakdown);

        for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        var session = window.SessionForDebug;
        if (session is null)
        {
            foreach (var key in new[] { "execsel", "planraw", "analyze", "openany" })
            {
                flags[key] = 0;
            }

            Emit("B7 " + Format(flags) + " session=NO_SESSION");
            return;
        }

        // 1. Execute.Selection：选中第二条，前面的脏表名语句不得被执行。
        const string dirtyPrefix = "select * from __no_such_table_b7__;";
        const string probe = "select 1 as probe;";
        window.SetEditorTextForTest(dirtyPrefix + "\n" + probe);
        var probeStart = (dirtyPrefix + "\n").Length;
        window.SelectRangeForTest(probeStart, probe.TrimEnd(';').Length);
        await window.ExecuteSelectionForTestAsync();
        var execRows = window.GridRowCountForTest;
        flags["execsel"] = execRows == 1 ? 1 : 0;
        Emit("B7_EXEC_SEL rows=" + execRows + " first=" + window.GridFirstRowForTest());

        // 2. ExplainPlan.Raw：估算计划原文进结果网格。
        window.SetEditorTextForTest("select 1");
        await window.ExplainPlanRawForTestAsync();
        var planRawRows = window.GridRowCountForTest;
        var planRawFirst = window.GridFirstRowForTest();
        flags["planraw"] = planRawRows > 0 ? 1 : 0;
        Emit("B7_PLAN_RAW rows=" + planRawRows + " first=" + planRawFirst);

        // 3. ExplainAnalyze：真执行，计划文本含实际行数 / 时间。
        try
        {
            await window.ExplainAnalyzeRawForTestAsync();
            var analyzeText = window.LastPlanTextForTest;
            var analyzeFirst = analyzeText.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
            var hasActual = analyzeText.Contains("actual", StringComparison.OrdinalIgnoreCase)
                || analyzeText.Contains("Rows", StringComparison.Ordinal)
                || analyzeText.Contains("Executes", StringComparison.Ordinal);
            flags["analyze"] = hasActual ? 1 : 0;
            Emit("B7_ANALYZE first=" + analyzeFirst.Trim());
            Emit("B7_ANALYZE_HAS_ACTUAL=" + (hasActual ? 1 : 0));
        }
        catch (Exception ex)
        {
            flags["analyze"] = 0;
            Emit("B7_ANALYZE_FAIL=" + ex.Message);
        }

        // 8. 连库后再补全一次，按当前 schema 与方言过滤。
        window.SetEditorTextForTest("select ");
        Emit("B7_COMPLETION_LIVE=" + await window.CompletionBreakdownForTest());

        // 6. OpenConsole.Any：入口列出已保存数据源；空列表也要给明确反馈。
        await window.OpenConsoleAnyForTestAsync(null);
        flags["openany"] = window.StatusForTest.Contains("数据源", StringComparison.Ordinal) ? 1 : 0;
        Emit("B7_OPENANY=" + window.StatusForTest);

        Emit("B7 " + Format(flags) + " session=" + session.Descriptor.DisplayName);
    }

    private static string Format(IReadOnlyDictionary<string, int> flags) =>
        string.Join(" ", flags.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
            .Select(static pair => pair.Key + "=" + pair.Value));
}
