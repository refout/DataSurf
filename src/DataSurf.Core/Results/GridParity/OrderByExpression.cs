namespace DataSurf.Core.Results.GridParity;

/// <summary>
/// ORDER BY 条表达式解析结果：成功携带列序，复用 <see cref="SortOrderList"/> 同一元组模型；
/// 失败携带文案资源键与参数，界面层据此提示并保留原排序，不静默吞掉。
/// </summary>
public sealed record OrderByParseResult(
    bool Ok,
    IReadOnlyList<(string Column, bool Descending)> Orders,
    string? ErrorKey,
    string? ErrorArg)
{
    /// <summary>解析成功；列序按录入先后排列。</summary>
    public static OrderByParseResult Success(IReadOnlyList<(string Column, bool Descending)> orders) =>
        new(true, orders, null, null);

    /// <summary>解析失败；<paramref name="arg"/> 填入错误文案的 {0} 占位，可为空。</summary>
    public static OrderByParseResult Failure(string errorKey, string? arg = null) =>
        new(false, Array.Empty<(string Column, bool Descending)>(), errorKey, arg);
}

/// <summary>
/// 解析 ORDER BY 条直接录入的表达式：语法同 ORDER BY 子句，但不写 ORDER BY 关键字。
/// 支持 <c>列名</c>、<c>列名 asc|desc</c>、逗号分隔多列；列名大小写不敏感，命中后归一到结果列名。
/// </summary>
public static class OrderByExpression
{
    /// <summary>表达式为空。</summary>
    public const string ErrorEmpty = "Grid Order By Parse Empty";

    /// <summary>列名在当前结果列里找不到；参数为录入的列名。</summary>
    public const string ErrorUnknownColumn = "Grid Order By Parse Unknown Column";

    /// <summary>片段无法按「列名 [asc|desc]」解析；参数为原片段。</summary>
    public const string ErrorMalformed = "Grid Order By Parse Malformed";

    /// <summary>
    /// 解析录入文本。
    /// </summary>
    /// <param name="expression">条上录入的表达式，不含 ORDER BY 关键字。</param>
    /// <param name="availableColumns">当前结果列名集合，用于大小写不敏感匹配。</param>
    public static OrderByParseResult Parse(string? expression, IReadOnlyList<string> availableColumns)
    {
        var text = (expression ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return OrderByParseResult.Failure(ErrorEmpty);
        }

        var orders = new List<(string Column, bool Descending)>();
        var tokens = text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        foreach (var token in tokens)
        {
            var parts = token.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            string column;
            bool descending;
            switch (parts.Length)
            {
                case 1:
                    column = parts[0];
                    descending = false;
                    break;
                case 2:
                    column = parts[0];
                    if (!TryParseDirection(parts[1], out descending))
                    {
                        return OrderByParseResult.Failure(ErrorMalformed, token);
                    }

                    break;
                default:
                    return OrderByParseResult.Failure(ErrorMalformed, token);
            }

            var matched = MatchColumn(column, availableColumns);
            if (matched is null)
            {
                return OrderByParseResult.Failure(ErrorUnknownColumn, column);
            }

            orders.Add((matched, descending));
        }

        return orders.Count == 0
            ? OrderByParseResult.Failure(ErrorEmpty)
            : OrderByParseResult.Success(orders);
    }

    private static bool TryParseDirection(string token, out bool descending)
    {
        if (token.Equals("asc", StringComparison.OrdinalIgnoreCase))
        {
            descending = false;
            return true;
        }

        if (token.Equals("desc", StringComparison.OrdinalIgnoreCase))
        {
            descending = true;
            return true;
        }

        descending = false;
        return false;
    }

    private static string? MatchColumn(string column, IReadOnlyList<string> availableColumns)
    {
        foreach (var candidate in availableColumns)
        {
            if (candidate.Equals(column, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        return null;
    }
}
