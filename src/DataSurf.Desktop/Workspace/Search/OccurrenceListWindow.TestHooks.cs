using Avalonia.Controls;

namespace DataSurf.Desktop.Workspace.Search;

internal sealed partial class OccurrenceListWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal int CountForTest => _entries.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int SelectedLineForTest =>
        _list.SelectedIndex >= 0 && _list.SelectedIndex < _entries.Count
            ? _entries[_list.SelectedIndex].Line
            : -1;

    // 仅供测试/自检使用：产品代码不得调用。
    internal void ActivateForTest() => ActivateCurrent();

}
