using DataSurf.Core.Bookmarks;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 搜索与导航剩余动作的外壳装配：助记符书签窗、书签槽位列表窗，
/// 以及命令面板分组 / 标签页导航的薄封装。数据动作全部复用既有编辑器与书签集合。
/// </summary>
internal sealed partial class ShellWindow
{
    private readonly BookmarkViewOptions _bookmarkOptions = new();
    private readonly Dictionary<string, string> _bookmarkLabels = new(StringComparer.Ordinal);
    private readonly HashSet<QueryDocument> _bookmarkTabs = new();
    private BookmarksListView? _bookmarksView;
    private OccurrenceListWindow? _occurrenceWindow;
    private string _occurrenceNeedle = string.Empty;

    private void ShowMnemonicBookmark()
    {
        var occupied = ActiveBookmarkSlots()
            .ToDictionary(static pair => pair.Key[0], static pair => pair.Value.Line);
        _ = new MnemonicBookmarkWindow(occupied, SetBookmarkLetter).ShowDialog(this);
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
            var text = DocumentLineText(line);
            entries.Add(new BookmarkEntry("书签", LabelFor("书签", line, null), line, text));
        }

        foreach (var slot in ActiveSlots().OrderBy(static pair => pair.Key))
        {
            entries.Add(new BookmarkEntry("数字", slot.Key.ToString(), slot.Value, DocumentLineText(slot.Value)));
        }

        foreach (var (slot, entry) in ActiveBookmarkSlots().OrderBy(static pair => pair.Key, StringComparer.Ordinal))
        {
            entries.Add(new BookmarkEntry("字母", slot, entry.Line, DocumentLineText(entry.Line))
            {
                Description = entry.DescriptionOrEmpty,
            });
        }

        foreach (var query in _docOrder.OfType<QueryDocument>().Where(doc => _bookmarkTabs.Contains(doc)))
        {
            entries.Add(new BookmarkEntry("页签", query.Title, 0, query.Title) { DocumentTitle = query.Title });
        }

        var window = new BookmarksListView(_bookmarkOptions);
        _bookmarksView = window;
        BookmarksListViewForTest = window;
        window.SetEntries(entries);
        window.PreviewRequested += entry => GoToBookmarkLine(entry.Line);
        window.DeleteRequested += RemoveBookmarkEntry;
        window.OpenRequested += OpenBookmarkEntry;
        window.RenameRequested += HandleBookmarkRename;
        window.ConfirmDeleteRequested += ConfirmBookmarkDeleteAsync;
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
        RemoveEntrySlotLine(ActiveBookmarkSlots(), entry.Line);
        RefreshBookmarks();
    }

    private void RemoveBookmarkEntry(BookmarkEntry entry)
    {
        if (entry.DocumentTitle is not null)
        {
            var match = _docOrder.OfType<QueryDocument>().FirstOrDefault(
                doc => doc.Title.Equals(entry.DocumentTitle, StringComparison.Ordinal));
            if (match is not null)
            {
                _bookmarkTabs.Remove(match);
            }

            return;
        }

        RemoveBookmarkLine(entry);
    }

    private void OpenBookmarkEntry(BookmarkEntry entry)
    {
        if (entry.DocumentTitle is not null)
        {
            var index = _docOrder.FindIndex(doc =>
                doc is QueryDocument query && query.Title.Equals(entry.DocumentTitle, StringComparison.Ordinal));
            if (index >= 0)
            {
                ShowDocument(index);
                return;
            }
        }

        GoToBookmarkLine(entry.Line);
    }

    private async void HandleBookmarkRename(BookmarkEntry entry, string currentLabel)
    {
        var label = await PromptWindow.ShowAsync(this, "重命名书签", "书签标签", currentLabel, "重命名");
        if (string.IsNullOrWhiteSpace(label))
        {
            return;
        }

        _bookmarkLabels[LabelKey(entry)] = label.Trim();
        _bookmarksView?.ApplyRename(entry, label.Trim());
    }

    private Task<bool> ConfirmBookmarkDeleteAsync(BookmarkEntry entry) =>
        ConfirmWindow.ShowAsync(this, "删除书签", "确认删除选中的书签？", entry.Text);

    private static void RemoveSlotLine<TKey>(Dictionary<TKey, int> slots, int line)
        where TKey : notnull
    {
        var stale = slots.Where(pair => pair.Value == line).Select(static pair => pair.Key).ToList();
        foreach (var key in stale)
        {
            slots.Remove(key);
        }
    }

    private static void RemoveEntrySlotLine(Dictionary<string, BookmarkSlotEntry> slots, int line)
    {
        var stale = slots.Where(pair => pair.Value.Line == line).Select(static pair => pair.Key).ToList();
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

    private string LabelFor(string kind, int line, string? documentTitle)
    {
        var probe = new BookmarkEntry(kind, string.Empty, line, string.Empty) { DocumentTitle = documentTitle };
        return _bookmarkLabels.TryGetValue(LabelKey(probe), out var label) ? label : probe.Label;
    }

    private static string LabelKey(BookmarkEntry entry) =>
        entry.Kind + "|" + entry.Line + "|" + (entry.DocumentTitle ?? string.Empty);

    /// <summary>在当前行新建普通书签：只追加，不切换移除已有书签。</summary>
    private void CreateBookmarkOnCaret()
    {
        if (_activeQuery is null)
        {
            SetStatus("表数据页不能加书签", error: true);
            return;
        }

        var line = _editor.TextArea.Caret.Line;
        ActiveBookmarks().Add(line);
        RefreshBookmarks();
        SetStatus("已加书签：第 " + line + " 行");
    }

    /// <summary>依次占用下一个空闲编号槽；编号槽满后回退到字母槽。</summary>
    /// <returns>分配到的槽位标签；槽位全部用完返回 <see langword="null"/>。</returns>
    private string? AddAnotherBookmarkSlot()
    {
        if (_activeQuery is null)
        {
            SetStatus("表数据页不能加书签", error: true);
            return null;
        }

        var slots = ActiveSlots();
        for (var slot = 1; slot <= 9; slot++)
        {
            if (!slots.ContainsKey(slot))
            {
                SetBookmarkSlot(slot);
                return slot.ToString();
            }
        }

        var letters = ActiveBookmarkSlots();
        foreach (var letter in BookmarkMnemonic.Letters)
        {
            if (!letters.ContainsKey(letter.ToString()))
            {
                SetBookmarkLetter(letter);
                return letter.ToString();
            }
        }

        SetStatus("书签槽位已用完", error: true);
        return null;
    }

    /// <summary>把当前打开的查询页全部收进书签列表作为页签收藏。</summary>
    private void BookmarkOpenTabs()
    {
        var queries = _docOrder.OfType<QueryDocument>().ToList();
        foreach (var query in queries)
        {
            _bookmarkTabs.Add(query);
        }

        SetStatus("已收藏 " + queries.Count + " 个打开的页签");
    }

    private void SearchMoveToGroup(bool forward) => _search.MoveToGroup(forward);

    private void SearchCycleTab(bool forward) => _search.CycleTab(forward);

    /// <summary>切换器迭代：跳到下一项并直接激活，不保持浮层停留。</summary>
    private void SwitcherIterate() => _switcher.ActivateNext();

    /// <summary>切换器过滤开关：只保留有未保存修改的页签。</summary>
    private void ToggleSwitcherChangedOnly()
    {
        _switcher.ChangedOnly = !_switcher.ChangedOnly;
        _switcher.SetItems(BuildSwitcherItems());
        SetStatus(_switcher.ChangedOnly ? "切换器：仅显示修改页" : "切换器：显示全部页签");
    }

    /// <summary>全局搜索工具条入口：与命令面板同一个浮层，独立入口便于工具条挂载。</summary>
    private void OpenSearchEverywhereToolbar() => OpenSearch();

    /// <summary>列出当前单词 / 选中文本在当前文档内的全部匹配，点开跳到对应偏移。</summary>
    private void ShowOccurrencesInFile()
    {
        var window = PrepareOccurrenceWindow();
        if (window is null)
        {
            return;
        }

        _ = window.ShowDialog(this);
    }

    private OccurrenceListWindow? PrepareOccurrenceWindow()
    {
        var needle = CurrentSelectionOrWord();
        if (string.IsNullOrEmpty(needle))
        {
            SetStatus("先选中要查找的文本或单词");
            return null;
        }

        var text = _editor.Text ?? string.Empty;
        var offsets = OccurrenceFinder.FindOffsets(text, needle);
        var entries = offsets.Select(offset =>
        {
            var line = _editor.Document.GetLineByOffset(Math.Clamp(offset, 0, text.Length));
            return new OccurrenceEntry(offset, line.LineNumber, text.Substring(line.Offset, line.Length).Trim());
        }).ToList();

        _occurrenceNeedle = needle;
        _occurrenceWindow ??= new OccurrenceListWindow();
        _occurrenceWindow.SetEntries(entries);
        _occurrenceWindow.EntryActivated -= ActivateOccurrence;
        _occurrenceWindow.EntryActivated += ActivateOccurrence;
        SetStatus("文件内匹配 " + entries.Count + " 处：" + needle);
        return _occurrenceWindow;
    }

    private void ActivateOccurrence(OccurrenceEntry entry)
    {
        var length = Math.Max(1, _occurrenceNeedle.Length);
        _editor.Select(entry.Offset, length);
        _editor.TextArea.Caret.Offset = entry.Offset + length;
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();
    }

    private string CurrentSelectionOrWord()
    {
        var selection = _editor.TextArea.Selection;
        if (!selection.IsEmpty)
        {
            return selection.GetText();
        }

        var text = _editor.Text ?? string.Empty;
        var (start, length) = CurrentWordRange(text);
        return text.Substring(start, length);
    }

    private (int Start, int Length) CurrentWordRange(string text)
    {
        var caret = Math.Clamp(_editor.TextArea.Caret.Offset, 0, text.Length);
        var start = caret;
        var end = caret;
        while (start > 0 && IsWordChar(text[start - 1]))
        {
            start--;
        }

        while (end < text.Length && IsWordChar(text[end]))
        {
            end++;
        }

        return (start, Math.Max(1, end - start));
    }

    internal void SearchMoveToGroupForTest(bool forward) => _search.MoveToGroup(forward);

    internal void SearchCycleTabForTest(bool forward) => _search.CycleTab(forward);

    internal string? SearchActiveKindFilterForTest => _search.ActiveKindFilterForTest;

    internal int SearchSelectedIndexForTest => _search.SelectedIndexForTest;

    internal BookmarksListView? BookmarksListViewForTest { get; private set; }

    internal BookmarksListView BuildBookmarksListViewForTest() => BuildBookmarksListView();

    internal int CaretLineForTest => _editor.TextArea.Caret.Line;

    internal int CaretColumnForTest => _editor.TextArea.Caret.Column;

    internal void SetCaretForTest(int line, int column)
    {
        var safeLine = Math.Clamp(line, 1, _editor.Document.LineCount);
        var maxColumn = _editor.Document.GetLineByNumber(safeLine).Length + 1;
        _editor.TextArea.Caret.Line = safeLine;
        _editor.TextArea.Caret.Column = Math.Clamp(column, 1, maxColumn);
    }

    internal BookmarkViewOptions BookmarkOptionsForTest => _bookmarkOptions;

    internal int BookmarkTabCountForTest => _bookmarkTabs.Count;

    internal void CreateBookmarkOnCaretForTest() => CreateBookmarkOnCaret();

    internal string? AddAnotherBookmarkSlotForTest() => AddAnotherBookmarkSlot();

    internal void BookmarkOpenTabsForTest() => BookmarkOpenTabs();

    internal void SwitcherIterateForTest() => SwitcherIterate();

    internal void ToggleSwitcherChangedOnlyForTest() => ToggleSwitcherChangedOnly();

    internal bool SwitcherChangedOnlyForTest => _switcher.ChangedOnly;

    internal void OpenSearchEverywhereToolbarForTest() => OpenSearchEverywhereToolbar();

    internal void ShowOccurrencesInFileForTest() => PrepareOccurrenceWindow();

    internal int OccurrenceCountForTest => _occurrenceWindow?.CountForTest ?? 0;

    internal BookmarksListView? CurrentBookmarkViewForTest => _bookmarksView;
}
