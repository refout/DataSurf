using Avalonia.Controls;

namespace DataSurf.Desktop.Workspace.Switcher;

internal sealed partial class SwitcherOverlay : Border
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal int CountForTest => _shown.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal int AllCountForTest => _items.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool ChangedOnlyForTest => _changedOnly;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string SelectedTitleForTest =>
        _list.SelectedIndex >= 0 && _list.SelectedIndex < _shown.Count
            ? _shown[_list.SelectedIndex].Title
            : string.Empty;

}
