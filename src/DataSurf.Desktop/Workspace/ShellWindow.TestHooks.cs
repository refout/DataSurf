using AvaloniaEdit;

namespace DataSurf.Desktop.Shell.Chrome;

internal sealed partial class ShellWindow
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal SearchPalette SearchPaletteForTest => _search;

    // 仅供测试/自检使用：产品代码不得调用。
    internal TextEditor EditorForTest => _editor;

    // 仅供测试/自检使用：产品代码不得调用。
    internal FavoritesModel FavoritesModelForTest => _favoritesModel ??= new FavoritesModel(_settings);

}
