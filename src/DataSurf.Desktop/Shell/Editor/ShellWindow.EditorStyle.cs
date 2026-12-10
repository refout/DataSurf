using Avalonia.Media;
using AvaloniaEdit;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 编辑器设置消费侧接线：字体族/字号/行高/连字/折叠/智能键在初始化与 ApplySettings 时统一落编辑器。
/// 光标形状与闪烁：AvaloniaEdit 12.0 的 <c>Caret</c> 未暴露形状/闪烁 API，暂不可接线（见报告限制项）；
/// 光标颜色取 <see cref="Palette.Accent"/>，与正文 <see cref="Palette.Code"/> 拉开 ≥3 色阶。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>把偏好里的编辑器外观与智能键口径落到当前编辑器；新开页签复用同一编辑器时同样生效。</summary>
    private void ApplyEditorSettings()
    {
        _editor.FontFamily = FontFamily.Parse(EditorFontFamily());
        _editor.FontSize = _settings.EditorFontSize;
        _editor.Options.LineHeightFactor = _settings.EditorLineHeight;
        _editor.Options.IndentationSize = _settings.EditorTabWidth;
        ApplyWordWrap(_editor, _settings.EditorSoftWrap);
        ApplyWhitespace(_editor, _settings.EditorShowWhitespace);
        ApplyLigatures(_editor, _settings.EditorLigatures);
        _editor.TextArea.CaretBrush = Palette.Accent;
    }

    private string EditorFontFamily() =>
        string.IsNullOrWhiteSpace(_settings.EditorFontFamily) ? Palette.MonoFont : _settings.EditorFontFamily;

    private static void ApplyLigatures(TextEditor editor, bool enabled)
    {
        editor.FontFeatures = enabled
            ? new FontFeatureCollection { new FontFeature { Tag = "liga", Value = 1 } }
            : new FontFeatureCollection();
    }

    private static void ApplyWordWrap(TextEditor editor, bool enabled) =>
        editor.WordWrap = enabled;

    private static void ApplyWhitespace(TextEditor editor, bool enabled)
    {
        editor.Options.ShowSpaces = enabled;
        editor.Options.ShowTabs = enabled;
        editor.Options.ShowEndOfLine = enabled;
    }
}
