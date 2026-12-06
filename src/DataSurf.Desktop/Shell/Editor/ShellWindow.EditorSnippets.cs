using DataSurf.Editor;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// SQL 模板接线：输入模板前缀按 Tab 展开，占位符用 Tab 逐个跳转；
/// 模板正文与占位符区间由 <see cref="SqlSnippetCatalog"/> 计算，本类只管编辑器替换与选区。
/// </summary>
internal sealed partial class ShellWindow
{
    private IReadOnlyList<SnippetPlaceholder> _snippetPlaceholders = Array.Empty<SnippetPlaceholder>();
    private int _snippetIndex = -1;

    /// <summary>编辑器内按 Tab：先在未展开的占位符间跳转，跳完再尝试展开模板前缀。</summary>
    internal bool TryHandleEditorTab()
    {
        if (_snippetPlaceholders.Count > 0)
        {
            return CyclePlaceholder();
        }

        return TryExpandSnippet();
    }

    private bool TryExpandSnippet()
    {
        var text = _editor.Text ?? string.Empty;
        var caret = _editor.TextArea.Caret.Offset;
        var prefixLength = PrefixLength(text, caret);
        if (prefixLength == 0)
        {
            return false;
        }

        var prefix = text.Substring(caret - prefixLength, prefixLength);
        var snippet = SqlSnippetCatalog.MatchPrefix(prefix);
        if (snippet is null)
        {
            return false;
        }

        var expansion = SqlSnippetCatalog.Expand(snippet);
        var insertAt = caret - prefixLength;
        _suppressAutoComplete = true;
        _editor.Document.Replace(insertAt, prefixLength, expansion.Text);
        _suppressAutoComplete = false;

        _snippetPlaceholders = expansion.Placeholders
            .Select(placeholder => new SnippetPlaceholder(
                placeholder.Index,
                insertAt + placeholder.Offset,
                placeholder.Length,
                placeholder.Hint))
            .ToArray();
        _snippetIndex = -1;
        SelectNextPlaceholder();
        return true;
    }

    private bool CyclePlaceholder()
    {
        if (_snippetIndex + 1 >= _snippetPlaceholders.Count)
        {
            ClearPlaceholders();
            return false;
        }

        SelectNextPlaceholder();
        return true;
    }

    private void SelectNextPlaceholder()
    {
        _snippetIndex++;
        if (_snippetIndex >= _snippetPlaceholders.Count)
        {
            ClearPlaceholders();
            return;
        }

        var placeholder = _snippetPlaceholders[_snippetIndex];
        _editor.Select(placeholder.Offset, placeholder.Length);
        _editor.TextArea.Caret.Offset = placeholder.Offset;
        _editor.TextArea.Caret.BringCaretToView();
    }

    private void ClearPlaceholders()
    {
        _snippetPlaceholders = Array.Empty<SnippetPlaceholder>();
        _snippetIndex = -1;
    }

    /// <summary>自检/外部改文用：清掉上一次模板留下的占位符区间，避免旧偏移落到新文档上。</summary>
    internal void ClearSnippetStateForTest() => ClearPlaceholders();

    /// <summary>自检用：当前占位符数量。</summary>
    internal int SnippetPlaceholderCountForTest => _snippetPlaceholders.Count;
}
