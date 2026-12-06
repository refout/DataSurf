using Avalonia.Controls;

namespace DataSurf.Desktop.Shell;

internal sealed partial class SettingsWindow
{
    /// <summary>编辑器字体、行高、连字、光标与折叠卡片。</summary>
    private Control BuildEditorFontCard()
    {
        var fontFamily = TextBoxInput(_draft.EditorFontFamily);
        fontFamily.TextChanged += (_, _) =>
        {
            _draft.EditorFontFamily = fontFamily.Text?.Trim() ?? string.Empty;
            MarkDirty();
        };

        var fontSize = Choice(new[] { "12", "13", "14", "15" }, Math.Clamp((int)_draft.EditorFontSize - 12, 0, 3));
        fontSize.SelectionChanged += (_, _) =>
        {
            _draft.EditorFontSize = 12 + Math.Clamp(fontSize.SelectedIndex, 0, 3);
            MarkDirty();
        };

        var lineHeight = Choice(new[] { "1.2", "1.5", "1.8", "2.0" }, LineHeightIndex(_draft.EditorLineHeight));
        lineHeight.SelectionChanged += (_, _) =>
        {
            _draft.EditorLineHeight = LineHeightValue(lineHeight.SelectedIndex);
            MarkDirty();
        };

        var ligatures = Check("启用连字", _draft.EditorLigatures);
        ligatures.IsCheckedChanged += (_, _) =>
        {
            _draft.EditorLigatures = ligatures.IsChecked == true;
            MarkDirty();
        };
        var ligaturesRow = RegisterCheck(EditorPageKey, ligatures, new[] { "连字", "ligatures" });

        var cursorStyle = Choice(new[] { "线条", "块状", "下划线" }, CursorStyleIndex(_draft.CursorStyle));
        cursorStyle.SelectionChanged += (_, _) =>
        {
            _draft.CursorStyle = cursorStyle.SelectedIndex switch
            {
                1 => "block",
                2 => "underscore",
                _ => "line",
            };
            MarkDirty();
        };

        var cursorBlink = Check("光标闪烁", _draft.CursorBlink);
        cursorBlink.IsCheckedChanged += (_, _) =>
        {
            _draft.CursorBlink = cursorBlink.IsChecked == true;
            MarkDirty();
        };
        var cursorBlinkRow = RegisterCheck(EditorPageKey, cursorBlink, new[] { "光标", "闪烁", "blink" });

        var folding = Check("启用代码折叠", _draft.FoldingEnabled);
        folding.IsCheckedChanged += (_, _) =>
        {
            _draft.FoldingEnabled = folding.IsChecked == true;
            MarkDirty();
        };
        var foldingRow = RegisterCheck(EditorPageKey, folding, new[] { "折叠", "folding" });

        return Card("字体与光标",
            RegisterRow(EditorPageKey, "字体族", fontFamily, null, new[] { "字体", "font family", "editor font" }),
            RegisterRow(EditorPageKey, "字号", fontSize, null, new[] { "字号", "font size" }),
            RegisterRow(EditorPageKey, "行高", lineHeight, null, new[] { "行高", "line height" }),
            ligaturesRow,
            RegisterRow(EditorPageKey, "光标样式", cursorStyle, null, new[] { "光标", "cursor" }),
            cursorBlinkRow,
            foldingRow);
    }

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

    private static int CursorStyleIndex(string style) => style.ToLowerInvariant() switch
    {
        "block" => 1,
        "underscore" => 2,
        _ => 0,
    };
}
