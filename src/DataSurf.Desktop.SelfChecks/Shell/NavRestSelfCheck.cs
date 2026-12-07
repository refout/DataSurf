namespace DataSurf.Desktop.SelfChecks.Shell;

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
        "toolObject", "toolOutline", "toolHistory", "toolAudit", "toolBookmarks",
        "toolFind", "toolNavHistory", "toolSwitcher", "toolSearch",
    };

    /// <summary>自检入口：环境变量未开启时直接返回，不影响正常启动。</summary>
    /// <param name="window">主窗口。</param>
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        // 先等启动期的自动连接落定，再跑界面动作：远程库（尤其 MySQL 首次握手）
        // 要 7 秒以上，先做界面动作会把连接完成时间挤出等待窗口。
        for (var wait = 0; wait < 150 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        window.SetEditorTextForTest("select alpha;\nselect beta;\nselect gamma;");

        // 字母槽 A/B：设置后回读槽位行号，跳转后校验光标落在该行。
        window.SetBookmarkLetterForTest('A');
        var hasA = window.LetterSlotsForTest().TryGetValue("A", out var lineA);
        flags["bookmarkA"] = hasA ? 1 : 0;
        window.GoToBookmarkLetterForTest('A');
        flags["gotoA"] = hasA && lineA is not null && window.CaretLineForTest == lineA.Line ? 1 : 0;

        window.SetBookmarkLetterForTest('B');
        flags["bookmarkB"] = window.LetterSlotsForTest().ContainsKey("B") ? 1 : 0;
        window.GoToBookmarkLetterForTest('B');
        var hasB = window.LetterSlotsForTest().TryGetValue("B", out var lineB);
        flags["gotoB"] = hasB && lineB is not null && window.CaretLineForTest == lineB.Line ? 1 : 0;

        // 助记符：走与菜单同一入口的赋值路径（字母 C）。
        window.AssignMnemonicForTest('C');
        flags["mnemonic"] = window.LetterSlotsForTest().ContainsKey("C") ? 1 : 0;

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

        // 工具窗激活：既有面板 / 浮层各走独立入口，打开状态或菜单文案回读即链路跑通。
        window.ActivateObjectDetailForTest();
        flags["toolObject"] = window.ObjectDetailPanelOpenForTest ? 1 : 0;
        window.ActivateOutlinePanelForTest();
        flags["toolOutline"] = window.OutlinePanelOpenForTest ? 1 : 0;
        window.ActivateHistoryPanelForTest();
        flags["toolHistory"] = window.HistoryPanelOpenForTest ? 1 : 0;
        window.ActivateAuditPanelForTest();
        flags["toolAudit"] = window.AuditPanelOpenForTest ? 1 : 0;
        window.ActivateFindBarForTest();
        flags["toolFind"] = window.FindBarOpenForTest ? 1 : 0;
        window.ActivateSearchPaletteForTest();
        flags["toolSearch"] = window.SearchPaletteOpenForTest ? 1 : 0;
        window.ActivateSwitcherForTest();
        flags["toolSwitcher"] = window.SwitcherOpenForTest ? 1 : 0;

        var toolHeaders = window.MenuHeadersForTest();
        flags["toolBookmarks"] = toolHeaders.Contains("书签列表", StringComparer.Ordinal) ? 1 : 0;
        flags["toolNavHistory"] = toolHeaders.Contains("导航历史", StringComparer.Ordinal) ? 1 : 0;

        // 书签列表窗：定位预览、上下移动、按行号排序、删除选中。
        var view = window.BuildBookmarksListViewForTest();
        var baselineCount = view.CountForTest;
        flags["bmvPreview"] = baselineCount > 0 && PreviewFirst(window, view) ? 1 : 0;
        flags["bmvMoveDown"] = baselineCount >= 2 && MoveDown(view) ? 1 : 0;
        flags["bmvMoveUp"] = baselineCount >= 2 && MoveUp(view) ? 1 : 0;
        flags["bmvSort"] = baselineCount >= 2 && IsSortedByLine(view) ? 1 : 0;
        var afterDelete = view.CountForTest;
        flags["bmvDelete"] = view.DeleteSelectedForTest() && view.CountForTest == afterDelete - 1 ? 1 : 0;

        // 远程库（尤其 MySQL 首次握手）连接可能要 7 秒以上，等 60 轮共 12 秒，
        // 和 Schema 侧 TREEREST 自检的等待窗口保持一致。
        for (var wait = 0; wait < 150 && window.SessionForDebug is null; wait++)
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
