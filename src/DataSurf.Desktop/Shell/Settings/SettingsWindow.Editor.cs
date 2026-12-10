using Avalonia.Controls;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Settings;

internal sealed partial class SettingsWindow
{
    private CheckBox _editorSmartCompletion = null!;
    private CheckBox _editorSmartBrackets = null!;
    private CheckBox _editorSmartQuotes = null!;
    private CheckBox _editorLineNumbers = null!;
    private CheckBox _editorCheckErrors = null!;
    private CheckBox _editorCheckWarnings = null!;

    private Control BuildEditorPage() => Page(BuildEditorFontCard(), BuildEditorSmartCard());

    /// <summary>智能键、行号与输入检查卡片。</summary>
    private Control BuildEditorSmartCard()
    {
        _editorSmartCompletion = Check(Ui.T("Smart Completion"), _draft.SmartCompletion);
        _editorSmartCompletion.IsCheckedChanged += (_, _) =>
        {
            _draft.SmartCompletion = _editorSmartCompletion.IsChecked == true;
            MarkDirty();
        };
        var completionRow = RegisterCheck(EditorPageKey, _editorSmartCompletion, new[] { "completion", "smart" });

        _editorSmartBrackets = Check(Ui.T("Smart Brackets"), _draft.SmartBrackets);
        _editorSmartBrackets.IsCheckedChanged += (_, _) =>
        {
            _draft.SmartBrackets = _editorSmartBrackets.IsChecked == true;
            MarkDirty();
        };
        var bracketsRow = RegisterCheck(EditorPageKey, _editorSmartBrackets, new[] { "brackets", "smart" });

        _editorSmartQuotes = Check(Ui.T("Smart Quotes"), _draft.SmartQuotes);
        _editorSmartQuotes.IsCheckedChanged += (_, _) =>
        {
            _draft.SmartQuotes = _editorSmartQuotes.IsChecked == true;
            MarkDirty();
        };
        var quotesRow = RegisterCheck(EditorPageKey, _editorSmartQuotes, new[] { "quotes", "smart" });

        _editorLineNumbers = Check(Ui.T("Show Line Numbers"), _draft.ShowLineNumbers);
        _editorLineNumbers.IsCheckedChanged += (_, _) =>
        {
            _draft.ShowLineNumbers = _editorLineNumbers.IsChecked == true;
            MarkDirty();
        };
        var lineNumbersRow = RegisterCheck(EditorPageKey, _editorLineNumbers, new[] { "line numbers" });

        _editorCheckErrors = Check(Ui.T("Check Errors (Table Names, Columns, Brackets)"), _draft.CheckErrors);
        _editorCheckErrors.IsCheckedChanged += (_, _) =>
        {
            _draft.CheckErrors = _editorCheckErrors.IsChecked == true;
            MarkDirty();
        };
        var checkErrorsRow = RegisterCheck(EditorPageKey, _editorCheckErrors, new[] { "check", "errors" });

        _editorCheckWarnings = Check(Ui.T("Check Keyword Spelling (Warnings)"), _draft.CheckWarnings);
        _editorCheckWarnings.IsCheckedChanged += (_, _) =>
        {
            _draft.CheckWarnings = _editorCheckWarnings.IsChecked == true;
            MarkDirty();
        };
        var checkWarningsRow = RegisterCheck(EditorPageKey, _editorCheckWarnings, new[] { "check", "spelling", "warnings" });

        return Page(
            Card(Ui.T("Smart Keys Card"), completionRow, bracketsRow, quotesRow),
            Card(Ui.T("Display and Checks Card"), lineNumbersRow, checkErrorsRow, checkWarningsRow));
    }
}
