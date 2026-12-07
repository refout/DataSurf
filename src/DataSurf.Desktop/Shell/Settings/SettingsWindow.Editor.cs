using Avalonia.Controls;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Settings;

internal sealed partial class SettingsWindow
{
    private Control BuildEditorPage() => Page(BuildEditorFontCard(), BuildEditorSmartCard());

    /// <summary>智能键、行号与输入检查卡片。</summary>
    private Control BuildEditorSmartCard()
    {
        var completion = Check(Ui.T("Smart Completion"), _draft.SmartCompletion);
        completion.IsCheckedChanged += (_, _) =>
        {
            _draft.SmartCompletion = completion.IsChecked == true;
            MarkDirty();
        };
        var completionRow = RegisterCheck(EditorPageKey, completion, new[] { "completion", "smart" });

        var brackets = Check(Ui.T("Smart Brackets"), _draft.SmartBrackets);
        brackets.IsCheckedChanged += (_, _) =>
        {
            _draft.SmartBrackets = brackets.IsChecked == true;
            MarkDirty();
        };
        var bracketsRow = RegisterCheck(EditorPageKey, brackets, new[] { "brackets", "smart" });

        var quotes = Check(Ui.T("Smart Quotes"), _draft.SmartQuotes);
        quotes.IsCheckedChanged += (_, _) =>
        {
            _draft.SmartQuotes = quotes.IsChecked == true;
            MarkDirty();
        };
        var quotesRow = RegisterCheck(EditorPageKey, quotes, new[] { "quotes", "smart" });

        var lineNumbers = Check(Ui.T("Show Line Numbers"), _draft.ShowLineNumbers);
        lineNumbers.IsCheckedChanged += (_, _) =>
        {
            _draft.ShowLineNumbers = lineNumbers.IsChecked == true;
            MarkDirty();
        };
        var lineNumbersRow = RegisterCheck(EditorPageKey, lineNumbers, new[] { "line numbers" });

        var checkErrors = Check(Ui.T("Check Errors (Table Names, Columns, Brackets)"), _draft.CheckErrors);
        checkErrors.IsCheckedChanged += (_, _) =>
        {
            _draft.CheckErrors = checkErrors.IsChecked == true;
            MarkDirty();
        };
        var checkErrorsRow = RegisterCheck(EditorPageKey, checkErrors, new[] { "check", "errors" });

        var checkWarnings = Check(Ui.T("Check Keyword Spelling (Warnings)"), _draft.CheckWarnings);
        checkWarnings.IsCheckedChanged += (_, _) =>
        {
            _draft.CheckWarnings = checkWarnings.IsChecked == true;
            MarkDirty();
        };
        var checkWarningsRow = RegisterCheck(EditorPageKey, checkWarnings, new[] { "check", "spelling", "warnings" });

        return Page(
            Card(Ui.T("Smart Keys Card"), completionRow, bracketsRow, quotesRow),
            Card(Ui.T("Display and Checks Card"), lineNumbersRow, checkErrorsRow, checkWarningsRow));
    }
}
