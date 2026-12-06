namespace DataSurf.Desktop.Shell;

/// <summary>
/// 搜索与导航剩余动作无人值守自检：字母 / 助记符书签、切换器浮层、
/// 命令面板分组与标签页导航、书签列表窗操作。输出一行
/// <c>NAVREST bookmarkA=1 gotoA=1 ...</c>，flag 与动作一一对应。
/// </summary>
internal static class NavRestSelfCheck
{
    private static readonly string[] FlagOrder =
    {
        "bookmarkA", "gotoA", "bookmarkB", "gotoB", "mnemonic",
        "switcher", "switcherFwd", "switcherBack",
        "paletteNextGroup", "palettePrevGroup", "paletteTabNext", "paletteTabPrev",
        "bmvPreview", "bmvMoveUp", "bmvMoveDown", "bmvSort", "bmvDelete",
    };

    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        window.SetEditorTextForTest("select alpha;\nselect beta;\nselect gamma;");

        // 字母槽 A/B：设置后回读槽位行号，跳转后校验光标落在该行。
        window.SetBookmarkLetterForTest('A');
        flags["bookmarkA"] = window.LetterSlotsForTest().TryGetValue('A', out var lineA) ? 1 : 0;
        window.GoToBookmarkLetterForTest('A');
        flags["gotoA"] = window.CaretLineForTest == lineA ? 1 : 0;

        window.SetBookmarkLetterForTest('B');
        flags["bookmarkB"] = window.LetterSlotsForTest().ContainsKey('B') ? 1 : 0;
        window.GoToBookmarkLetterForTest('B');
        flags["gotoB"] = window.LetterSlotsForTest().TryGetValue('B', out var lineB)
                          && window.CaretLineForTest == lineB
            ? 1
            : 0;

        // 助记符：走与菜单同一入口的赋值路径（字母 C）。
        window.AssignMnemonicForTest('C');
        flags["mnemonic"] = window.LetterSlotsForTest().ContainsKey('C') ? 1 : 0;

        // 切换器：打开浮层，候选取自页签与已加载对象；前后步进选中项变化并能回退。
        window.OpenSwitcherForTest();
        flags["switcher"] = window.SwitcherCountForTest > 0 ? 1 : 0;
        var beforeSwitch = window.SwitcherSelectedTitleForTest;
        window.SwitcherMoveForTest(1);
        flags["switcherFwd"] = window.SwitcherSelectedTitleForTest != beforeSwitch || window.SwitcherCountForTest <= 1 ? 1 : 0;
        window.SwitcherMoveForTest(-1);
        flags["switcherBack"] = window.SwitcherSelectedTitleForTest == beforeSwitch ? 1 : 0;

        // 命令面板：分组跳转与标签页循环。
        window.SearchForTest(string.Empty, activate: false);
        window.SearchMoveToGroupForTest(true);
        flags["paletteNextGroup"] = window.SearchSelectedIndexForTest >= 0 ? 1 : 0;
        window.SearchMoveToGroupForTest(false);
        flags["palettePrevGroup"] = window.SearchSelectedIndexForTest >= 0 ? 1 : 0;
        var filterBefore = window.SearchActiveKindFilterForTest;
        window.SearchCycleTabForTest(true);
        flags["paletteTabNext"] = window.SearchActiveKindFilterForTest != filterBefore ? 1 : 0;
        window.SearchCycleTabForTest(false);
        flags["paletteTabPrev"] = window.SearchActiveKindFilterForTest == filterBefore ? 1 : 0;

        // 书签列表窗：定位预览、上下移动、按行号排序、删除选中。
        var view = window.BuildBookmarksListViewForTest();
        var baselineCount = view.CountForTest;
        flags["bmvPreview"] = baselineCount > 0 && PreviewFirst(window, view) ? 1 : 0;
        flags["bmvMoveDown"] = baselineCount >= 2 && MoveDown(view) ? 1 : 0;
        flags["bmvMoveUp"] = baselineCount >= 2 && MoveUp(view) ? 1 : 0;
        flags["bmvSort"] = baselineCount >= 2 && IsSortedByLine(view) ? 1 : 0;
        var afterDelete = view.CountForTest;
        flags["bmvDelete"] = view.DeleteSelectedForTest() && view.CountForTest == afterDelete - 1 ? 1 : 0;

        for (var wait = 0; wait < 30 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        var session = window.SessionForDebug;
        Console.WriteLine("NAVREST " + Format(flags) + " session=" + (session is null ? "NO_SESSION" : session.Descriptor.DisplayName));
    }

    private static bool PreviewFirst(ShellWindow window, BookmarksListView view)
    {
        var line = view.SelectedLineForTest;
        view.PreviewSelectedForTest();
        return line > 0 && window.CaretLineForTest == line;
    }

    private static bool MoveDown(BookmarksListView view)
    {
        if (view.CountForTest < 2)
        {
            return false;
        }

        var first = view.OrderLabelsForTest[0];
        view.MoveSelectedForTest(1);
        return view.OrderLabelsForTest[1] == first;
    }

    private static bool MoveUp(BookmarksListView view)
    {
        if (view.CountForTest < 2)
        {
            return false;
        }

        var second = view.OrderLabelsForTest[1];
        view.MoveSelectedForTest(-1);
        return view.OrderLabelsForTest[0] == second;
    }

    private static bool IsSortedByLine(BookmarksListView view)
    {
        view.SortForTest();
        var lines = view.OrderLinesForTest;
        for (var i = 1; i < lines.Count; i++)
        {
            if (lines[i] < lines[i - 1])
            {
                return false;
            }
        }

        return true;
    }

    private static string Format(IReadOnlyDictionary<string, int> flags) =>
        string.Join(' ', FlagOrder.Select(key => key + "=" + flags.GetValueOrDefault(key)));
}
