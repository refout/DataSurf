using Avalonia.Controls;

namespace DataSurf.Desktop.Workspace.Favorites;

internal sealed partial class FavoritesToolWindow : Window
{
    /// <summary>当前收藏条数，自检回读用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int CountForTest => _model.All.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal FavoriteTarget? SelectedForTest => Selected();

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool AddForTest(FavoriteTarget target)
    {
        var added = _model.Add(target);
        Refresh();
        return added;
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool RemoveSelectedForTest() => RemoveSelected();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void OpenSelectedForTest() => OpenSelected();

}
