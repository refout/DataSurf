namespace DataSurf.Desktop.SelfChecks.Shell;

/// <summary>
/// B3 字母 / 编号书签无人值守自检：26 个槽位逐键 Toggle→移光标→Goto，
/// 断言行列与文档一致；另测同键再 Toggle 取消、描述编辑与未设置槽位的状态栏反馈。
/// 持久化验证分两段进程：<c>DS_UI_BOOKMARKS_PHASE=seed</c> 打书落盘，
/// <c>DS_UI_BOOKMARKS_PHASE=verify</c> 重启后回跳断言。
/// </summary>
internal static class BookmarksSelfCheck
{
    private const string ProbeSql =
        "select 1 as one;\nselect 2 as two;\nselect 3 as three;\nselect 4 as four;\n"
        + "select 5 as five;\nselect 6 as six;\nselect 7 as seven;\nselect 8 as eight;";

    /// <summary>自检入口：环境变量未开启时由调度方跳过，不影响正常启动。</summary>
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var phase = Environment.GetEnvironmentVariable("DS_UI_BOOKMARKS_PHASE") ?? "run";

        // 等真实探针库连接落定；编辑器始终是外壳共享的 SQL 编辑器实例。
        for (var wait = 0; wait < 150 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        window.SetEditorTextForTest(ProbeSql);

        switch (phase)
        {
            case "seed":
                SeedPhase(window);
                break;
            case "verify":
                await VerifyPhase(window);
                break;
            default:
                RunPhase(window);
                break;
        }

        var session = window.SessionForDebug;
        Console.WriteLine("BOOKMARKS session=" + (session is null ? "NO_SESSION" : session.Descriptor.DisplayName));
    }

    private static void RunPhase(ShellWindow window)
    {
        Console.WriteLine("STATUS=" + window.StatusForTest);
        var keys = ShellWindow.BookmarkSlotKeys;
        for (var index = 0; index < keys.Count; index++)
        {
            var slot = keys[index];
            var targetLine = (index % 6) + 1;
            var targetColumn = 2 + (index % 5);

            window.SetCaretForTest(targetLine, targetColumn);
            var toggled = window.ToggleBookmarkSlotForTest(slot);
            window.SetCaretForTest(1, 1);
            var jumped = window.GoToBookmarkSlotForTest(slot);
            var lineOk = window.CaretLineForTest == targetLine;
            var columnOk = window.CaretColumnForTest == targetColumn;
            var ok = toggled && jumped && lineOk && columnOk;
            Console.WriteLine(
                $"bookmark {slot}={targetLine}:{targetColumn} toggle={(toggled ? 1 : 0)} goto={(jumped ? 1 : 0)} ok={(ok ? 1 : 0)}");
        }

        // 同键再 Toggle 应取消书签，槽位回读不到。
        window.ToggleBookmarkSlotForTest("0");
        var removed = !window.LetterSlotsForTest().ContainsKey("0");
        Console.WriteLine("bookmark 0=toggle_off=" + (removed ? 1 : 0));

        // EditBookmark 描述：回写存储后在列表条目上生效。
        var cLine = 2;
        window.SetCaretForTest(cLine, 3);
        window.SetBookmarkDescriptionForTest("C", "探针描述-C");
        var descriptionOk = string.Equals(window.BookmarkDescriptionForTest("C"), "探针描述-C", StringComparison.Ordinal);
        var view = window.BuildBookmarksListViewForTest();
        var listEntry = view.OrderLabelsForTest.Contains("C", StringComparer.Ordinal);
        Console.WriteLine("bookmark edit=desc=" + (descriptionOk && listEntry ? 1 : 0));

        // 未设置槽位 Goto：先回到 Z 书签所在行再取消，再断言状态栏反馈。
        window.SetCaretForTest(1, 6);
        window.ToggleBookmarkSlotForTest("Z");
        var missingGoto = !window.GoToBookmarkSlotForTest("Z");
        var feedback = window.StatusForTest.Contains("未设置", StringComparison.Ordinal);
        Console.WriteLine("bookmark missing=feedback=" + (missingGoto && feedback ? 1 : 0));
    }

    private static void SeedPhase(ShellWindow window)
    {
        window.SetCaretForTest(3, 4);
        window.ToggleBookmarkSlotForTest("0");
        window.SetCaretForTest(5, 2);
        window.ToggleBookmarkSlotForTest("C");
        Console.WriteLine("BOOKMARK_SEED=OK slots=2");
    }

    private static Task VerifyPhase(ShellWindow window)
    {
        var restored = true;

        window.GoToBookmarkSlotForTest("0");
        var zeroOk = window.CaretLineForTest == 3 && window.CaretColumnForTest == 4;
        restored &= zeroOk;
        Console.WriteLine($"bookmark 0=3:4 goto={(zeroOk ? 1 : 0)}");

        window.GoToBookmarkSlotForTest("C");
        var cOk = window.CaretLineForTest == 5 && window.CaretColumnForTest == 2;
        restored &= cOk;
        Console.WriteLine($"bookmark C=5:2 goto={(cOk ? 1 : 0)}");

        Console.WriteLine("BOOKMARK_RESTORE=" + (restored ? "OK" : "FAIL"));
        return Task.CompletedTask;
    }
}
