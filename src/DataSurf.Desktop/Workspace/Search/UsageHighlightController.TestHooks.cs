namespace DataSurf.Desktop.Workspace.Search;

internal sealed partial class UsageHighlightController
{
    /// <summary>自检用：按显式词高亮，不依赖当前选区或光标位置。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int HighlightForTest(string needle)
    {
        var matches = SearchContextModel.FilterOccurrences(_editor.Text ?? string.Empty, needle, Context);
        _transformer.SetHighlights(matches);
        LastHighlightCount = matches.Count;
        _editor.TextArea.TextView.InvalidateVisual();
        return matches.Count;
    }

}
