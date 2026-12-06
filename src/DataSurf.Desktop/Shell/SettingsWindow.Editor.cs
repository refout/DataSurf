using Avalonia.Controls;

namespace DataSurf.Desktop.Shell;

internal sealed partial class SettingsWindow
{
    private Control BuildEditorPage()
    {
        var fontSize = Choice(new[] { "12", "13", "14", "15" }, Math.Clamp((int)_draft.EditorFontSize - 12, 0, 3));
        fontSize.SelectionChanged += (_, _) =>
        {
            _draft.EditorFontSize = 12 + Math.Clamp(fontSize.SelectedIndex, 0, 3);
            MarkDirty();
        };

        var lineNumbers = Check("显示行号", _draft.ShowLineNumbers);
        lineNumbers.IsCheckedChanged += (_, _) =>
        {
            _draft.ShowLineNumbers = lineNumbers.IsChecked == true;
            MarkDirty();
        };
        RegisterCheck(EditorPageKey, lineNumbers, new[] { "行号", "line numbers" });

        var checkErrors = Check("检查错误（表名、列名、括号）", _draft.CheckErrors);
        checkErrors.IsCheckedChanged += (_, _) =>
        {
            _draft.CheckErrors = checkErrors.IsChecked == true;
            MarkDirty();
        };
        RegisterCheck(EditorPageKey, checkErrors, new[] { "检查", "错误", "errors" });

        var checkWarnings = Check("检查关键字拼写（警告）", _draft.CheckWarnings);
        checkWarnings.IsCheckedChanged += (_, _) =>
        {
            _draft.CheckWarnings = checkWarnings.IsChecked == true;
            MarkDirty();
        };
        RegisterCheck(EditorPageKey, checkWarnings, new[] { "检查", "拼写", "警告", "warnings" });

        return Page(
            Card("显示",
                RegisterRow(EditorPageKey, "字号", fontSize, null, new[] { "字号", "字体", "font", "editor font" }),
                lineNumbers),
            Card("输入检查",
                checkErrors,
                checkWarnings));
    }
}
