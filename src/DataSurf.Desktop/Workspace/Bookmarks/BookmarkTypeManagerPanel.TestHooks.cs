using Avalonia.Controls;

namespace DataSurf.Desktop.Workspace.Bookmarks;

internal sealed partial class BookmarkTypeManagerPanel : Window
{
    /// <summary>当前类型条数，自检回读用。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int TypeCountForTest => _model.Types.Count;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string? SelectedTypeIdForTest => Selected()?.Id;

    // 仅供测试/自检使用：产品代码不得调用。
    internal BookmarkTypeRecord? CreateForTest(string name, string color, string group) =>
        _model.Create(name, color, group);

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool DeleteSelectedForTest() => DeleteSelected();

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool RenameSelectedForTest(string name) =>
        Selected() is { } type && _model.Rename(type.Id, name);

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool SetColorSelectedForTest(string color) =>
        Selected() is { } type && _model.SetColor(type.Id, color);

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool SetGroupSelectedForTest(string group) =>
        Selected() is { } type && _model.SetGroup(type.Id, group);

    /// <summary>把一条书签重写到选中类型，返回带类型信息的新条目。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal BookmarkEntry RewriteTypeForTest(BookmarkEntry entry) =>
        Selected() is { } type ? _model.AssignType(entry, type.Id) : entry;

}
