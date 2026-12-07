using Avalonia.Controls;
using DataSurf.Core.Sql;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.Actions;
/// <summary>把结果网格选中的行变成 INSERT / UPDATE：先预览，确认后进剪贴板，不执行。</summary>
internal static class RowCopy
{
    /// <summary>把选中行生成单条 INSERT 或 UPDATE 语句并写入剪贴板，不执行。</summary>
    /// <param name="owner">用来定位顶层窗口的控件。</param>
    /// <param name="grid">结果网格。</param>
    /// <param name="schema">所在 schema，可为空。</param>
    /// <param name="table">表名。</param>
    /// <param name="keyColumns">主键列名。</param>
    /// <param name="asUpdate">为 <see langword="true"/> 生成 UPDATE，否则生成 INSERT。</param>
    /// <param name="dialect">SQL 方言。</param>
    /// <returns>提示消息与是否出错。</returns>
    public static async Task<(string Message, bool Error)> CopyAsync(
        Control owner,
        ResultGridView grid,
        string? schema,
        string table,
        IReadOnlyList<string> keyColumns,
        bool asUpdate,
        SqlDialect dialect = SqlDialect.Postgres)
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

    /// <summary>按模式生成多条语句；UPDATE 缺主键时不生成，返回原因。</summary>
    public static async Task<(string Message, bool Error)> CopyManyAsync(
        Window owner,
        ResultGridView grid,
        string? schema,
        string table,
        IReadOnlyList<string> keyColumns,
        string mode,
        SqlDialect dialect)
    {
        var result = grid.Result;
        if (result is null || result.Columns.Count == 0 || result.Rows.Count == 0)
        {
            return ("没有可复制的行", true);
        }

        var rows = grid.SelectedRowIndexes;
        var selectedNames = grid.SelectedColumnNames;

        IReadOnlyList<string>? statements;
        if (mode == "update")
        {
            if (keyColumns.Count == 0)
            {
                return (Ui.T("Grid No Primary Key Insert Only"), true);
            }

            statements = CopyAsSql.UpdateMany(schema, table, result, rows, keyColumns, null, dialect);
            if (statements is null)
            {
                return ("结果里找不到主键列，只能生成 INSERT", true);
            }
        }
        else if (mode == "delete")
        {
            if (keyColumns.Count == 0)
            {
                return ("该表没有主键，无法生成 DELETE", true);
            }

            statements = CopyAsSql.DeleteMany(schema, table, result, rows, keyColumns, dialect);
            if (statements is null)
            {
                return ("结果里找不到主键列，无法生成 DELETE", true);
            }
        }
        else
        {
            var columns = mode == "insert-selected" && selectedNames.Count > 0
                ? Enumerable.Range(0, result.Columns.Count)
                    .Where(index => selectedNames.Contains(result.Columns[index].Name, StringComparer.Ordinal))
                    .ToArray()
                : null;
            statements = CopyAsSql.InsertMany(schema, table, result, rows, columns, dialect);
        }

        var preview = new CopyPreviewWindow(statements);
        preview.Show(owner);
        var confirmed = await preview.Result;
        if (!confirmed)
        {
            return ("已取消复制", false);
        }

        var text = string.Join(Environment.NewLine, statements);
        return await ClipboardText.SetAsync(owner, text)
            ? ("已复制 " + statements.Count + " 条语句", false)
            : ("剪贴板不可用", true);
    }

    private static string Shorten(string sql) =>
        sql.Length <= 80 ? sql : sql[..80] + "…";
}
