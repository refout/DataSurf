using Avalonia.Controls;
using DataSurf.Core.History;

namespace DataSurf.Desktop.Workspace.History;

internal sealed partial class LocalHistoryWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal int CountForTest => _entries.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal EditorHistoryEntry? SelectedForTest =>
        _list.SelectedIndex >= 0 && _list.SelectedIndex < _entries.Count
            ? _entries[_list.SelectedIndex]
            : null;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string? PreviewForTest => _preview.Text;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SelectForTest(int index) => _list.SelectedIndex = index;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void LoadForTest() => Load();

    // 仅供测试/自检使用：产品代码不得调用。
    internal string? RestoreSelectedContentForTest() =>
        SelectedForTest is { } entry ? _store.Read(_source, entry.Id) : null;

}
