namespace DataSurf.Core.History;

/// <summary>单行在两份文本中的相对状态。</summary>
public enum DiffKind
{
    /// <summary>两侧都存在且内容相同。</summary>
    Same,

    /// <summary>仅新文本一侧存在。</summary>
    Added,

    /// <summary>仅旧文本一侧存在。</summary>
    Removed,
}

/// <summary>一行 diff：左右行号，自身为空表示这一侧没有。</summary>
public sealed record DiffRow(DiffKind Kind, int? OldLine, int? NewLine, string Text);

/// <summary>按行的最长公共子序列比较，给历史面板与 diff 视图共用。</summary>
public static class LineDiff
{
    /// <summary>按行最长公共子序列比较两份文本，逐行给出相同、新增或删除状态及行号。</summary>
    /// <param name="oldText">旧文本。</param>
    /// <param name="newText">新文本。</param>
    /// <returns>带两侧行号的 diff 行序列。</returns>
    public static IReadOnlyList<DiffRow> Compare(string oldText, string newText)
    {
        var before = Split(oldText);
        var after = Split(newText);
        var rows = new List<DiffRow>();

        var table = new int[before.Length + 1, after.Length + 1];
        for (var i = before.Length - 1; i >= 0; i--)
        {
            for (var j = after.Length - 1; j >= 0; j--)
            {
                table[i, j] = before[i] == after[j]
                    ? table[i + 1, j + 1] + 1
                    : Math.Max(table[i + 1, j], table[i, j + 1]);
            }
        }

        int a = 0, b = 0;
        while (a < before.Length && b < after.Length)
        {
            if (before[a] == after[b])
            {
                rows.Add(new DiffRow(DiffKind.Same, a + 1, b + 1, before[a]));
                a++;
                b++;
            }
            else if (table[a + 1, b] >= table[a, b + 1])
            {
                rows.Add(new DiffRow(DiffKind.Removed, a + 1, null, before[a]));
                a++;
            }
            else
            {
                rows.Add(new DiffRow(DiffKind.Added, null, b + 1, after[b]));
                b++;
            }
        }

        while (a < before.Length)
        {
            rows.Add(new DiffRow(DiffKind.Removed, a + 1, null, before[a]));
            a++;
        }

        while (b < after.Length)
        {
            rows.Add(new DiffRow(DiffKind.Added, null, b + 1, after[b]));
            b++;
        }

        return rows;
    }

    /// <summary>diff 面板的文本形式：改动行前缀与行号，上下文行照抄。</summary>
    public static string ToText(IReadOnlyList<DiffRow> rows)
    {
        var builder = new System.Text.StringBuilder();
        foreach (var row in rows)
        {
            var prefix = row.Kind switch
            {
                DiffKind.Added => "+",
                DiffKind.Removed => "-",
                _ => " ",
            };
            if (row.Kind == DiffKind.Same)
            {
                builder.Append(' ').Append(row.NewLine?.ToString().PadLeft(4)).Append("  ").Append(row.Text);
            }
            else
            {
                builder.Append(prefix).Append((row.OldLine ?? row.NewLine)?.ToString().PadLeft(4)).Append("  ").Append(row.Text);
            }

            builder.Append('\n');
        }

        return builder.ToString();
    }

    private static string[] Split(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
}
