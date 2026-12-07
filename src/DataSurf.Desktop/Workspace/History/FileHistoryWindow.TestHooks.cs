using Avalonia.Controls;

namespace DataSurf.Desktop.Workspace.History;

internal sealed partial class FileHistoryWindow : Window
{
    /// <summary>自检：选中第 index 个版本，读出 diff 与恢复按钮文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SelectForTest(int index)
    {
        _list.SelectedIndex = index;
        Console.WriteLine("HISTORY_ITEMS=" + _versions.Count + " RESTORE=" + _restoreButton.Content + " DIFF_LINES=" + (_diff.Text ?? string.Empty).Split('\n').Length);
    }

}
