using DataSurf.Desktop.Localization;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Workspace.Search;

/// <summary>搜索的结构范围：整库 / 当前 schema / 当前对象 / 当前文件。</summary>
internal enum SearchScope
{
    WholeDatabase,
    CurrentSchema,
    CurrentObject,
    CurrentFile,
}

/// <summary>搜索的文本上下文口径：全量、仅注释、仅字符串，以及各类排除组合。</summary>
internal enum SearchTextContext
{
    Anywhere,
    InComments,
    InStringLiterals,
    ExceptComments,
    ExceptStringLiterals,
    ExceptCommentsAndStringLiterals,
}

/// <summary>一次文件内匹配：偏移、长度，以及是否落在注释 / 字符串字面量里。</summary>
internal sealed record UsageMatch(int Offset, int Length, bool InComment, bool InString);

/// <summary>
/// 结构范围判定所依赖的当前上下文。任一取值为空，对应窄范围就如实提示无数据，
/// 不静默回退到整库。
/// </summary>
internal sealed class SearchScopeContext
{
    /// <summary>当前选中对象所在的 schema（容器名）。</summary>
    public string? CurrentSchema { get; init; }

    /// <summary>当前选中对象名。</summary>
    public string? CurrentObjectName { get; init; }

    /// <summary>当前编辑器文档标题（页签名或文件名）。</summary>
    public string? CurrentFileTitle { get; init; }
}

/// <summary>
/// 搜索上下文的纯逻辑判定：结构范围过滤与注释 / 字符串字面量上下文过滤。
/// 词法分类复用 <see cref="SqlLexer"/>，与编辑器着色、诊断保持同一套口径。
/// </summary>
internal static class SearchContextModel
{
    /// <summary>结构范围的展示名，顺序与 <see cref="SearchScope"/> 一致。</summary>
    public static IReadOnlyList<string> ScopeLabels =>
    [
        Ui.T("Scope Whole Database"),
        Ui.T("Scope Current Schema"),
        Ui.T("Scope Current Object"),
        Ui.T("Scope Current File"),
    ];

    /// <summary>文本上下文的展示名，顺序与 <see cref="SearchTextContext"/> 一致。</summary>
    public static IReadOnlyList<string> ContextLabels =>
    [
        Ui.T("Context Anywhere"),
        Ui.T("Context In Comments"),
        Ui.T("Context In String Literals"),
        Ui.T("Context Except Comments"),
        Ui.T("Context Except String Literals"),
        Ui.T("Context Except Comments And Strings"),
    ];

    /// <summary>按结构范围判断一条候选是否落在范围内；数据缺失时返回 <see langword="false"/> 并给出提示。</summary>
    public static bool InScope(SearchScope scope, SearchEntry entry, SearchScopeContext context, out string? hint)
    {
        hint = null;
        switch (scope)
        {
            case SearchScope.WholeDatabase:
                return true;

            case SearchScope.CurrentSchema:
                if (string.IsNullOrWhiteSpace(context.CurrentSchema))
                {
                    hint = Ui.T("No Selected Schema For Scope");
                    return false;
                }

                return entry.Kind.Equals("对象", StringComparison.OrdinalIgnoreCase)
                    && entry.Container?.Equals(context.CurrentSchema, StringComparison.OrdinalIgnoreCase) == true;

            case SearchScope.CurrentObject:
                if (string.IsNullOrWhiteSpace(context.CurrentObjectName))
                {
                    hint = Ui.T("No Selected Object For Scope");
                    return false;
                }

                return entry.Kind.Equals("对象", StringComparison.OrdinalIgnoreCase)
                    && entry.Title.Equals(context.CurrentObjectName, StringComparison.OrdinalIgnoreCase);

            case SearchScope.CurrentFile:
                if (string.IsNullOrWhiteSpace(context.CurrentFileTitle))
                {
                    hint = Ui.T("No Open File For Scope");
                    return false;
                }

                return entry.Kind.Equals("文档", StringComparison.OrdinalIgnoreCase)
                    && entry.Title.Equals(context.CurrentFileTitle, StringComparison.OrdinalIgnoreCase);

            default:
                return true;
        }
    }

    /// <summary>
    /// 收集 <paramref name="text"/> 中 <paramref name="needle"/> 的全部出现，并按
    /// <paramref name="context"/> 过滤注释 / 字符串归属。查找复用 <see cref="OccurrenceFinder"/>。
    /// </summary>
    public static IReadOnlyList<UsageMatch> FilterOccurrences(string text, string needle, SearchTextContext context)
    {
        var offsets = OccurrenceFinder.FindOffsets(text, needle);
        if (offsets.Count == 0)
        {
            return Array.Empty<UsageMatch>();
        }

        var tokens = SqlLexer.Tokenize(text);
        var matches = new List<UsageMatch>(offsets.Count);
        var length = Math.Max(1, needle.Length);
        foreach (var offset in offsets)
        {
            var inComment = Overlaps(tokens, offset, length, SqlTokenKind.Comment);
            var inString = Overlaps(tokens, offset, length, SqlTokenKind.String);
            if (Accept(context, inComment, inString))
            {
                matches.Add(new UsageMatch(offset, length, inComment, inString));
            }
        }

        return matches;
    }

    private static bool Accept(SearchTextContext context, bool inComment, bool inString) => context switch
    {
        SearchTextContext.Anywhere => true,
        SearchTextContext.InComments => inComment,
        SearchTextContext.InStringLiterals => inString,
        SearchTextContext.ExceptComments => !inComment,
        SearchTextContext.ExceptStringLiterals => !inString,
        SearchTextContext.ExceptCommentsAndStringLiterals => !inComment && !inString,
        _ => true,
    };

    private static bool Overlaps(IReadOnlyList<SqlToken> tokens, int start, int length, SqlTokenKind kind)
    {
        var end = start + length;
        foreach (var token in tokens)
        {
            if (token.Kind != kind)
            {
                continue;
            }

            var tokenEnd = token.Start + token.Length;
            if (token.Start < end && tokenEnd > start)
            {
                return true;
            }
        }

        return false;
    }
}
