namespace DataSurf.Sql.Structure;

/// <summary>文本区间。所有结构产出都以偏移表达，界面据此定位，不做二次解析。</summary>
public readonly record struct TextRange(int Start, int Length)
{
    public int End => Start + Length;

    public string Slice(string text) => text.Substring(Start, Length);
}
