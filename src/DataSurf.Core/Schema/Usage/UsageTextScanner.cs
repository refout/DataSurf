namespace DataSurf.Core.Schema.Usage;

/// <summary>命中片段：相对命中行文本的偏移与长度。</summary>
public readonly record struct UsageTextSpan(int Start, int Length);

/// <summary>一条正文行级命中：行号、行文本、高亮片段、前后各两行上下文与行级分类。</summary>
public sealed record UsageLineMatch(
    int LineNumber,
    string LineText,
    IReadOnlyList<UsageTextSpan> Highlights,
    string ContextBefore,
    string ContextAfter)
{
    /// <summary>命中是否落在注释行或行尾注释里。</summary>
    public bool IsComment { get; init; }

    /// <summary>命中是否落在导入 / 引用声明子句里。</summary>
    public bool IsImport { get; init; }

    /// <summary>语句读写访问口径。</summary>
    public UsageAccess Access { get; init; } = UsageAccess.Unknown;
}

/// <summary>
/// 对象定义正文的纯文本扫描：按行找出目标标识符出现的位置，
/// 不连库、不解析 SQL 语义，供用法结果分组与预览复用。
/// </summary>
public static class UsageTextScanner
{
    /// <summary>
    /// 扫描 <paramref name="text"/> 中 <paramref name="needle"/> 的全部行级命中。
    /// 匹配大小写不敏感；标识符边界外的子串（如 <c>demo_customer2</c> 里的 <c>demo_customer</c>）不计入。
    /// </summary>
    public static IReadOnlyList<UsageLineMatch> Scan(string text, string needle)
    {
        var matches = new List<UsageLineMatch>();
        if (string.IsNullOrEmpty(text) || string.IsNullOrWhiteSpace(needle))
        {
            return matches;
        }

        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var trimmed = lines[index].Trim();
            var spans = FindSpans(trimmed, needle);
            if (spans.Count == 0)
            {
                continue;
            }

            var before = index > 0 ? lines[index - 1].TrimEnd() : string.Empty;
            var after = index + 1 < lines.Length ? lines[index + 1].TrimEnd() : string.Empty;
            var firstSpan = spans[0];
            var match = new UsageLineMatch(index + 1, trimmed, spans, before, after)
            {
                IsComment = UsageClassifier.IsCommentLine(trimmed)
                    || UsageClassifier.IsCommentHit(trimmed, firstSpan),
                IsImport = UsageClassifier.IsImportLine(trimmed),
                Access = UsageClassifier.ClassifyAccess(trimmed),
            };
            matches.Add(match);
        }

        return matches;
    }

    /// <summary>在单行内收集满足标识符边界的命中片段。</summary>
    internal static List<UsageTextSpan> FindSpans(string line, string needle)
    {
        var spans = new List<UsageTextSpan>();
        var search = 0;
        while (search <= line.Length - needle.Length)
        {
            var start = line.IndexOf(needle, search, StringComparison.OrdinalIgnoreCase);
            if (start < 0)
            {
                break;
            }

            var end = start + needle.Length;
            var leftOk = start == 0 || !IsIdentifierChar(line[start - 1]);
            var rightOk = end >= line.Length || !IsIdentifierChar(line[end]);
            if (leftOk && rightOk)
            {
                spans.Add(new UsageTextSpan(start, needle.Length));
            }

            search = end;
        }

        return spans;
    }

    private static bool IsIdentifierChar(char value) =>
        char.IsLetterOrDigit(value) || value == '_';
}
