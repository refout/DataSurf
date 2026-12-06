using DataSurf.Abstractions;
using DataSurf.Core.Sql;

namespace DataSurf.Core.Editing;

/// <summary>一次跨库复制的结果：源行数、已搬行数、批次数、跳过列与告警。</summary>
public sealed record CopyReport(
    int SourceRows,
    int CopiedRows,
    int BatchCount,
    int SkippedColumns,
    IReadOnlyList<string> Warnings,
    bool Ok,
    string? Error);

/// <summary>
/// 跨库搬表执行器：按 <see cref="TableCopyPlanner"/> 的分批计划在目标会话上事务性插入，
/// 每批 500 行并回调进度；任一失败回滚整批，不留下半成品数据。
/// </summary>
public static class TableCopyExecutor
{
    /// <summary>
    /// 把源行批量写入目标表。目标会话由调用方打开；执行器只负责计划落地、进度与事务收口。
    /// </summary>
    public static async Task<CopyReport> ExecuteAsync(
        IDbSession target,
        string schema,
        string table,
        IReadOnlyList<ColumnMapping> mappings,
        IReadOnlyList<object?[]> rows,
        SqlParameterStyle style,
        IProgress<(int DoneRows, int TotalRows)>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(mappings);
        ArgumentNullException.ThrowIfNull(rows);

        var dialect = CopyAsSql.FromProviderId(target.Descriptor.Id);
        var warnings = mappings
            .Where(static mapping => mapping.Warning is not null)
            .Select(static mapping => mapping.SourceName + "：" + mapping.Warning)
            .ToArray();
        var skipped = mappings.Count(static mapping => mapping.Status == ColumnCompatibility.Incompatible);

        var batches = TableCopyPlanner.PlanInserts(schema, table, mappings, rows, dialect, style);
        if (batches.Count == 0)
        {
            return new CopyReport(rows.Count, 0, 0, skipped, warnings, false, "无可搬列或源结果为空");
        }

        await target.BeginAsync(cancellationToken);
        var copied = 0;
        try
        {
            foreach (var batch in batches)
            {
                await target.ExecuteWithParametersAsync(batch.Sql, batch.Parameters, style, cancellationToken);
                copied += batch.RowCount;
                progress?.Report((copied, rows.Count));
            }

            await target.CommitAsync(cancellationToken);
            return new CopyReport(rows.Count, copied, batches.Count, skipped, warnings, true, null);
        }
        catch (Exception error)
        {
            await target.RollbackAsync(cancellationToken);
            return new CopyReport(rows.Count, copied, batches.Count, skipped, warnings, false, error.Message);
        }
    }
}
