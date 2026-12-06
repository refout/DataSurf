using DataSurf.Abstractions;

namespace DataSurf.Core.Results;

/// <summary>
/// 转置后的一格：沿用结果区原值类型，展示格式化由界面层负责。
/// </summary>
public sealed record TransposeCell(string Header, object? Value);

/// <summary>
/// 结果集转置纯算法：原列名成为首列（行标签），原每一行成为转置后的一列。
/// 只读计算，不写回原始结果；转置后的排序与导出都基于这份矩阵。
/// </summary>
public static class TransposeMatrix
{
    /// <summary>转置后首列的固定表头。</summary>
    public const string LabelHeader = "column";

    /// <summary>转置后的表头：首列为原列名标签，其后依次是原第 1..N 行。</summary>
    public static IReadOnlyList<string> Headers(IReadOnlyList<ColumnInfo> columns, int rowCount)
    {
        var headers = new List<string>(rowCount + 1) { LabelHeader };
        for (var row = 0; row < rowCount; row++)
        {
            headers.Add("row " + (row + 1));
        }

        return headers;
    }

    /// <summary>
    /// 转置矩阵：每一条内层列表对应原结果的一列，首元素是原列名，其余是各行原值。
    /// 原结果为空时返回空矩阵，不抛异常。
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<object?>> Transpose(
        IReadOnlyList<ColumnInfo> columns,
        IReadOnlyList<object?[]> rows)
    {
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(rows);

        if (columns.Count == 0 || rows.Count == 0)
        {
            return Array.Empty<IReadOnlyList<object?>>();
        }

        var matrix = new List<IReadOnlyList<object?>>(columns.Count);
        for (var column = 0; column < columns.Count; column++)
        {
            var transposed = new List<object?>(rows.Count + 1) { columns[column].Name };
            foreach (var row in rows)
            {
                transposed.Add(column < row.Length ? row[column] : null);
            }

            matrix.Add(transposed);
        }

        return matrix;
    }

    /// <summary>转置后行数（= 原列数）与列数（= 原行数 + 1）。</summary>
    public static (int Rows, int Columns) Shape(IReadOnlyList<ColumnInfo> columns, int rowCount) =>
        (columns.Count, rowCount + 1);
}
