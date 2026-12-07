using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;

namespace DataSurf.Desktop.Workspace.Search;

/// <summary>
/// 文件内用法高亮的底色转换器。高亮区间由控制器回写，主题切换只改这里的刷子。
/// </summary>
internal sealed class UsageHighlightTransformer : DocumentColorizingTransformer
{
    private static readonly IBrush Mark = new SolidColorBrush(Color.FromArgb(88, 214, 174, 88));

    private List<UsageMatch> _matches = new();

    /// <summary>替换当前高亮的匹配区间；传空列表即清除全部高亮。</summary>
    public void SetHighlights(IReadOnlyList<UsageMatch> matches)
    {
        _matches = matches.ToList();
    }

    /// <summary>清除全部高亮区间。</summary>
    public void Clear() => _matches.Clear();

    /// <summary>当前高亮条数，自检回读用。</summary>
    public int Count => _matches.Count;

    protected override void ColorizeLine(DocumentLine line)
    {
        var lineStart = line.Offset;
        var lineEnd = line.EndOffset;
        foreach (var match in _matches)
        {
            var start = Math.Max(match.Offset, lineStart);
            var end = Math.Min(match.Offset + match.Length, lineEnd);
            if (start >= end)
            {
                continue;
            }

            ChangeLinePart(start, end, element => element.TextRunProperties.SetBackgroundBrush(Mark));
        }
    }
}

/// <summary>
/// 用法高亮回写控制器：取编辑器当前选中词 / 光标单词，按所选文本上下文口径过滤后，
/// 把匹配区间写进 <see cref="UsageHighlightTransformer"/> 并重绘编辑器。
/// 查找复用 <see cref="OccurrenceFinder"/>，词法分类复用 <see cref="SearchContextModel"/>。
/// </summary>
internal sealed class UsageHighlightController
{
    private readonly TextEditor _editor;
    private readonly UsageHighlightTransformer _transformer;

    public UsageHighlightController(TextEditor editor)
    {
        _editor = editor;
        _transformer = new UsageHighlightTransformer();
        _editor.TextArea.TextView.LineTransformers.Add(_transformer);
    }

    /// <summary>文本上下文口径：由搜索面板的选择回写。</summary>
    public SearchTextContext Context { get; set; } = SearchTextContext.Anywhere;

    /// <summary>最近一次高亮的匹配条数。</summary>
    public int LastHighlightCount { get; private set; }

    /// <summary>当前高亮转换器实例，供自检回读条数。</summary>
    internal UsageHighlightTransformer Transformer => _transformer;

    /// <summary>在当前文件内高亮当前词 / 选中文本的全部用法，返回高亮条数。</summary>
    public int HighlightActiveUsage()
    {
        var text = _editor.Text ?? string.Empty;
        var needle = CurrentSelectionOrWord(text);
        var matches = SearchContextModel.FilterOccurrences(text, needle, Context);
        _transformer.SetHighlights(matches);
        LastHighlightCount = matches.Count;
        _editor.TextArea.TextView.InvalidateVisual();
        return matches.Count;
    }

    /// <summary>自检用：按显式词高亮，不依赖当前选区或光标位置。</summary>
    internal int HighlightForTest(string needle)
    {
        var matches = SearchContextModel.FilterOccurrences(_editor.Text ?? string.Empty, needle, Context);
        _transformer.SetHighlights(matches);
        LastHighlightCount = matches.Count;
        _editor.TextArea.TextView.InvalidateVisual();
        return matches.Count;
    }

    /// <summary>清除编辑器内的用法高亮。</summary>
    public void ClearHighlight()
    {
        _transformer.Clear();
        LastHighlightCount = 0;
        _editor.TextArea.TextView.InvalidateVisual();
    }

    private string CurrentSelectionOrWord(string text)
    {
        var selection = _editor.TextArea.Selection;
        if (!selection.IsEmpty)
        {
            return selection.GetText();
        }

        var caret = Math.Clamp(_editor.TextArea.Caret.Offset, 0, text.Length);
        var start = caret;
        var end = caret;
        while (start > 0 && IsWordChar(text[start - 1]))
        {
            start--;
        }

        while (end < text.Length && IsWordChar(text[end]))
        {
            end++;
        }

        return text[start..end];
    }

    private static bool IsWordChar(char c) =>
        char.IsLetterOrDigit(c) || c is '_' or '$' or '@';
}
