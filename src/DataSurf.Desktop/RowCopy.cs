using Avalonia.Controls;
using DataSurf.Core.Sql;

namespace DataSurf.Desktop;

/// <summary>把结果网格选中的一行写进剪贴板，返回给状态栏的一句话。</summary>
internal static class RowCopy
{
    public static async Task<(string Message, bool Error)> CopyAsync(
        Control owner,
        ResultGridView grid,
        string? schema,
        string table,
        IReadOnlyList<string> keyColumns,
        bool asUpdate)
    {
        var result = grid.Result;
        if (result is null || result.Columns.Count == 0 || result.Rows.Count == 0)
        {
            return ("没有可复制的行", true);
        }

        var index = grid.SelectedRowIndex;
        if (index < 0)
        {
            index = 0;
        }

        var sql = asUpdate
            ? CopyAsSql.Update(schema, table, result, index, keyColumns)
            : CopyAsSql.Insert(schema, table, result, index);

        return await ClipboardText.SetAsync(owner, sql)
            ? ("已复制第 " + (index + 1) + " 行：" + Shorten(sql), false)
            : ("剪贴板不可用", true);
    }

    private static string Shorten(string sql) =>
        sql.Length <= 80 ? sql : sql[..80] + "…";
}
