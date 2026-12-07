using System.Globalization;

namespace DataSurf.Core.Editing;

/// <summary>批量修改口径：置空 / 同值 / 递增填充 / 从另一列复制。</summary>
public enum BulkEditMode
{
    /// <summary>选中单元格全部写 SQL NULL。</summary>
    SetNull,

    /// <summary>选中单元格写成同一个值。</summary>
    SetValue,

    /// <summary>从首行原值起按步长逐行递增。</summary>
    IncrementFill,

    /// <summary>把指定源列的值复制到目标列。</summary>
    CopyToColumn,
}

/// <summary>一处批量改动：行号、目标列下标与待写值。</summary>
public sealed record BulkChange(int RowIndex, int ColumnIndex, object? Value);

/// <summary>
/// 批量修改纯计划：只算“哪些行的哪一列写入什么”，不碰数据库与界面。
/// 递增填充遇到非数值行跳过该行（不产生改动），其余口径逐行生成。
/// </summary>
public static class BulkEditPlanner
{
    /// <summary>
    /// 按口径为选中行生成改动清单。
    /// </summary>
    /// <param name="rows">当前结果原始行（界面层传可见行）。</param>
    /// <param name="targetColumn">目标列下标。</param>
    /// <param name="mode">批量口径。</param>
    /// <param name="argument">同值口径为待写值；递增口径为步长；复制口径为源列下标。</param>
    public static IReadOnlyList<BulkChange> Plan(
        IReadOnlyList<object?[]> rows,
        int targetColumn,
        BulkEditMode mode,
        object? argument = null)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (targetColumn < 0)
        {
            return Array.Empty<BulkChange>();
        }

        var changes = new List<BulkChange>(rows.Count);
        switch (mode)
        {
            case BulkEditMode.SetNull:
                foreach (var row in EnumerateRows(rows))
                {
                    changes.Add(new BulkChange(row.Index, targetColumn, null));
                }

                break;

            case BulkEditMode.SetValue:
                foreach (var row in EnumerateRows(rows))
                {
                    changes.Add(new BulkChange(row.Index, targetColumn, argument));
                }

                break;

            case BulkEditMode.IncrementFill:
                PlanIncrement(rows, targetColumn, argument, changes);
                break;

            case BulkEditMode.CopyToColumn:
                PlanCopy(rows, targetColumn, argument, changes);
                break;
        }

        return changes;
    }

    private static void PlanIncrement(
        IReadOnlyList<object?[]> rows,
        int targetColumn,
        object? argument,
        List<BulkChange> changes)
    {
        if (rows.Count == 0)
        {
            return;
        }

        var step = CoerceStep(argument);
        if (!TryParseNumber(rows[0], targetColumn, out var start))
        {
            return;
        }

        for (var index = 0; index < rows.Count; index++)
        {
            changes.Add(new BulkChange(index, targetColumn, start + step * index));
        }
    }

    private static void PlanCopy(
        IReadOnlyList<object?[]> rows,
        int targetColumn,
        object? argument,
        List<BulkChange> changes)
    {
        if (argument is not int sourceColumn || sourceColumn < 0)
        {
            return;
        }

        foreach (var row in EnumerateRows(rows))
        {
            var value = row.Item is not null && sourceColumn < row.Item.Length ? row.Item[sourceColumn] : null;
            changes.Add(new BulkChange(row.Index, targetColumn, value));
        }
    }

    private static decimal CoerceStep(object? argument) =>
        argument switch
        {
            null => 1m,
            decimal d => d,
            int i => i,
            long l => l,
            double db => (decimal)db,
            string text => decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) ? parsed : 1m,
            _ => 1m,
        };

    private static bool TryParseNumber(object?[] row, int column, out decimal number)
    {
        number = 0m;
        if (column >= row.Length)
        {
            return false;
        }

        var raw = row[column];
        if (raw is null)
        {
            return false;
        }

        return decimal.TryParse(
            raw.ToString(),
            NumberStyles.Any,
            CultureInfo.InvariantCulture,
            out number);
    }

    private static IEnumerable<(int Index, object?[] Item)> EnumerateRows(IReadOnlyList<object?[]> rows)
    {
        for (var index = 0; index < rows.Count; index++)
        {
            yield return (index, rows[index]);
        }
    }
}
