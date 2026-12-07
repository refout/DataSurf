using DataSurf.Abstractions;
using DataSurf.Core.Sql;

namespace DataSurf.Core.Editing;

/// <summary>源列到目标列的兼容结论。</summary>
public enum ColumnCompatibility
{
    /// <summary>类型同族，可直接搬。</summary>
    Compatible,

    /// <summary>类型不完全一致，插入时可能隐式转换，需用户确认。</summary>
    WarnConvert,

    /// <summary>类型不兼容，建议跳过该列。</summary>
    Incompatible,
}

/// <summary>一列的映射结论：源列名、目标列名、兼容状态、告警文案与是否强制写入。</summary>
public sealed record ColumnMapping(
    string SourceName,
    string TargetName,
    ColumnCompatibility Status,
    string? Warning,
    bool Force = false);

/// <summary>一批 INSERT：参数化 SQL 与本批行数。</summary>
public sealed record CopyBatch(string Sql, IReadOnlyList<object?> Parameters, int RowCount);

/// <summary>
/// 跨库搬表纯计划：列名映射、类型兼容判定与分批 INSERT 生成。
/// 不打开连接、不执行语句；分批大小固定 500 行/批，参数不拼进 SQL 字面量。
/// </summary>
public static class TableCopyPlanner
{
    /// <summary>每批插入的行数上限。</summary>
    public const int BatchSize = 500;

    /// <summary>按列名（忽略大小写）把源列映射到目标列；未匹配的源列标为不兼容跳过。</summary>
    public static IReadOnlyList<ColumnMapping> Map(
        IReadOnlyList<ColumnInfo> sourceColumns,
        IReadOnlyList<ColumnInfo> targetColumns)
    {
        ArgumentNullException.ThrowIfNull(sourceColumns);
        ArgumentNullException.ThrowIfNull(targetColumns);

        var targetByName = targetColumns
            .GroupBy(static column => column.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(static group => group.Key, static group => group.First(), StringComparer.OrdinalIgnoreCase);

        var mappings = new List<ColumnMapping>();
        foreach (var source in sourceColumns)
        {
            if (!targetByName.TryGetValue(source.Name, out var target))
            {
                mappings.Add(new ColumnMapping(source.Name, source.Name, ColumnCompatibility.Incompatible, "目标表无同名列，跳过"));
                continue;
            }

            var (status, warning) = Classify(source.TypeName, target.TypeName);
            mappings.Add(new ColumnMapping(source.Name, target.Name, status, warning));
        }

        return mappings;
    }

    /// <summary>
    /// 生成分批 INSERT 计划。只搬映射为 Compatible / WarnConvert 的列；Incompatible 列不出现在语句里。
    /// </summary>
    public static IReadOnlyList<CopyBatch> PlanInserts(
        string schema,
        string table,
        IReadOnlyList<ColumnMapping> mappings,
        IReadOnlyList<object?[]> rows,
        SqlDialect dialect,
        SqlParameterStyle style = SqlParameterStyle.Named)
    {
        ArgumentNullException.ThrowIfNull(mappings);
        ArgumentNullException.ThrowIfNull(rows);

        var mappingList = mappings.ToList();
        var usable = mappingList
            .Where(static mapping => mapping.Status != ColumnCompatibility.Incompatible || mapping.Force)
            .ToArray();
        if (usable.Length == 0 || rows.Count == 0)
        {
            return Array.Empty<CopyBatch>();
        }

        var batches = new List<CopyBatch>();
        var targetNames = usable.Select(static mapping => mapping.TargetName).ToArray();
        var sourceIndexes = usable.Select(mapping => mappingList.IndexOf(mapping)).ToArray();

        // SQL Server 单语句参数上限 2100 个参数，按列数回推行数；其余方言沿用 500 行/批。
        var batchRows = dialect == SqlDialect.SqlServer
            ? Math.Max(1, Math.Min(BatchSize, 2000 / Math.Max(1, usable.Length)))
            : BatchSize;

        for (var start = 0; start < rows.Count; start += batchRows)
        {
            var size = Math.Min(batchRows, rows.Count - start);
            var parameters = new List<object?>(size * usable.Length);
            var valueTuples = new List<string>(size);

            for (var rowOffset = 0; rowOffset < size; rowOffset++)
            {
                var row = rows[start + rowOffset];
                var placeholders = new List<string>(usable.Length);
                foreach (var sourceIndex in sourceIndexes)
                {
                    parameters.Add(row[sourceIndex]);
                    placeholders.Add(Placeholder(style, parameters.Count));
                }

                valueTuples.Add("(" + string.Join(", ", placeholders) + ")");
            }

            var columns = string.Join(", ", targetNames.Select(name => UpdatePlanner.Quote(name, dialect)));
            var sql = "insert into " + UpdatePlanner.Qualified(schema, table, dialect) +
                      " (" + columns + ") values " + string.Join(", ", valueTuples);
            batches.Add(new CopyBatch(sql, parameters, size));
        }

        return batches;
    }

    private static (ColumnCompatibility Status, string? Warning) Classify(string sourceType, string targetType)
    {
        var source = Family(sourceType);
        var target = Family(targetType);

        if (source == target)
        {
            return (ColumnCompatibility.Compatible, null);
        }

        if (source == TypeFamily.Binary || target == TypeFamily.Binary)
        {
            return (ColumnCompatibility.Incompatible, "二进制类型与其它类型不兼容，跳过该列");
        }

        if (source == TypeFamily.Text && target == TypeFamily.Text)
        {
            return (ColumnCompatibility.Compatible, null);
        }

        if (source == TypeFamily.Numeric && target == TypeFamily.Numeric)
        {
            return (ColumnCompatibility.Compatible, null);
        }

        if (source == TypeFamily.Text || target == TypeFamily.Text)
        {
            return (ColumnCompatibility.WarnConvert, "文本与非文本类型之间搬运，可能触发隐式转换");
        }

        return (ColumnCompatibility.WarnConvert, "类型不同，插入时按目标类型转换");
    }

    private static TypeFamily Family(string? typeName)
    {
        var type = (typeName ?? string.Empty).ToLowerInvariant();
        if (type.Contains("bool", StringComparison.Ordinal))
        {
            return TypeFamily.Boolean;
        }

        if (type.Contains("bytea", StringComparison.Ordinal) || type.Contains("blob", StringComparison.Ordinal)
            || type.Contains("binary", StringComparison.Ordinal))
        {
            return TypeFamily.Binary;
        }

        if (type.Contains("date", StringComparison.Ordinal) || type.Contains("time", StringComparison.Ordinal))
        {
            return TypeFamily.Temporal;
        }

        if (type.Contains("int", StringComparison.Ordinal) || type.Contains("serial", StringComparison.Ordinal)
            || type.Contains("numeric", StringComparison.Ordinal) || type.Contains("decimal", StringComparison.Ordinal)
            || type.Contains("double", StringComparison.Ordinal) || type.Contains("real", StringComparison.Ordinal)
            || type.Contains("float", StringComparison.Ordinal) || type.Contains("money", StringComparison.Ordinal))
        {
            return TypeFamily.Numeric;
        }

        if (type.Contains("char", StringComparison.Ordinal) || type.Contains("text", StringComparison.Ordinal)
            || type.Contains("json", StringComparison.Ordinal) || type.Contains("xml", StringComparison.Ordinal))
        {
            return TypeFamily.Text;
        }

        return TypeFamily.Unknown;
    }

    private static string Placeholder(SqlParameterStyle style, int index) =>
        style == SqlParameterStyle.Named ? "@p" + index : "$" + index;

    private enum TypeFamily
    {
        Unknown,
        Text,
        Numeric,
        Boolean,
        Temporal,
        Binary,
    }
}
