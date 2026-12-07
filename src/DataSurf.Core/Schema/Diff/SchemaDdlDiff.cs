namespace DataSurf.Core.Schema.Diff;

/// <summary>一行 DDL 差异：equal 两侧相同，left 仅左侧有，right 仅右侧有。</summary>
public sealed record DiffLine(string Side, string Text);

/// <summary>
/// 两段 DDL 文本的行级比较。只做同库同类型对象两两对比，不跨库；
/// 算法为标准 LCS，结果供 DiffView 按行着色展示。
/// </summary>
public static class SchemaDdlDiff
{
    /// <summary>
    /// 比较两段 DDL 文本，逐行标出相同、左侧独有、右侧独有。
    /// </summary>
    /// <param name="left">左侧对象定义。</param>
    /// <param name="right">右侧对象定义。</param>
    /// <returns>按原文顺序排列的差异行。</returns>
    public static IReadOnlyList<DiffLine> Compare(string left, string right)
    {
        var leftLines = SplitLines(left);
        var rightLines = SplitLines(right);
        var n = leftLines.Length;
        var m = rightLines.Length;
        var lcs = new int[n + 1, m + 1];

        for (var i = n - 1; i >= 0; i--)
        {
            for (var j = m - 1; j >= 0; j--)
            {
                lcs[i, j] = leftLines[i].Equals(rightLines[j], StringComparison.Ordinal)
                    ? lcs[i + 1, j + 1] + 1
                    : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);
            }
        }

        var lines = new List<DiffLine>(n + m);
        var x = 0;
        var y = 0;
        while (x < n && y < m)
        {
            if (leftLines[x].Equals(rightLines[y], StringComparison.Ordinal))
            {
                lines.Add(new DiffLine("equal", leftLines[x]));
                x++;
                y++;
            }
            else if (lcs[x + 1, y] >= lcs[x, y + 1])
            {
                lines.Add(new DiffLine("left", leftLines[x]));
                x++;
            }
            else
            {
                lines.Add(new DiffLine("right", rightLines[y]));
                y++;
            }
        }

        while (x < n)
        {
            lines.Add(new DiffLine("left", leftLines[x]));
            x++;
        }

        while (y < m)
        {
            lines.Add(new DiffLine("right", rightLines[y]));
            y++;
        }

        return lines;
    }

    private static string[] SplitLines(string? text) =>
        (text ?? string.Empty)
        .Replace("\r\n", "\n", StringComparison.Ordinal)
        .Split('\n', StringSplitOptions.RemoveEmptyEntries);
}
