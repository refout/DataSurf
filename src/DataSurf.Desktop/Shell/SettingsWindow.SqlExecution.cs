using Avalonia.Controls;

namespace DataSurf.Desktop.Shell;

internal sealed partial class SettingsWindow
{
    private Control BuildSqlExecutionPage()
    {
        var rowLimit = Choice(new[] { "100", "500", "1 000", "5 000" }, RowLimitIndex(_draft.DefaultRowLimit));
        rowLimit.SelectionChanged += (_, _) =>
        {
            var text = (rowLimit.SelectedItem as string ?? "500").Replace(" ", string.Empty);
            _draft.DefaultRowLimit = int.TryParse(text, out var limit) ? limit : 500;
            MarkDirty();
        };

        var connectTimeout = Choice(new[] { "5 秒", "15 秒", "30 秒", "60 秒" }, ConnectTimeoutIndex(_draft.ConnectTimeoutSeconds));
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

        var commandTimeout = Choice(new[] { "不限", "30 秒", "60 秒", "300 秒" }, CommandTimeoutIndex(_draft.CommandTimeoutSeconds));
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

        return Page(
            Card("查询",
                RegisterRow(SqlExecutionPageKey, "默认行数上限", rowLimit, "defaultRowLimit",
                    new[] { "行数", "上限", "limit", "rows" })),
            Card("超时",
                RegisterRow(SqlExecutionPageKey, "连接超时", connectTimeout, "connectTimeout",
                    new[] { "连接超时", "timeout", "connect" }),
                RegisterRow(SqlExecutionPageKey, "命令超时", commandTimeout, "commandTimeout",
                    new[] { "命令超时", "timeout", "command" })));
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
}
