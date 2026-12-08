using DataSurf.Abstractions;
using DataSurf.Core.Editing;
using DataSurf.Core.Sql;


namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 结果区单元格编辑的 DML 预览装配：把待提交的改动拼成 UPDATE/INSERT 文本，
/// 表达式赋值按方言函数名合并；从主分部拆出以把单文件控制在 1000 行以内。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>预览文本里错误条目的固定前缀；与 <see cref="BuildEditDmlPreview"/> 的错误返回口径一致。</summary>
    private const string PreviewErrorPrefix = "错误：";

    private static bool IsPreviewError(string text) =>
        text.StartsWith(PreviewErrorPrefix, StringComparison.Ordinal);

    private static string TrimPreviewError(string text) => text[PreviewErrorPrefix.Length..];

    private void ShowEditDmlPreview()
    {
        var (count, text) = BuildEditDmlPreview();
        if (IsPreviewError(text))
        {
            SetStatus(TrimPreviewError(text), error: true);
            return;
        }

        new InfoWindow(
            "预览 DML",
            count + " 条 UPDATE · 尚未执行",
            count == 0 ? "没有待提交的修改" : text).ShowDialog(this);
    }

    private (int Count, string Text) BuildEditDmlPreview()
    {
        if (_session is null || !ActiveGrid.HasEdits)
        {
            return (0, "错误：没有待提交的修改");
        }

        if (_tableColumns.Count == 0 && ActiveGrid.TargetColumns.Count == 0)
        {
            return (0, "错误：没有读到目标表结构，无法生成 UPDATE");
        }

        var targetColumns = ActiveGrid.TargetColumns.Count > 0 ? ActiveGrid.TargetColumns : _tableColumns;
        var targetSchema = ActiveGrid.TargetColumns.Count > 0 ? ActiveGrid.TargetSchema : _targetSchema;
        var targetTable = ActiveGrid.TargetColumns.Count > 0 ? ActiveGrid.TargetTable : _targetTable;

        var result = ActiveGrid.Result;
        if (result is null)
        {
            return (0, "错误：当前没有结果");
        }

        var names = result.Columns.Select(static column => column.Name).ToArray();
        var lines = new List<string>();
        try
        {
            foreach (var (row, cells) in ActiveGrid.PendingEdits())
            {
                var normalChanges = new List<CellChange>();
                var defaultColumns = new List<string>();
                var exprAssignments = new List<string>();
                foreach (var (column, value) in cells)
                {
                    if (column < 0 || column >= names.Length)
                    {
                        continue;
                    }

                    if (value is DefaultCellValue)
                    {
                        defaultColumns.Add(names[column]);
                    }
                    else if (value is SqlExpressionCellValue expr)
                    {
                        exprAssignments.Add(UpdatePlanner.Quote(names[column], ActiveDialect) + " = " + ResolveExpression(expr));
                    }
                    else
                    {
                        normalChanges.Add(new CellChange(names[column], value));
                    }
                }

                if (normalChanges.Count == 0 && defaultColumns.Count == 0 && exprAssignments.Count == 0)
                {
                    continue;
                }

                var originals = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < names.Length && i < row.Length; i++)
                {
                    originals[names[i]] = row[i];
                }

                var parameters = new List<object?>();
                string sql;
                if (normalChanges.Count > 0)
                {
                    var plan = UpdatePlanner.PlanWithDefaults(targetSchema, targetTable, targetColumns, originals, normalChanges, defaultColumns, SqlParameterStyle.Named, ActiveDialect);
                    sql = MergeExpressionAssignments(plan.Sql, exprAssignments);
                    parameters = plan.Parameters.ToList();
                }
                else
                {
                    var assignments = defaultColumns
                        .Select(column => UpdatePlanner.Quote(column, ActiveDialect) + " = DEFAULT")
                        .Concat(exprAssignments)
                        .ToArray();
                    var defaultPlan = BuildDefaultUpdateSql(targetSchema, targetTable, targetColumns, originals, assignments, ActiveDialect);
                    sql = defaultPlan.Sql;
                }

                lines.Add(sql);
                lines.Add("-- 参数：" + string.Join(", ", parameters.Select(static parameter => parameter?.ToString() ?? "NULL")));
            }
        }
        catch (ProviderException error)
        {
            return (0, "错误：" + error.Message);
        }

        return (lines.Count / 2, string.Join(Environment.NewLine + Environment.NewLine, lines));
    }

    /// <summary>整行都置默认值/表达式时的预览 UPDATE：标识符与主键条件复用 planner 方言口径；赋值项由调用方预渲染。</summary>
    private static (string Sql, IReadOnlyList<object?> Parameters) BuildDefaultUpdateSql(
        string schema,
        string table,
        IReadOnlyList<ColumnInfo> columns,
        IReadOnlyDictionary<string, object?> originals,
        IReadOnlyList<string> assignments,
        SqlDialect dialect)
    {
        var keys = columns.Where(static column => column.IsPrimaryKey).ToArray();
        var conditions = new List<string>();
        var parameters = new List<object?>();
        foreach (var key in keys)
        {
            if (!originals.TryGetValue(key.Name, out var keyValue) || keyValue is null)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "缺少主键值：" + key.Name + "，无法定位要修改的行");
            }

            parameters.Add(keyValue);
            conditions.Add(UpdatePlanner.Quote(key.Name, dialect) + " = @p" + parameters.Count);
        }

        var sql = "update " + UpdatePlanner.Qualified(schema, table, dialect)
            + " set " + string.Join(", ", assignments)
            + " where " + string.Join(" and ", conditions);
        return (sql, parameters);
    }

    /// <summary>把表达式赋值（不绑参数）并入 planner 生成的 UPDATE 的 SET 子句；无表达式时原样返回。</summary>
    private static string MergeExpressionAssignments(string sql, IReadOnlyList<string> exprAssignments)
    {
        if (exprAssignments.Count == 0)
        {
            return sql;
        }

        var merged = ", " + string.Join(", ", exprAssignments);
        return sql.Replace(" where ", merged + " where ", StringComparison.OrdinalIgnoreCase);
    }
}
