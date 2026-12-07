using System.Security.Cryptography;
using System.Text;
using Avalonia.Controls;
using DataSurf.Core.Bookmarks;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 编号 / 字母书签槽位：0 与 C–Z 每个键位独立打书、跳回，槽位带行、列与描述，
/// 变更即时落盘到 <see cref="BookmarkSlotStore"/>，跨进程重启后按文档键还原。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>B3 批次交付的槽位键：数字 0 加字母 C–Z（A、B 早前批次已落地，一并保留）。</summary>
    internal static readonly IReadOnlyList<string> BookmarkSlotKeys = new[]
    {
        "0", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "P", "Q",
        "R", "S", "T", "U", "V", "W", "X", "Y", "Z",
    };

    private readonly Dictionary<QueryDocument, Dictionary<string, BookmarkSlotEntry>> _letterBookmarkSlots = new();
    private readonly Dictionary<QueryDocument, string> _documentKeys = new();

    private Dictionary<string, BookmarkSlotEntry> ActiveBookmarkSlots()
    {
        if (_activeQuery is null)
        {
            return new Dictionary<string, BookmarkSlotEntry>(StringComparer.Ordinal);
        }

        if (!_letterBookmarkSlots.TryGetValue(_activeQuery, out var slots))
        {
            slots = new Dictionary<string, BookmarkSlotEntry>(StringComparer.Ordinal);
            HydrateSlots(_activeQuery, slots);
            _letterBookmarkSlots[_activeQuery] = slots;
        }

        return slots;
    }

    /// <summary>在当前编辑器行切换槽位书签：已有同槽位书签则移除，否则按当前光标行列记下。</summary>
    /// <returns>打上返回 <see langword="true"/>，取消返回 <see langword="false"/>。</returns>
    private bool ToggleBookmarkSlot(string slot)
    {
        if (_activeQuery is null)
        {
            SetStatus("表数据页不能加书签", error: true);
            return false;
        }

        var caret = _editor.TextArea.Caret;
        var line = caret.Line;
        var column = caret.Column;
        var slots = ActiveBookmarkSlots();
        if (slots.TryGetValue(slot, out var existing) && existing.Line == line)
        {
            slots.Remove(slot);
            PersistActiveSlots();
            RefreshBookmarks();
            SetStatus("已移除书签 " + slot + "：第 " + line + " 行");
            return false;
        }

        var description = existing?.DescriptionOrEmpty ?? string.Empty;
        slots[slot] = new BookmarkSlotEntry(line, column, description);
        PersistActiveSlots();
        RefreshBookmarks();
        SetStatus("书签 " + slot + " → 第 " + line + " 行");
        return true;
    }

    /// <summary>跳回指定槽位书签，恢复光标行与列；槽位未设置时给状态栏确定反馈，不静默无反应。</summary>
    /// <returns>命中书签返回 <see langword="true"/>，未设置返回 <see langword="false"/>。</returns>
    private bool GoToBookmarkSlot(string slot)
    {
        if (!ActiveBookmarkSlots().TryGetValue(slot, out var entry))
        {
            SetStatus("书签 " + slot + " 未设置");
            return false;
        }

        var line = Math.Clamp(entry.Line, 1, _editor.Document.LineCount);
        var maxColumn = _editor.Document.GetLineByNumber(line).Length + 1;
        _editor.TextArea.Caret.Line = line;
        _editor.TextArea.Caret.Column = Math.Clamp(entry.Column, 1, maxColumn);
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();
        SetStatus("跳到书签 " + slot);
        return true;
    }

    /// <summary>编辑当前行书签的描述：改完同步到落盘存储、书签列表与边栏标记。</summary>
    private async void EditBookmark()
    {
        var slot = SlotAtCaretLine();
        if (slot is null)
        {
            SetStatus("当前行没有可编辑的书签", error: true);
            return;
        }

        var slots = ActiveBookmarkSlots();
        var current = slots[slot];
        var description = await PromptWindow.ShowAsync(this, "编辑书签", "书签描述", current.DescriptionOrEmpty, "保存");
        if (description is null)
        {
            return;
        }

        slots[slot] = current with { Description = description.Trim() };
        PersistActiveSlots();
        RefreshBookmarks();
        SetStatus("已更新书签 " + slot + " 描述");
    }

    private string? SlotAtCaretLine()
    {
        var line = _editor.TextArea.Caret.Line;
        foreach (var (slot, entry) in ActiveBookmarkSlots())
        {
            if (entry.Line == line)
            {
                return slot;
            }
        }

        return null;
    }

    private void HydrateSlots(QueryDocument query, Dictionary<string, BookmarkSlotEntry> slots)
    {
        var documentKey = DocumentKeyFor(query);
        foreach (var (slot, entry) in BookmarkSlotStore.Default.ForDocument(documentKey))
        {
            slots[slot] = entry;
        }
    }

    private void PersistActiveSlots()
    {
        if (_activeQuery is null)
        {
            return;
        }

        var documentKey = DocumentKeyFor(_activeQuery);
        var stored = BookmarkSlotStore.Default.ForDocument(documentKey);
        foreach (var slot in stored.Keys.ToList())
        {
            BookmarkSlotStore.Default.Remove(documentKey, slot);
        }

        foreach (var (slot, entry) in ActiveBookmarkSlots())
        {
            BookmarkSlotStore.Default.Set(documentKey, slot, entry.Line, entry.Column, entry.DescriptionOrEmpty);
        }
    }

    private string DocumentKeyFor(QueryDocument query)
    {
        if (_documentKeys.TryGetValue(query, out var cached))
        {
            return cached;
        }

        string key;
        if (!string.IsNullOrEmpty(query.FilePath))
        {
            key = "file:" + query.FilePath;
        }
        else
        {
            var text = _editor.Text ?? query.Text ?? string.Empty;
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));
            key = "doc:" + Convert.ToHexString(hash)[..16].ToLowerInvariant();
        }

        _documentKeys[query] = key;
        return key;
    }

    private void SetBookmarkLetter(char letter) =>
        ToggleBookmarkSlot(BookmarkMnemonic.Normalize(letter).ToString());

    private void GoToBookmarkLetter(char letter) =>
        GoToBookmarkSlot(BookmarkMnemonic.Normalize(letter).ToString());

    private MenuItem BuildBookmarkLetterMenu()
    {
        var root = new MenuItem { Header = "字母 / 编号书签" };
        var set = new MenuItem { Header = "设置书签" };
        var go = new MenuItem { Header = "跳到书签" };
        foreach (var slot in BookmarkSlotKeys)
        {
            var captured = slot;
            var setItem = new MenuItem { Header = "Ctrl+Shift+" + captured };
            setItem.Click += (_, _) => ToggleBookmarkSlot(captured);
            set.Items.Add(setItem);

            var goItem = new MenuItem { Header = "Ctrl+" + captured };
            goItem.Click += (_, _) => GoToBookmarkSlot(captured);
            go.Items.Add(goItem);
        }

        root.Items.Add(set);
        root.Items.Add(go);
        var edit = new MenuItem { Header = "编辑当前行书签…" };
        edit.Click += (_, _) => EditBookmark();
        root.Items.Add(edit);
        return root;
    }

    internal IReadOnlyDictionary<string, BookmarkSlotEntry> LetterSlotsForTest() => ActiveBookmarkSlots();

    internal void SetBookmarkLetterForTest(char letter) => ToggleBookmarkSlot(letter.ToString());

    internal void GoToBookmarkLetterForTest(char letter) => GoToBookmarkSlot(letter.ToString());

    internal void AssignMnemonicForTest(char letter) => ToggleBookmarkSlot(letter.ToString());

    internal bool ToggleBookmarkSlotForTest(string slot) => ToggleBookmarkSlot(slot);

    internal bool GoToBookmarkSlotForTest(string slot) => GoToBookmarkSlot(slot);

    internal string? BookmarkDescriptionForTest(string slot) =>
        ActiveBookmarkSlots().TryGetValue(slot, out var entry) ? entry.DescriptionOrEmpty : null;

    internal void SetBookmarkDescriptionForTest(string slot, string description)
    {
        var slots = ActiveBookmarkSlots();
        if (!slots.TryGetValue(slot, out var entry))
        {
            return;
        }

        slots[slot] = entry with { Description = description };
        PersistActiveSlots();
        RefreshBookmarks();
    }
}
