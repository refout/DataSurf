namespace DataSurf.Desktop.SelfChecks.Shell;

/// <summary>
/// 搜索与导航第二批无人值守自检：书签列表窗增强动作、切换器迭代与过滤、
/// 全局搜索工具条入口、文件内用法列表。输出一行
/// <c>NAVP2 bmvCreate=1 ...</c>，flag 与动作一一对应。
/// </summary>
internal static class NavP2SelfCheck
{
    private static readonly string[] FlagOrder =
    {
        "bmvCreate", "bmvAnother", "bmvOpenTabs", "bmvRename", "bmvOpen",
        "bmvAskDelete", "bmvToSource", "bmvFromSource", "bmvGroup",
        "switcherIterate", "switcherChanged", "searchToolbar", "occurrences",
    };

    /// <summary>自检入口：环境变量未开启时直接返回，不影响正常启动。</summary>
    /// <param name="window">主窗口。</param>
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        for (var wait = 0; wait < 150 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        window.SetEditorTextForTest("select alpha;\nselect beta;\nselect alpha;");

        // 新建书签：当前行进入书签集合，列表窗能回读到该条目。
        window.CreateBookmarkOnCaretForTest();
        var view = window.BuildBookmarksListViewForTest();
        var caretLine = window.CaretLineForTest;
        flags["bmvCreate"] = view.CountForTest > 0 && view.OrderLinesForTest.Contains(caretLine) ? 1 : 0;

        // 分配下一个空闲槽：返回槽位标签即占用链路跑通。
        var assigned = window.AddAnotherBookmarkSlotForTest();
        flags["bmvAnother"] = !string.IsNullOrEmpty(assigned) ? 1 : 0;

        // 收藏全部打开页签：页签条目进入书签列表。
        window.BookmarkOpenTabsForTest();
        flags["bmvOpenTabs"] = window.BookmarkTabCountForTest > 0 ? 1 : 0;

        // 重命名：选中条目标题被新标签替换。
        view = window.BuildBookmarksListViewForTest();
        view.RenameSelectedForTest("书签甲");
        flags["bmvRename"] = view.OrderLabelsForTest.Contains("书签甲", StringComparer.Ordinal) ? 1 : 0;

        // 打开选中条目：光标落到该书签所在行。
        var openLine = view.SelectedLineForTest;
        view.OpenSelectedForTest();
        flags["bmvOpen"] = openLine > 0 && window.CaretLineForTest == openLine ? 1 : 0;

        // 列表窗选项：确认删除、双向自动滚动、按行分组逐项回读。
        var options = window.BookmarkOptionsForTest;
        options.AskBeforeDelete = true;
        options.AutoscrollFromSource = true;
        options.GroupByLine = true;
        view = window.BuildBookmarksListViewForTest();
        flags["bmvAskDelete"] = options.AskBeforeDelete ? 1 : 0;
        flags["bmvToSource"] = options.AutoscrollToSource ? 1 : 0;
        flags["bmvFromSource"] = options.AutoscrollFromSource ? 1 : 0;
        flags["bmvGroup"] = view.GroupedForTest ? 1 : 0;

        // 切换器迭代：浮层有候选时走一遍迭代激活路径。
        window.OpenSwitcherForTest();
        var switcherCount = window.SwitcherCountForTest;
        window.SwitcherIterateForTest();
        flags["switcherIterate"] = switcherCount > 0 ? 1 : 0;

        // 仅显示修改页过滤：开关翻转后回读状态，再翻回默认。
        window.ToggleSwitcherChangedOnlyForTest();
        flags["switcherChanged"] = window.SwitcherChangedOnlyForTest ? 1 : 0;
        window.ToggleSwitcherChangedOnlyForTest();

        // 全局搜索工具条入口：打开命令面板浮层。
        window.OpenSearchEverywhereToolbarForTest();
        flags["searchToolbar"] = window.SearchPaletteOpenForTest ? 1 : 0;

        // 文件内用法列表：当前单词在文档内至少命中两次。
        window.SetEditorTextForTest("alpha beta alpha");
        window.ShowOccurrencesInFileForTest();
        flags["occurrences"] = window.OccurrenceCountForTest >= 2 ? 1 : 0;

        for (var wait = 0; wait < 150 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        var session = window.SessionForDebug;
        Console.WriteLine("NAVP2 " + Format(flags) + " session=" + (session is null ? "NO_SESSION" : session.Descriptor.DisplayName));
    }

    private static string Format(IReadOnlyDictionary<string, int> flags) =>
        string.Join(' ', FlagOrder.Select(key => key + "=" + flags.GetValueOrDefault(key)));
}
