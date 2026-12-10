namespace DataSurf.Core.Results;

/// <summary>两段文本的逐字符差异；只统计，不生成富文本 diff。</summary>
public sealed record TextDifference(
    bool Same,
    int FirstDifference,
    int DifferentCharacters,
    int LeftLines,
    int RightLines)
{
    /// <summary>逐字符比较两段文本，给出首个不同位置、不同字符数与两侧行数；换行口径统一为 \n。</summary>
    /// <param name="left">左侧文本，可为空。</param>
    /// <param name="right">右侧文本，可为空。</param>
    /// <returns>文本差异统计结果。</returns>
    public static TextDifference Compare(string? left, string? right)
    {
        var a = (left ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal);
        var b = (right ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal);
        var shared = Math.Min(a.Length, b.Length);
        var first = -1;
        var different = Math.Abs(a.Length - b.Length);
        for (var i = 0; i < shared; i++)
        {
            if (a[i] == b[i])
            {
                continue;
            }

            if (first < 0)
            {
                first = i;
            }

            different++;
        }

        if (first < 0 && a.Length != b.Length)
        {
            first = shared;
        }

        return new TextDifference(
            first < 0 && a.Length == b.Length,
            first,
            different,
            CountLines(a),
            CountLines(b));
    }

    private static int CountLines(string value) =>
        value.Length == 0 ? 0 : value.Count(static ch => ch == '\n') + 1;
}
