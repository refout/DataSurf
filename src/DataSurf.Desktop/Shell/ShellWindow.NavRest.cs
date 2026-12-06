namespace DataSurf.Desktop.Shell;

/// <summary>
/// 搜索与导航剩余动作的外壳装配：助记符书签窗、书签槽位列表窗，
/// 以及命令面板分组 / 标签页导航的薄封装。数据动作全部复用既有编辑器与书签集合。
/// </summary>
internal sealed partial class ShellWindow
{
    private void ShowMnemonicBookmark()
    {
        _ = new MnemonicBookmarkWindow(ActiveLetterSlots(), SetBookmarkLetter).ShowDialog(this);
    }

    private void ShowBookmarksListView()
    {
        var window = BuildBookmarksListView();
        _ = window.ShowDialog(this);
    }

    private BookmarksListView BuildBookmarksListView()
    {
        var entries = new List<BookmarkEntry>();
        foreach (var line in ActiveBookmarks().OrderBy(static item => item))
        {
            entries.Add(new BookmarkEntry("书签", "·", line, DocumentLineText(line)));
        }

        foreach (var slot in ActiveSlots().OrderBy(static pair => pair.Key))
        {
            entries.Add(new BookmarkEntry("数字", slot.Key.ToString(), slot.Value, DocumentLineText(slot.Value)));
        }

        foreach (var letter in ActiveLetterSlots().OrderBy(static pair => pair.Key))
        {
            entries.Add(new BookmarkEntry("字母", letter.Key.ToString(), letter.Value, DocumentLineText(letter.Value)));
        }

        var window = new BookmarksListView();
        BookmarksListViewForTest = window;
        window.SetEntries(entries);
        window.PreviewRequested += entry => GoToBookmarkLine(entry.Line);
        window.DeleteRequested += RemoveBookmarkLine;
        return window;
    }

    private void GoToBookmarkLine(int line)
    {
        _editor.TextArea.Caret.Line = Math.Clamp(line, 1, _editor.Document.LineCount);
        _editor.TextArea.Caret.Column = 1;
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();
    }

    private void RemoveBookmarkLine(BookmarkEntry entry)
    {
        ActiveBookmarks().Remove(entry.Line);
        RemoveSlotLine(ActiveSlots(), entry.Line);
        RemoveSlotLine(ActiveLetterSlots(), entry.Line);
        RefreshBookmarks();
    }

    private static void RemoveSlotLine<TKey>(Dictionary<TKey, int> slots, int line)
        where TKey : notnull
    {
        var stale = slots.Where(pair => pair.Value == line).Select(static pair => pair.Key).ToList();
        foreach (var key in stale)
        {
            slots.Remove(key);
        }
    }

    private string DocumentLineText(int line)
    {
        var safe = Math.Clamp(line, 1, _editor.Document.LineCount);
        return _editor.Document.GetText(_editor.Document.GetLineByNumber(safe)).Trim();
    }

    private void SearchMoveToGroup(bool forward) => _search.MoveToGroup(forward);

    private void SearchCycleTab(bool forward) => _search.CycleTab(forward);

    internal void SearchMoveToGroupForTest(bool forward) => _search.MoveToGroup(forward);

    internal void SearchCycleTabForTest(bool forward) => _search.CycleTab(forward);

    internal string? SearchActiveKindFilterForTest => _search.ActiveKindFilterForTest;

    internal int SearchSelectedIndexForTest => _search.SelectedIndexForTest;

    internal BookmarksListView? BookmarksListViewForTest { get; private set; }

    internal BookmarksListView BuildBookmarksListViewForTest() => BuildBookmarksListView();

    internal int CaretLineForTest => _editor.TextArea.Caret.Line;
}
