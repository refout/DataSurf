using System.Text;
using DataSurf.Abstractions;
using DataSurf.Core.Editing;
using DataSurf.Core.Sql;

namespace DataSurf.Desktop.Grid.Actions;

/// <summary>CSV 导入结果：已插入行数、跳过行数与首个错误信息。</summary>
public sealed record CsvImportReport(int Inserted, int Skipped, string? Error);

/// <summary>
/// 网格侧 CSV 导入：按选项解析文件，映射到目标列（跳过标识/计算列），
/// 用参数化 INSERT 写入真实库；不改动导入目标表之外的数据。
/// </summary>
public static class GridCsvImporter
{
    /// <summary>解析 CSV 并把行映射到目标列，用参数化 INSERT 写入目标表；跳过标识/计算列。</summary>
    /// <param name="session">当前数据库会话。</param>
    /// <param name="schema">目标表所在模式，可空。</param>
    /// <param name="table">目标表名。</param>
    /// <param name="columns">目标表的列信息集合。</param>
    /// <param name="filePath">CSV 文件路径。</param>
    /// <param name="options">分隔符、引号、编码等导入选项。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>导入结果：已插入行数、跳过行数与首个错误信息。</returns>
    public static async Task<CsvImportReport> ImportAsync(
        IDbSession session,
        string? schema,
        string table,
        IReadOnlyList<ColumnInfo> columns,
        string filePath,
        CsvImportOptions options,
        CancellationToken cancellationToken)
    {
        string text;
        try
        {
            text = await File.ReadAllTextAsync(filePath, options.GetEncoding(), cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            return new CsvImportReport(0, 0, "读取文件失败：" + ex.Message);
        }

        var rows = GridCsvParser.Parse(text, options);
        if (rows.Count == 0)
        {
            return new CsvImportReport(0, 0, "CSV 没有数据行");
        }

        var policy = ResultColumnOptionsWindow.LoadPolicy();
        var targets = columns
            .Where(column => !ResultColumnOptionsWindow.ShouldSkip(column, policy.SkipComputed, policy.SkipGenerated))
            .ToList();
        if (targets.Count == 0)
        {
            return new CsvImportReport(0, 0, "没有可写入的目标列");
        }

        var header = options.IncludeHeader ? rows[0] : null;
        var body = options.IncludeHeader ? rows.Skip(1).ToList() : rows;
        var targetSourceIndexes = targets
            .Select(target => header is null
                ? targets.IndexOf(target)
                : Array.FindIndex(header, h => h.Trim().Equals(target.Name, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        var dialect = CopyAsSql.FromProviderId(session.Descriptor.Id);
        var qualified = CopyAsSql.QualifiedInternal(schema, table, dialect);
        var columnList = string.Join(", ", targets.Select(c => CopyAsSql.Quote(c.Name, dialect)));

        var inserted = 0;
        var skipped = 0;
        foreach (var row in body)
        {
            var parameters = new List<object?>(targets.Count);
            var placeholders = new List<string>(targets.Count);
            for (var i = 0; i < targets.Count; i++)
            {
                var source = targetSourceIndexes[i];
                var raw = source >= 0 && source < row.Length ? row[source] : string.Empty;
                parameters.Add(string.IsNullOrEmpty(raw) ? null : ValueCoercion.Coerce(raw, targets[i]));
                placeholders.Add("@p" + (i + 1));
            }

            var sql = "insert into " + qualified + " (" + columnList + ") values (" + string.Join(", ", placeholders) + ");";
            try
            {
                await session.ExecuteWithParametersAsync(sql, parameters, SqlParameterStyle.Named, cancellationToken);
                inserted++;
            }
            catch (ProviderException ex)
            {
                skipped++;
                return new CsvImportReport(inserted, skipped, "第 " + (inserted + skipped) + " 行失败：" + ex.Message);
            }
        }

        return new CsvImportReport(inserted, skipped, null);
    }
}
