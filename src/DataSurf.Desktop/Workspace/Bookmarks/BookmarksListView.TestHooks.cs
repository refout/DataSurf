using Avalonia.Controls;

namespace DataSurf.Desktop.Workspace.Bookmarks;

internal sealed partial class BookmarksListView : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal int CountForTest => _entries.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int SelectedLineForTest =>
        _list.SelectedIndex >= 0 && _list.SelectedIndex < _entries.Count
            ? _entries[_list.SelectedIndex].Line
            : -1;

    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<string> OrderLabelsForTest => _entries.Select(static entry => entry.Label).ToArray();

    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<int> OrderLinesForTest => _entries.Select(static entry => entry.Line).ToArray();

    // 仅供测试/自检使用：产品代码不得调用。
    internal BookmarkViewOptions OptionsForTest => _options;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void PreviewSelectedForTest() => PreviewSelected();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void OpenSelectedForTest() => OpenSelected();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void RenameSelectedForTest(string label) => ApplyRename(SelectedEntry(), label);

    // 仅供测试/自检使用：产品代码不得调用。
    internal void MoveSelectedForTest(int delta) => MoveSelected(delta);

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SortForTest() => SortByLine();

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool DeleteSelectedForTest() => RemoveEntry(SelectedEntry());

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SelectLineForTest(int line) => SelectLine(line);

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool GroupedForTest => _options.GroupByLine;

}
