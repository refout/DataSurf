using System.Globalization;
using System.Text;
using DataSurf.Abstractions;

namespace DataSurf.Core.Results;

/// <summary>一行差异的归属。</summary>
/// <summary>一行差异的归属。</summary>
public enum DiffKind
{
    /// <summary>仅左侧结果集存在该行。</summary>
    LeftOnly,

    /// <summary>仅右侧结果集存在该行。</summary>
    RightOnly,

    /// <summary>两侧都匹配到该行，但部分列值不同。</summary>
    Changed,
}

/// <summary>一列的左右值；两边相同就不列出。</summary>
public sealed record DiffCell(string Column, object? Left, object? Right);

/// <summary>结果集之间的一行差异：归属类型、展示标签、两侧行号与不一致列清单。</summary>
/// <param name="Kind">差异归属类型。</param>
/// <param name="Label">界面展示用的行标识，如主键值或“第 N 行”。</param>
/// <param name="LeftIndex">左侧行号；该行不在左侧时为空。</param>
/// <param name="RightIndex">右侧行号；该行不在右侧时为空。</param>
/// <param name="Cells">两侧取值不一致的列；单边存在行为空。</param>
public sealed record DiffRow(
    DiffKind Kind,
    string Label,
    int? LeftIndex,
    int? RightIndex,
    IReadOnlyList<DiffCell> Cells);

/// <summary>比较结果：匹配策略、参与比较的列、是否只比了已加载窗口。</summary>
public sealed record DiffResult(
    IReadOnlyList<DiffRow> Rows,
    IReadOnlyList<string> Columns,
    string Strategy,
    bool Partial);

/// <summary>
/// 两个结果集的行级比较：有主键按主键，没主键按全列计数匹配。
/// 只读，不生成任何同步语句。
/// </summary>
public static class ResultSetDiff
{
    /// <summary>
    /// 逐行比较两个结果集：给定主键列时按主键匹配，否则按全列签名计数匹配；只读比较，不生成同步语句。
    /// </summary>
    /// <param name="left">左侧结果集。</param>
    /// <param name="right">右侧结果集。</param>
    /// <param name="keyColumns">用于匹配行的键列；为空时退回全列签名匹配。</param>
    /// <returns>差异行清单、参与比较的列、匹配策略与是否只比较了已加载窗口。</returns>
    public static DiffResult Compare(
        QueryResult left,
        QueryResult right,
        IReadOnlyCollection<string>? keyColumns = null)
    {
        var leftNames = left.Columns.Select(static c => c.Name).ToArray();
        var rightNames = right.Columns.Select(static c => c.Name).ToArray();
        var shared = leftNames.Intersect(rightNames, StringComparer.OrdinalIgnoreCase).ToArray();
        var partial = left.Truncated || right.Truncated;
        var columns = shared.Length > 0 ? shared : leftNames;

        var leftPositions = Index(shared, leftNames);
        var rightPositions = Index(shared, rightNames);

        var keys = keyColumns?
            .Where(key => shared.Contains(key, StringComparer.OrdinalIgnoreCase))
            .ToArray() ?? Array.Empty<string>();
        var useKeys = keys.Length > 0;

        var rows = new List<DiffRow>();
        var mismatch = shared.Length < leftNames.Length || shared.Length < rightNames.Length;
        var strategy = useKeys
            ? "按主键匹配（" + string.Join(", ", keys) + "）"
            : shared.Length == leftNames.Length && shared.Length == rightNames.Length
                ? "无主键，按全列匹配"
                : "无主键，按列名交集全列匹配";
        if (mismatch)
        {
            strategy += "；列结构不一致，按列名交集比较";
        }

        if (useKeys)
        {
            var buckets = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            for (var i = 0; i < right.Rows.Count; i++)
            {
                var key = KeyOf(right.Rows[i], rightPositions, keys, rightNames);
                if (!buckets.TryGetValue(key, out var list))
                {
                    buckets[key] = list = new List<int>();
                }

                list.Add(i);
            }

            for (var i = 0; i < left.Rows.Count; i++)
            {
                var key = KeyOf(left.Rows[i], leftPositions, keys, leftNames);
                if (buckets.TryGetValue(key, out var matches) && matches.Count > 0)
                {
                    var j = matches[0];
                    matches.RemoveAt(0);
                    var changes = Differences(left.Rows[i], right.Rows[j], shared, leftPositions, rightPositions);
                    if (changes.Count > 0)
                    {
                        rows.Add(new DiffRow(DiffKind.Changed, key, i, j, changes));
                    }
                }
                else
                {
                    rows.Add(new DiffRow(DiffKind.LeftOnly, key, i, null, Array.Empty<DiffCell>()));
                }
            }

            foreach (var pair in buckets)
            {
                foreach (var j in pair.Value)
                {
                    rows.Add(new DiffRow(DiffKind.RightOnly, pair.Key, null, j, Array.Empty<DiffCell>()));
                }
            }
        }
        else
        {
            var buckets = new Dictionary<string, Queue<int>>(StringComparer.Ordinal);
            for (var i = 0; i < right.Rows.Count; i++)
            {
                var signature = Signature(right.Rows[i], rightPositions);
                if (!buckets.TryGetValue(signature, out var queue))
                {
                    buckets[signature] = queue = new Queue<int>();
                }

                queue.Enqueue(i);
            }

            for (var i = 0; i < left.Rows.Count; i++)
            {
                var signature = Signature(left.Rows[i], leftPositions);
                if (buckets.TryGetValue(signature, out var queue) && queue.Count > 0)
                {
                    queue.Dequeue();
                }
                else
                {
                    rows.Add(new DiffRow(DiffKind.LeftOnly, "第 " + (i + 1) + " 行", i, null, Array.Empty<DiffCell>()));
                }
            }

            foreach (var pair in buckets)
            {
                while (pair.Value.Count > 0)
                {
                    var j = pair.Value.Dequeue();
                    rows.Add(new DiffRow(DiffKind.RightOnly, "第 " + (j + 1) + " 行", null, j, Array.Empty<DiffCell>()));
                }
            }
        }

        return new DiffResult(rows, shared, strategy, partial);
    }

    /// <summary>差异导出成 CSV，第一列是差异类型。</summary>
    public static string ToCsv(DiffResult diff)
    {
        var builder = new StringBuilder();
        builder.Append("差异类型,行");
        foreach (var column in diff.Columns)
        {
            builder.Append(',').Append(Csv(column + "（左）")).Append(',').Append(Csv(column + "（右）"));
        }

        builder.AppendLine();
        foreach (var row in diff.Rows)
        {
            builder.Append(Csv(row.Kind switch
            {
                DiffKind.LeftOnly => "仅左有",
                DiffKind.RightOnly => "仅右有",
                _ => "值不同",
            })).Append(',').Append(Csv(row.Label));
            var byColumn = row.Cells.ToDictionary(cell => cell.Column, StringComparer.OrdinalIgnoreCase);
            foreach (var column in diff.Columns)
            {
                if (byColumn.TryGetValue(column, out var cell))
                {
                    builder.Append(',').Append(Csv(Text(cell.Left))).Append(',').Append(Csv(Text(cell.Right)));
                }
                else
                {
                    builder.Append(",,");
                }
            }

            builder.AppendLine();
        }

        return builder.ToString();

        static string Csv(string value) => '"' + (value ?? string.Empty).Replace("\"", "\"\"", StringComparison.Ordinal) + '"';
    }

    private static IReadOnlyList<DiffCell> Differences(
        object?[] left,
        object?[] right,
        IReadOnlyList<string> shared,
        IReadOnlyDictionary<string, int> leftPositions,
        IReadOnlyDictionary<string, int> rightPositions)
    {
        var changes = new List<DiffCell>();
        foreach (var column in shared)
        {
            var l = left[leftPositions[column]];
            var r = right[rightPositions[column]];
            if (!Equals(Normalize(l), Normalize(r)))
            {
                changes.Add(new DiffCell(column, l, r));
            }
        }

        return changes;
    }

    private static string KeyOf(
        object?[] row,
        IReadOnlyDictionary<string, int> positions,
        IReadOnlyList<string> keys,
        IReadOnlyList<string> names)
    {
        var builder = new StringBuilder();
        foreach (var key in keys)
        {
            if (!positions.TryGetValue(key, out var index))
            {
                continue;
            }

            builder.Append(Text(row[index])).Append('\u001f');
        }

        return builder.ToString();
    }

    private static string Signature(object?[] row, IReadOnlyDictionary<string, int> positions)
    {
        var builder = new StringBuilder();
        foreach (var pair in positions.OrderBy(static p => p.Value))
        {
            builder.Append(Text(row[pair.Value])).Append('\u001f');
        }

        return builder.ToString();
    }

    private static IReadOnlyDictionary<string, int> Index(IReadOnlyList<string> shared, IReadOnlyList<string> names)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < names.Count; i++)
        {
            if (shared.Contains(names[i], StringComparer.OrdinalIgnoreCase) && !map.ContainsKey(names[i]))
            {
                map[names[i]] = i;
            }
        }

        return map;
    }

    private static object? Normalize(object? value) => value switch
    {
        DBNull => null,
        byte[] bytes => Convert.ToHexString(bytes),
        DateTime time => time.ToUniversalTime(),
        DateTimeOffset offset => offset.ToUniversalTime(),
        _ => value,
    };

    private static string Text(object? value) => value switch
    {
        null or DBNull => "NULL",
        byte[] bytes => "0x" + Convert.ToHexString(bytes),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };
}
