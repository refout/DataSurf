using Avalonia.Controls;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Settings;

internal sealed partial class SettingsWindow
{
    private TextBox _editorFontFamily = null!;
    private ComboBox _editorFontSize = null!;
    private ComboBox _editorLineHeight = null!;
    private ComboBox _editorTabWidth = null!;
    private CheckBox _editorSoftWrap = null!;
    private CheckBox _editorShowWhitespace = null!;
    private CheckBox _editorLigatures = null!;
    private ComboBox _editorCursorStyle = null!;
    private CheckBox _editorCursorBlink = null!;
    private CheckBox _editorFolding = null!;

    /// <summary>编辑器字体、行高、连字、光标与折叠卡片。</summary>
    private Control BuildEditorFontCard()
    {
        _editorFontFamily = TextBoxInput(_draft.EditorFontFamily);
        _editorFontFamily.TextChanged += (_, _) =>
        {
            SyncEditorFontFamilyForTest();
            MarkDirty();
        };

        _editorFontSize = Choice(new[] { "12", "13", "14", "15" }, Math.Clamp((int)_draft.EditorFontSize - 12, 0, 3));
        _editorFontSize.SelectionChanged += (_, _) =>
        {
            _draft.EditorFontSize = 12 + Math.Clamp(_editorFontSize.SelectedIndex, 0, 3);
            MarkDirty();
        };

        _editorLineHeight = Choice(new[] { "1.2", "1.5", "1.8", "2.0" }, LineHeightIndex(_draft.EditorLineHeight));
        _editorLineHeight.SelectionChanged += (_, _) =>
        {
            _draft.EditorLineHeight = LineHeightValue(_editorLineHeight.SelectedIndex);
            MarkDirty();
        };

        _editorTabWidth = Choice(new[] { "2", "4", "8" }, TabWidthIndex(_draft.EditorTabWidth));
        _editorTabWidth.SelectionChanged += (_, _) =>
        {
            _draft.EditorTabWidth = TabWidthValue(_editorTabWidth.SelectedIndex);
            MarkDirty();
        };

        _editorSoftWrap = Check(Ui.T("Soft Wrap"), _draft.EditorSoftWrap);
        _editorSoftWrap.IsCheckedChanged += (_, _) =>
        {
            _draft.EditorSoftWrap = _editorSoftWrap.IsChecked == true;
            MarkDirty();
        };
        var softWrapRow = RegisterCheck(EditorPageKey, _editorSoftWrap, new[] { "soft wrap", "wrap" });

        _editorShowWhitespace = Check(Ui.T("Show Whitespace"), _draft.EditorShowWhitespace);
        _editorShowWhitespace.IsCheckedChanged += (_, _) =>
        {
            _draft.EditorShowWhitespace = _editorShowWhitespace.IsChecked == true;
            MarkDirty();
        };
        var showWhitespaceRow = RegisterCheck(EditorPageKey, _editorShowWhitespace, new[] { "whitespace", "spaces" });

        _editorLigatures = Check(Ui.T("Ligatures"), _draft.EditorLigatures);
        _editorLigatures.IsCheckedChanged += (_, _) =>
        {
            _draft.EditorLigatures = _editorLigatures.IsChecked == true;
            MarkDirty();
        };
        var ligaturesRow = RegisterCheck(EditorPageKey, _editorLigatures, new[] { "ligatures" });

        _editorCursorStyle = Choice(new[] { Ui.T("Cursor Line"), Ui.T("Cursor Block"), Ui.T("Cursor Underscore") },
            CursorStyleIndex(_draft.CursorStyle));
        _editorCursorStyle.SelectionChanged += (_, _) =>
        {
            _draft.CursorStyle = _editorCursorStyle.SelectedIndex switch
            {
                1 => "block",
                2 => "underscore",
                _ => "line",
            };
            MarkDirty();
        };

        _editorCursorBlink = Check(Ui.T("Cursor Blink"), _draft.CursorBlink);
        _editorCursorBlink.IsCheckedChanged += (_, _) =>
        {
            _draft.CursorBlink = _editorCursorBlink.IsChecked == true;
            MarkDirty();
        };
        var cursorBlinkRow = RegisterCheck(EditorPageKey, _editorCursorBlink, new[] { "cursor", "blink" });

        _editorFolding = Check(Ui.T("Folding"), _draft.FoldingEnabled);
        _editorFolding.IsCheckedChanged += (_, _) =>
        {
            _draft.FoldingEnabled = _editorFolding.IsChecked == true;
            MarkDirty();
        };
        var foldingRow = RegisterCheck(EditorPageKey, _editorFolding, new[] { "folding" });

        return Card(Ui.T("Font and Caret Card"),
            RegisterRow(EditorPageKey, Ui.T("Font Family"), _editorFontFamily, null, new[] { "font family", "editor font" }),
            RegisterRow(EditorPageKey, Ui.T("Font Size"), _editorFontSize, null, new[] { "font size" }),
            RegisterRow(EditorPageKey, Ui.T("Line Height"), _editorLineHeight, null, new[] { "line height" }),
            RegisterRow(EditorPageKey, Ui.T("Tab Width"), _editorTabWidth, "editorTabWidth", new[] { "tab width", "indent" }),
            softWrapRow,
            showWhitespaceRow,
            ligaturesRow,
            RegisterRow(EditorPageKey, Ui.T("Cursor Style"), _editorCursorStyle, null, new[] { "cursor" }),
            cursorBlinkRow,
            foldingRow);
    }

    /// <summary>
    /// 自检接缝：把字体族控件当前值同步进草稿。未挂载到可视树时文本框 TextChanged 不触发，
    /// 无头回归经此接缝走与事件处理器相同的写入口径；产品代码不得调用。
    /// </summary>
    internal void SyncEditorFontFamilyForTest() =>
        _draft.EditorFontFamily = _editorFontFamily.Text?.Trim() ?? string.Empty;

    private static int LineHeightIndex(double height) => height switch
    {
        <= 1.2 => 0,
        <= 1.5 => 1,
        <= 1.8 => 2,
        _ => 3,
    };

    private static double LineHeightValue(int index) => index switch
    {
        0 => 1.2,
        1 => 1.5,
        2 => 1.8,
        _ => 2.0,
    };

    private static int TabWidthIndex(int width) => width <= 2 ? 0 : width <= 4 ? 1 : 2;

    private static int TabWidthValue(int index) => index switch
    {
        0 => 2,
        1 => 4,
        _ => 8,
    };

    private static int CursorStyleIndex(string style) => style.ToLowerInvariant() switch
    {
        "block" => 1,
        "underscore" => 2,
        _ => 0,
    };
}
