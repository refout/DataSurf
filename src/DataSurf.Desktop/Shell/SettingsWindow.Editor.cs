using Avalonia.Controls;

namespace DataSurf.Desktop.Shell;

internal sealed partial class SettingsWindow
{
    private Control BuildEditorPage() => Page(BuildEditorFontCard(), BuildEditorSmartCard());

    /// <summary>智能键、行号与输入检查卡片。</summary>
    private Control BuildEditorSmartCard()
    {
        var completion = Check("自动补全", _draft.SmartCompletion);
        completion.IsCheckedChanged += (_, _) =>
        {
            _draft.SmartCompletion = completion.IsChecked == true;
            MarkDirty();
        };
        var completionRow = RegisterCheck(EditorPageKey, completion, new[] { "补全", "智能键", "completion" });

        var brackets = Check("自动闭合括号", _draft.SmartBrackets);
        brackets.IsCheckedChanged += (_, _) =>
        {
            _draft.SmartBrackets = brackets.IsChecked == true;
            MarkDirty();
        };
        var bracketsRow = RegisterCheck(EditorPageKey, brackets, new[] { "括号", "智能键", "brackets" });

        var quotes = Check("自动闭合引号", _draft.SmartQuotes);
        quotes.IsCheckedChanged += (_, _) =>
        {
            _draft.SmartQuotes = quotes.IsChecked == true;
            MarkDirty();
        };
        var quotesRow = RegisterCheck(EditorPageKey, quotes, new[] { "引号", "智能键", "quotes" });

        var lineNumbers = Check("显示行号", _draft.ShowLineNumbers);
        lineNumbers.IsCheckedChanged += (_, _) =>
        {
            _draft.ShowLineNumbers = lineNumbers.IsChecked == true;
            MarkDirty();
        };
        var lineNumbersRow = RegisterCheck(EditorPageKey, lineNumbers, new[] { "行号", "line numbers" });

        var checkErrors = Check("检查错误（表名、列名、括号）", _draft.CheckErrors);
        checkErrors.IsCheckedChanged += (_, _) =>
        {
            _draft.CheckErrors = checkErrors.IsChecked == true;
            MarkDirty();
        };
        var checkErrorsRow = RegisterCheck(EditorPageKey, checkErrors, new[] { "检查", "错误", "errors" });

        var checkWarnings = Check("检查关键字拼写（警告）", _draft.CheckWarnings);
        checkWarnings.IsCheckedChanged += (_, _) =>
        {
            _draft.CheckWarnings = checkWarnings.IsChecked == true;
            MarkDirty();
        };
        var checkWarningsRow = RegisterCheck(EditorPageKey, checkWarnings, new[] { "检查", "拼写", "警告", "warnings" });

        return Page(
            Card("智能键", completionRow, bracketsRow, quotesRow),
            Card("显示与检查", lineNumbersRow, checkErrorsRow, checkWarningsRow));
    }
}
