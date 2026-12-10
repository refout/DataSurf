namespace DataSurf.Sql.Structure;

/// <summary>文本区间。所有结构产出都以偏移表达，界面据此定位，不做二次解析。</summary>
public readonly record struct TextRange(int Start, int Length)
{
    /// <summary>区间末字符之后的偏移量（Start + Length）。</summary>
    public int End => Start + Length;

    /// <summary>从给定文本中切出本区间对应的子串。</summary>
    /// <param name="text">原文本。</param>
    /// <returns>区间覆盖的子串。</returns>
    public string Slice(string text) => text.Substring(Start, Length);
}
