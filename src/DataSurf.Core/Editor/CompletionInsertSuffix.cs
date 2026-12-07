namespace DataSurf.Core.Editor;

/// <summary>补全插入文本的纯规则：关键字后补一个空格，标识符（表名 / 列名 / 函数等）不补。</summary>
public static class CompletionInsertSuffix
{
    /// <summary>按候选类别返回补全词之后需要追加的后缀。</summary>
    public static string ForKind(string kind)
        => string.Equals(kind, "keyword", StringComparison.Ordinal) ? " " : string.Empty;
}
