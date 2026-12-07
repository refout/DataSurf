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
    /// <paramref name="truncateTarget"/> 为 <see langword="true"/> 时先清空目标表；默认 <see langword="false"/>，
    /// 原有行保留，新行追加。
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
        IReadOnlyList<ColumnMapping>? overrideMappings = null,
        bool truncateTarget = false)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);

        var sourceId = source.Descriptor.Id;
        var targetId = target.Descriptor.Id;
        var sourceDialect = CopyAsSql.FromProviderId(source.Descriptor.Id);
        var targetDialect = CopyAsSql.FromProviderId(target.Descriptor.Id);
        try
        {
            var sourceContainer = await ResolveContainerAsync(source, sourceTable, cancellationToken);
            var targetContainer = await ResolveContainerAsync(target, targetTable, cancellationToken);
            var sourceColumns = await source.GetColumnsAsync(sourceContainer, sourceTable, cancellationToken);
            var sourceQualified = UpdatePlanner.Qualified(sourceContainer, sourceTable, sourceDialect);
            var read = await source.ExecuteAsync("select * from " + sourceQualified, cancellationToken);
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

            if (truncateTarget)
            {
                await target.ExecuteAsync(
                    "delete from " + UpdatePlanner.Qualified(targetContainer, targetTable, targetDialect),
                    cancellationToken);
            }

            var copyReport = await TableCopyExecutor.ExecuteAsync(
                target, targetContainer, targetTable, mappings, rows, SqlParameterStyle.Named, progress, cancellationToken);

            var targetCount = await ReadCountAsync(target, targetContainer, targetTable, targetDialect, cancellationToken);
            var sample = await ReadSampleAsync(target, targetContainer, targetTable, targetDialect, cancellationToken);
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
        return ResolveDefaultContainer(
            CopyAsSql.FromProviderId(session.Descriptor.Id), names, session.CurrentContainer);
    }

    /// <summary>
    /// 定位对象所在容器：先按方言默认容器取列；取不到再逐容器扫描对象名，
    /// 避免非默认 schema / 另一 database 下被误判到 public / 当前库。
    /// </summary>
    private static async Task<string> ResolveContainerAsync(
        IDbSession session,
        string table,
        CancellationToken cancellationToken)
    {
        var fallback = await DefaultContainerAsync(session, cancellationToken);
        try
        {
            var columns = await session.GetColumnsAsync(fallback, table, cancellationToken);
            if (columns.Count > 0)
            {
                return fallback;
            }
        }
        catch (Exception)
        {
            // 默认容器探测失败时继续逐容器扫描。
        }

        var containers = await session.GetContainersAsync(cancellationToken);
        foreach (var container in containers)
        {
            if (container.Name.Equals(fallback, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                var objects = await session.GetObjectsAsync(container.Name, cancellationToken);
                if (objects.Any(objectName =>
                        objectName.Name.Equals(table, StringComparison.OrdinalIgnoreCase)))
                {
                    return container.Name;
                }
            }
            catch (Exception)
            {
                // 单个容器不可探测时跳过。
            }
        }

        return fallback;
    }

    /// <summary>
    /// 按方言给默认容器：PG→<c>public</c>、MySQL→当前 database、SQL Server→<c>dbo</c>、SQLite→<c>main</c>；
    /// 首选缺失时退回第一个非空容器。纯函数，便于单测断言。
    /// </summary>
    public static string ResolveDefaultContainer(
        SqlDialect dialect,
        IReadOnlyList<string> containers,
        string? currentContainer)
    {
        return dialect switch
        {
            SqlDialect.Postgres => PreferContainer(containers, "public"),
            SqlDialect.MySql => PreferContainer(containers, currentContainer),
            SqlDialect.SqlServer => PreferContainer(containers, "dbo"),
            SqlDialect.Sqlite => PreferContainer(containers, "main"),
            _ => PreferContainer(containers, null),
        };
    }

    private static string PreferContainer(IReadOnlyList<string> containers, string? preferred)
    {
        if (!string.IsNullOrWhiteSpace(preferred))
        {
            var hit = containers.FirstOrDefault(name =>
                name.Equals(preferred, StringComparison.OrdinalIgnoreCase));
            if (hit is not null)
            {
                return hit;
            }
        }

        return containers.FirstOrDefault(static name => !string.IsNullOrEmpty(name)) ?? preferred ?? "public";
    }

    private static async Task<int> ReadCountAsync(
        IDbSession session,
        string container,
        string table,
        SqlDialect dialect,
        CancellationToken cancellationToken)
    {
        var qualified = UpdatePlanner.Qualified(container, table, dialect);
        var result = await session.ExecuteAsync("select count(*) from " + qualified, cancellationToken);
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
        string container,
        string table,
        SqlDialect dialect,
        CancellationToken cancellationToken)
    {
        var qualified = UpdatePlanner.Qualified(container, table, dialect);
        var result = await session.ExecuteAsync("select * from " + qualified, cancellationToken);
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

}
