using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Settings;

internal sealed partial class SettingsWindow
{
    private TextBox? _resultRowLimitBox;
    private ComboBox? _transactionModeBox;
    private CheckBox? _confirmBeforeExecuteBox;

    private Control BuildSqlExecutionPage()
    {
        var rowLimit = Choice(new[] { "100", "500", "1 000", "5 000" }, RowLimitIndex(_draft.DefaultRowLimit));
        rowLimit.SelectionChanged += (_, _) =>
        {
            var text = (rowLimit.SelectedItem as string ?? "500").Replace(" ", string.Empty);
            _draft.DefaultRowLimit = int.TryParse(text, out var limit) ? limit : 500;
            MarkDirty();
        };

        var resultRowLimit = TextBoxInput(_draft.ResultRowLimit.ToString());
        resultRowLimit.PlaceholderText = Ui.T("Result Row Limit");
        resultRowLimit.TextChanged += (_, _) => SyncResultRowLimit(resultRowLimit);
        _resultRowLimitBox = resultRowLimit;

        var connectTimeout = Choice(new[] { Ui.T("Seconds 5"), Ui.T("Seconds 15"), Ui.T("Seconds 30"), Ui.T("Seconds 60") }, ConnectTimeoutIndex(_draft.ConnectTimeoutSeconds));
        connectTimeout.SelectionChanged += (_, _) =>
        {
            _draft.ConnectTimeoutSeconds = connectTimeout.SelectedIndex switch
            {
                0 => 5,
                2 => 30,
                3 => 60,
                _ => 15,
            };
            MarkDirty();
        };

        var commandTimeout = Choice(new[] { Ui.T("Unlimited"), Ui.T("Seconds 30"), Ui.T("Seconds 60"), Ui.T("Seconds 300") }, CommandTimeoutIndex(_draft.CommandTimeoutSeconds));
        commandTimeout.SelectionChanged += (_, _) =>
        {
            _draft.CommandTimeoutSeconds = commandTimeout.SelectedIndex switch
            {
                0 => 0,
                1 => 30,
                2 => 60,
                _ => 300,
            };
            MarkDirty();
        };

        var transactionMode = Choice(new[] { Ui.T("Auto-Commit"), Ui.T("Manual Commit") }, TransactionModeIndex(_draft.TransactionMode));
        transactionMode.SelectionChanged += (_, _) =>
        {
            _draft.TransactionMode = transactionMode.SelectedIndex == 1 ? "manual" : "auto";
            MarkDirty();
        };
        _transactionModeBox = transactionMode;

        var confirmBeforeExecute = Check(Ui.T("Confirm Before Execute"), _draft.ConfirmBeforeExecute);
        confirmBeforeExecute.IsCheckedChanged += (_, _) =>
        {
            _draft.ConfirmBeforeExecute = confirmBeforeExecute.IsChecked == true;
            MarkDirty();
        };
        _confirmBeforeExecuteBox = confirmBeforeExecute;
        var confirmRow = RegisterCheck(SqlExecutionPageKey, confirmBeforeExecute, new[] { "confirm", "execute" });

        return Page(
            Card(Ui.T("Query Card"),
                RegisterRow(SqlExecutionPageKey, Ui.T("Default Row Limit"), rowLimit, "defaultRowLimit",
                    new[] { "rows", "limit" }),
                RegisterRow(SqlExecutionPageKey, Ui.T("Result Row Limit"), resultRowLimit, "resultRowLimit",
                    new[] { "rows", "limit", "result" })),
            Card(Ui.T("Timeouts Card"),
                RegisterRow(SqlExecutionPageKey, Ui.T("Connect Timeout"), connectTimeout, "connectTimeout",
                    new[] { "timeout", "connect" }),
                RegisterRow(SqlExecutionPageKey, Ui.T("Command Timeout"), commandTimeout, "commandTimeout",
                    new[] { "timeout", "command" })),
            Card(Ui.T("Transaction Card"),
                RegisterRow(SqlExecutionPageKey, Ui.T("Transaction Control"), transactionMode, null,
                    new[] { "transaction", "auto", "manual" }),
                confirmRow));
    }

    /// <summary>把结果集行数上限文本归一化、夹到保护区间后写入草稿；无法解析时回到默认值。</summary>
    private void SyncResultRowLimit(TextBox box)
    {
        var text = (box.Text ?? string.Empty).Replace(" ", string.Empty);
        _draft.ResultRowLimit = int.TryParse(text, out var limit)
            ? ProviderLimits.ClampResultRowLimit(limit)
            : ProviderLimits.ClampResultRowLimit(20_000);
        MarkDirty();
    }

    private static int RowLimitIndex(int limit) => limit switch
    {
        >= 5000 => 3,
        >= 1000 => 2,
        <= 100 => 0,
        _ => 1,
    };

    private static int ConnectTimeoutIndex(int seconds) => seconds switch
    {
        <= 5 => 0,
        <= 15 => 1,
        <= 30 => 2,
        _ => 3,
    };

    private static int CommandTimeoutIndex(int seconds) => seconds switch
    {
        <= 0 => 0,
        <= 30 => 1,
        <= 60 => 2,
        _ => 3,
    };

    private static int TransactionModeIndex(string mode) =>
        mode.Equals("manual", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

    /// <summary>自检钩子：写入结果集行数上限并同步进草稿；产品代码不得调用。</summary>
    internal void SetResultRowLimitForTest(string value)
    {
        if (_resultRowLimitBox is not null)
        {
            _resultRowLimitBox.Text = value;
            SyncResultRowLimit(_resultRowLimitBox);
        }
    }

    /// <summary>自检钩子：回读结果集行数上限文本；产品代码不得调用。</summary>
    internal string? ResultRowLimitForTest => _resultRowLimitBox?.Text;

    /// <summary>自检钩子：切换事务模式并同步进草稿；产品代码不得调用。</summary>
    internal void SetTransactionModeForTest(string mode)
    {
        if (_transactionModeBox is not null)
        {
            _transactionModeBox.SelectedIndex = mode.Equals("manual", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        }
    }

    /// <summary>自检钩子：回读当前事务模式；产品代码不得调用。</summary>
    internal string TransactionModeForTest => _draft.TransactionMode;

    /// <summary>自检钩子：切换执行前确认并同步进草稿；产品代码不得调用。</summary>
    internal void SetConfirmBeforeExecuteForTest(bool enabled)
    {
        if (_confirmBeforeExecuteBox is not null)
        {
            _confirmBeforeExecuteBox.IsChecked = enabled;
        }
    }

    /// <summary>自检钩子：回读执行前确认开关；产品代码不得调用。</summary>
    internal bool ConfirmBeforeExecuteForTest => _draft.ConfirmBeforeExecute;
}
