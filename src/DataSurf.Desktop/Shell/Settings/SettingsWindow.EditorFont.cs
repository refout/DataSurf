using Avalonia.Controls;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Settings;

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

        var ligatures = Check(Ui.T("Ligatures"), _draft.EditorLigatures);
        ligatures.IsCheckedChanged += (_, _) =>
        {
            _draft.EditorLigatures = ligatures.IsChecked == true;
            MarkDirty();
        };
        var ligaturesRow = RegisterCheck(EditorPageKey, ligatures, new[] { "ligatures" });

        var cursorStyle = Choice(new[] { Ui.T("Cursor Line"), Ui.T("Cursor Block"), Ui.T("Cursor Underscore") }, CursorStyleIndex(_draft.CursorStyle));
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

        var cursorBlink = Check(Ui.T("Cursor Blink"), _draft.CursorBlink);
        cursorBlink.IsCheckedChanged += (_, _) =>
        {
            _draft.CursorBlink = cursorBlink.IsChecked == true;
            MarkDirty();
        };
        var cursorBlinkRow = RegisterCheck(EditorPageKey, cursorBlink, new[] { "cursor", "blink" });

        var folding = Check(Ui.T("Folding"), _draft.FoldingEnabled);
        folding.IsCheckedChanged += (_, _) =>
        {
            _draft.FoldingEnabled = folding.IsChecked == true;
            MarkDirty();
        };
        var foldingRow = RegisterCheck(EditorPageKey, folding, new[] { "folding" });

        return Card(Ui.T("Font and Caret Card"),
            RegisterRow(EditorPageKey, Ui.T("Font Family"), fontFamily, null, new[] { "font family", "editor font" }),
            RegisterRow(EditorPageKey, Ui.T("Font Size"), fontSize, null, new[] { "font size" }),
            RegisterRow(EditorPageKey, Ui.T("Line Height"), lineHeight, null, new[] { "line height" }),
            ligaturesRow,
            RegisterRow(EditorPageKey, Ui.T("Cursor Style"), cursorStyle, null, new[] { "cursor" }),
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
