namespace DataSurf.Core.Console;

/// <summary>
/// 重构前后对照：别名补全 / CTE 提取等动作在回填编辑器之前，先给这份预览，
/// 用户可接受（回填 Rewritten）或拒绝（保留 Original）。只做词法对照，不校验语义。
/// </summary>
public sealed record RefactorPreview(
    string Original,
    string Rewritten,
    IReadOnlyList<string> Notes,
    IReadOnlyList<string> RemovedLines,
    IReadOnlyList<string> AddedLines)
{
    /// <summary>改写后与原文是否一致；一致时无需弹预览、也不回填。</summary>
    public bool Changed => !string.Equals(Original, Rewritten, StringComparison.Ordinal);

    /// <summary>从一次重构结果构造预览，并按行切出被删 / 新增的行。</summary>
    public static RefactorPreview Build(string original, RefactorResult result)
    {
        var left = SplitLines(original);
        var right = SplitLines(result.Sql);
        var removed = new List<string>();
        var added = new List<string>();

        var common = Math.Min(left.Count, right.Count);
        for (var i = 0; i < common; i++)
        {
            if (!string.Equals(left[i], right[i], StringComparison.Ordinal))
            {
                removed.Add(left[i]);
                added.Add(right[i]);
            }
        }

        for (var i = common; i < left.Count; i++)
        {
            removed.Add(left[i]);
        }

        for (var i = common; i < right.Count; i++)
        {
            added.Add(right[i]);
        }

        return new RefactorPreview(original, result.Sql, result.Notes, removed, added);
    }

    private static IReadOnlyList<string> SplitLines(string? sql) =>
        (sql ?? string.Empty)
        .Replace("\r\n", "\n", StringComparison.Ordinal)
        .Split('\n', StringSplitOptions.RemoveEmptyEntries);
}
