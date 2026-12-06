using Avalonia.Controls;

namespace DataSurf.Desktop.Shell;

/// <summary>
/// 字母书签槽位：与既有数字槽位并行，按查询页保存 A–Z → 行号。
/// 菜单装配挂在导航菜单的“编号书签”子菜单旁，动作本体复用编辑器光标与刷新路径。
/// </summary>
internal sealed partial class ShellWindow
{
    private readonly Dictionary<QueryDocument, Dictionary<char, int>> _bookmarkLetters = new();

    private Dictionary<char, int> ActiveLetterSlots()
    {
        if (_activeQuery is null)
        {
            return new Dictionary<char, int>();
        }

        if (!_bookmarkLetters.TryGetValue(_activeQuery, out var slots))
        {
            slots = new Dictionary<char, int>();
            _bookmarkLetters[_activeQuery] = slots;
        }

        return slots;
    }

    private void SetBookmarkLetter(char letter)
    {
        if (_activeQuery is null)
        {
            SetStatus("表数据页不能加书签", error: true);
            return;
        }

        var normalized = BookmarkMnemonic.Normalize(letter);
        ActiveLetterSlots()[normalized] = _editor.TextArea.Caret.Line;
        RefreshBookmarks();
        SetStatus("书签 " + normalized + " → 第 " + _editor.TextArea.Caret.Line + " 行");
    }

    private void GoToBookmarkLetter(char letter)
    {
        var normalized = BookmarkMnemonic.Normalize(letter);
        if (!ActiveLetterSlots().TryGetValue(normalized, out var line))
        {
            SetStatus("书签 " + normalized + " 未设置");
            return;
        }

        _editor.TextArea.Caret.Line = Math.Clamp(line, 1, _editor.Document.LineCount);
        _editor.TextArea.Caret.Column = 1;
        _editor.TextArea.Caret.BringCaretToView();
        _editor.Focus();
        SetStatus("跳到书签 " + normalized);
    }

    private void ClearBookmarkLetters()
    {
        if (_activeQuery is not null)
        {
            _bookmarkLetters.Remove(_activeQuery);
        }

        RefreshBookmarks();
        SetStatus("字母书签已清除");
    }

    private MenuItem BuildBookmarkLetterMenu()
    {
        var root = new MenuItem { Header = "字母书签" };
        var set = new MenuItem { Header = "设置字母书签" };
        var go = new MenuItem { Header = "跳到字母书签" };
        foreach (var letter in BookmarkMnemonic.Letters)
        {
            var captured = letter;
            var setItem = new MenuItem { Header = captured.ToString() };
            setItem.Click += (_, _) => SetBookmarkLetter(captured);
            set.Items.Add(setItem);

            var goItem = new MenuItem { Header = captured.ToString() };
            goItem.Click += (_, _) => GoToBookmarkLetter(captured);
            go.Items.Add(goItem);
        }

        root.Items.Add(set);
        root.Items.Add(go);
        return root;
    }

    internal IReadOnlyDictionary<char, int> LetterSlotsForTest() => ActiveLetterSlots();

    internal void SetBookmarkLetterForTest(char letter) => SetBookmarkLetter(letter);

    internal void GoToBookmarkLetterForTest(char letter) => GoToBookmarkLetter(letter);

    internal void AssignMnemonicForTest(char letter) => SetBookmarkLetter(letter);
}
