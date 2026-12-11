using System.Globalization;
using DataSurf.Abstractions;
using DataSurf.Core.Results.GridParity;
using DataSurf.Editor;

namespace DataSurf.Desktop.Grid.Filtering;

/// <summary>
/// 值位样本候选的唯一来源：当前结果集指定列的去重值前 N 个。条件对话框与全局筛选框共用，
/// 避免两处各写一套去重 / 截断 / 字符串化逻辑造成漂移。
/// </summary>
internal static class ValueSampleProvider
{
    /// <summary>值位样本候选上限：只取去重值前 20 个，是样本而非全量。</summary>
    public const int SampleValueLimit = 20;

    /// <summary>
    /// 按当前录入文本解析目标列；取该列在结果集中的去重值前 <see cref="SampleValueLimit"/> 个。
    /// 结果集为空、解析不到列、单元格为空时跳过；不做前缀过滤（前缀过滤由补全框统一处理）。
    /// </summary>
    public static IReadOnlyList<CompletionItem> Candidates(
        IReadOnlyList<ColumnInfo>? columns,
        IReadOnlyList<object?[]>? rows,
        string expressionText,
        string? fallbackColumn)
    {
        if (columns is null)
        {
            return Array.Empty<CompletionItem>();
        }

        var index = ResolveColumnIndex(columns, expressionText, fallbackColumn);
        if (index < 0 || rows is null)
        {
            return Array.Empty<CompletionItem>();
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var items = new List<CompletionItem>();
        foreach (var row in rows)
        {
            if (index >= row.Length)
            {
                continue;
            }

            var text = FormatCell(row[index]);
            if (text.Length == 0 || !seen.Add(text))
            {
                continue;
            }

            items.Add(new CompletionItem(text, "value"));
            if (items.Count >= SampleValueLimit)
            {
                break;
            }
        }

        return items;
    }

    private static int ResolveColumnIndex(
        IReadOnlyList<ColumnInfo> columns,
        string expressionText,
        string? fallbackColumn)
    {
        var parsed = ExpressionFilter.Parse(expressionText, columns);
        if (parsed.IsPredicate && parsed.IsValid && parsed.Clauses.Count > 0)
        {
            var clauseIndex = parsed.Clauses[0].Condition.ColumnIndex;
            if (clauseIndex >= 0 && clauseIndex < columns.Count)
            {
                return clauseIndex;
            }
        }

        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i].Name.Equals(fallbackColumn, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static string FormatCell(object? value) => value switch
    {
        null => string.Empty,
        DBNull => string.Empty,
        bool flag => flag ? "true" : "false",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
    };
}
