using Avalonia.Controls;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    /// <summary>外部回写的来源语句；非空时优先于按目标表重建的 SELECT。</summary>
    public string SourceSqlOverride { get; set; } = string.Empty;

    /// <summary>
    /// 当前结果集的来源 SQL：优先取回写语句，其次按目标表与列名重建 SELECT，
    /// 都没有时回落到控制台编辑器里当前语句。取不到返回空串。
    /// </summary>
    internal string SourceQueryText()
    {
        if (!string.IsNullOrWhiteSpace(SourceSqlOverride))
        {
            return SourceSqlOverride.Trim();
        }

        if (_result is not null && !string.IsNullOrEmpty(TargetTable))
        {
            var columns = string.Join(", ", ColumnNames.Select(QuoteIdentifier));
            var schema = string.IsNullOrEmpty(TargetSchema) ? string.Empty : QuoteIdentifier(TargetSchema) + ".";
            return "SELECT " + columns + " FROM " + schema + QuoteIdentifier(TargetTable);
        }

        if (TopLevel.GetTopLevel(this) is ShellWindow shell)
        {
            return shell.EditorTextForTest.Trim();
        }

        return string.Empty;
    }

    /// <summary>把结果查询复制到剪贴板，并写回控制台编辑器；只写文本，不触发执行。</summary>
    private async Task CopyQueryToConsoleAsync()
    {
        var sql = SourceQueryText();
        if (string.IsNullOrWhiteSpace(sql))
        {
            StatusRequested?.Invoke(Ui.T("Grid No Query To Send"));
            return;
        }

        var copied = await ClipboardText.SetAsync(this, sql);
        if (TopLevel.GetTopLevel(this) is ShellWindow shell)
        {
            shell.SetSql(sql);
        }

        StatusRequested?.Invoke(copied ? Ui.T("Grid Query Sent To Console") : Ui.T("Grid Query Written Clipboard Unavailable"));
    }

    /// <summary>只把结果查询复制到剪贴板，不动编辑器。</summary>
    private async Task CopyResultSetQueryAsync()
    {
        var sql = SourceQueryText();
        if (string.IsNullOrWhiteSpace(sql))
        {
            StatusRequested?.Invoke(Ui.T("Grid No Query"));
            return;
        }

        await CopyTextAsync(sql);
    }

    internal string DebugSourceQuery() => SourceQueryText();

    /// <summary>自检：触发“发送查询到控制台”，不执行语句。</summary>
    internal async Task DebugCopyQueryToConsoleAsync() => await CopyQueryToConsoleAsync();
}
