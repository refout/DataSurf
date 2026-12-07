using DataSurf.Desktop.Editors.Gutter;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 括号/引号配对高亮接线：光标移动或文本变化时重算配对，交给 <see cref="EditorPairRenderer"/> 画底色。
/// 未闭合项同时由诊断层报红，这里只负责光标旁的配对提示。
/// </summary>
internal sealed partial class ShellWindow
{
    private EditorPairRenderer? _pairRenderer;
    private EditorIndentGuideRenderer? _guideRenderer;

    private void InitEditorPair()
    {
        _pairRenderer = new EditorPairRenderer(_editor);
        _guideRenderer = new EditorIndentGuideRenderer(_editor);
        _editor.TextArea.Caret.PositionChanged += (_, _) => RefreshPairHighlight();
        _editor.TextChanged += (_, _) => RefreshPairHighlight();
    }

    private void RefreshPairHighlight() =>
        _pairRenderer?.Refresh(_editor.Text ?? string.Empty, _editor.TextArea.Caret.Offset);

}
