using System.Globalization;
using DataSurf.Abstractions;
using DataSurf.Core.Sql;
using DataSurf.Core.Values;

namespace DataSurf.Core.Editing;

/// <summary>一次跨方向复制的回查结论。</summary>
public sealed record ReplicationResult(
    string SourceProvider,
    string TargetProvider,
    int SourceRows,
    int TargetRows,
    int SampleChecked,
    int SampleMatched,
    IReadOnlyList<string> SkippedColumns,
    IReadOnlyList<string> Warnings,
    bool Ok,
    string? Error);

/// <summary>
/// 跨库搬表 + 回查编排：读源表 → 确保目标表存在 → 分批插入 → 回查行数与抽样逐列比对。
/// 纯编排，不持有界面元素；供桌面自检与复制对话框共用。
/// </summary>
public static class TableCopyReplication
{
    /// <summary>抽样比对的行数。</summary>
    public const int SampleSize = 5;

    /// <summary>
    /// 把 <paramref name="sourceTable"/> 的前 <paramref name="rowLimit"/> 行搬到 <paramref name="targetTable"/>，
    /// 回查目标行数并逐列比对前 <see cref="SampleSize"/> 行。
    /// </summary>
    public static async Task<ReplicationResult> ReplicateAsync(
        IDbSession source,
        string sourceTable,
        IDbSession target,
        string targetTable,
        int rowLimit,
        CancellationToken cancellationToken,
        bool createIfMissing = true,
        IProgress<(int DoneRows, int TotalRows)>? progress = null,
        IReadOnlyList<ColumnMapping>? overrideMappings = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);

        var sourceId = source.Descriptor.Id;
        var targetId = target.Descriptor.Id;
        try
        {
            var sourceContainer = await DefaultContainerAsync(source, cancellationToken);
            var targetContainer = await DefaultContainerAsync(target, cancellationToken);
            var sourceColumns = await source.GetColumnsAsync(sourceContainer, sourceTable, cancellationToken);
            var read = await source.ExecuteAsync("select * from " + Quote(source, sourceTable), cancellationToken);
            var rows = read.Rows.Take(rowLimit).ToList();

            if (createIfMissing)
            {
                await EnsureTargetAsync(target, targetContainer, targetTable, sourceColumns, cancellationToken);
            }

            var targetColumns = await target.GetColumnsAsync(targetContainer, targetTable, cancellationToken);
            var mappings = overrideMappings ?? TableCopyPlanner.Map(sourceColumns, targetColumns);
            var skipped = mappings
                .Where(static mapping => mapping.Status == ColumnCompatibility.Incompatible)
                .Select(static mapping => mapping.SourceName)
                .ToArray();
            var warnings = mappings
                .Where(static mapping => mapping.Warning is not null)
                .Select(static mapping => mapping.SourceName + "：" + mapping.Warning)
                .ToArray();

            await target.ExecuteAsync(
                "delete from " + UpdatePlanner.Qualified(targetContainer, targetTable, CopyAsSql.FromProviderId(target.Descriptor.Id)),
                cancellationToken);

            var copyReport = await TableCopyExecutor.ExecuteAsync(
                target, targetContainer, targetTable, mappings, rows, SqlParameterStyle.Named, progress, cancellationToken);

            var targetCount = await ReadCountAsync(target, targetTable, cancellationToken);
            var sample = await ReadSampleAsync(target, targetTable, cancellationToken);
            var (checkedRows, matchedRows) = CompareSample(rows, sample);

            var ok = copyReport.Ok && targetCount == rows.Count && matchedRows == checkedRows;
            return new ReplicationResult(
                sourceId, targetId, rows.Count, targetCount, checkedRows, matchedRows,
                skipped, warnings, ok, copyReport.Error);
        }
        catch (Exception error)
        {
            return new ReplicationResult(
                sourceId, targetId, 0, 0, 0, 0, Array.Empty<string>(), Array.Empty<string>(), false,
                error.Message);
        }
    }

    /// <summary>在目标库按源列类型建同名表；已存在则不动。</summary>
    private static async Task EnsureTargetAsync(
        IDbSession target,
        string container,
        string targetTable,
        IReadOnlyList<ColumnInfo> sourceColumns,
        CancellationToken cancellationToken)
    {
        var existing = await target.GetColumnsAsync(container, targetTable, cancellationToken);
        if (existing.Count > 0)
        {
            return;
        }

        var dialect = CopyAsSql.FromProviderId(target.Descriptor.Id);
        var definitions = sourceColumns
            .Select(column => UpdatePlanner.Quote(column.Name, dialect) + " " + TargetType(column, dialect))
            .ToArray();
        var ddl = "create table " + UpdatePlanner.Qualified(container, targetTable, dialect)
                  + " (" + string.Join(", ", definitions) + ")";
        await target.ExecuteAsync(ddl, cancellationToken);
    }

    private static async Task<string> DefaultContainerAsync(IDbSession session, CancellationToken cancellationToken)
    {
        var containers = await session.GetContainersAsync(cancellationToken);
        var names = containers.Select(static container => container.Name).ToList();
        return names.FirstOrDefault(static name => name.Equals("public", StringComparison.OrdinalIgnoreCase))
            ?? names.FirstOrDefault(static name => name.Equals("main", StringComparison.OrdinalIgnoreCase))
            ?? names.FirstOrDefault(static name => !string.IsNullOrEmpty(name))
            ?? "public";
    }

    private static async Task<int> ReadCountAsync(IDbSession session, string table, CancellationToken cancellationToken)
    {
        var result = await session.ExecuteAsync("select count(*) from " + Quote(session, table), cancellationToken);
        if (result.Rows.Count == 0 || result.Rows[0].Length == 0)
        {
            return 0;
        }

        return int.TryParse(Convert.ToString(result.Rows[0][0], CultureInfo.InvariantCulture), out var count)
            ? count
            : 0;
    }

    private static async Task<List<object?[]>> ReadSampleAsync(
        IDbSession session,
        string table,
        CancellationToken cancellationToken)
    {
        var result = await session.ExecuteAsync("select * from " + Quote(session, table), cancellationToken);
        return result.Rows.Take(SampleSize).ToList();
    }

    private static (int Checked, int Matched) CompareSample(IReadOnlyList<object?[]> sourceRows, IReadOnlyList<object?[]> targetRows)
    {
        var checkedCount = Math.Min(SampleSize, Math.Min(sourceRows.Count, targetRows.Count));
        var matched = 0;
        for (var row = 0; row < checkedCount; row++)
        {
            var source = sourceRows[row];
            var target = targetRows[row];
            var columns = Math.Min(source.Length, target.Length);
            var rowMatched = true;
            for (var column = 0; column < columns; column++)
            {
                if (!SameValue(source[column], target[column]))
                {
                    rowMatched = false;
                    break;
                }
            }

            if (rowMatched)
            {
                matched++;
            }
        }

        return (checkedCount, matched);
    }

    private static bool SameValue(object? left, object? right) =>
        Normalize(left).Equals(Normalize(right), StringComparison.Ordinal);

    private static string Normalize(object? value) => value switch
    {
        null or DBNull => "NULL",
        bool flag => flag ? "true" : "false",
        DateTime time => time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        DateTimeOffset offset => offset.ToString("yyyy-MM-dd HH:mm:sszzz", CultureInfo.InvariantCulture),
        byte[] bytes => Convert.ToHexString(bytes),
        _ => (value.ToString() ?? string.Empty).Trim(),
    };

    private static string TargetType(ColumnInfo column, SqlDialect dialect) => ValueRules.Classify(column.TypeName) switch
    {
        ValueShape.Boolean => dialect == SqlDialect.SqlServer ? "bit" : "boolean",
        ValueShape.Date or ValueShape.Timestamp or ValueShape.TimestampWithZone =>
            dialect == SqlDialect.SqlServer ? "datetime" : "timestamp",
        ValueShape.Integer or ValueShape.Decimal => "numeric",
        ValueShape.Binary => dialect == SqlDialect.SqlServer ? "varbinary(max)" : "blob",
        _ => "text",
    };

    private static string Quote(IDbSession session, string identifier) =>
        UpdatePlanner.Quote(identifier, CopyAsSql.FromProviderId(session.Descriptor.Id));
}
