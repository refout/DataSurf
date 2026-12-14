namespace DataSurf.Core.Results.GridParity;

/// <summary>
/// 一张表数据页的列布局快照：隐藏列名、显示顺序、首列固定。
/// 对应 DataGrip 表编辑器 <c>TableFileEditorState$Column</c> 的 enabled / position 两项，
/// 取证见 artifacts/_ev/javap（TableFileEditorState 字段表）。
/// </summary>
public sealed record ColumnLayoutSnapshot(
    IReadOnlyList<string> Hidden,
    IReadOnlyList<string> Order,
    bool FreezeFirst)
{
    /// <summary>默认布局：不隐藏、自然顺序、不固定。</summary>
    public static ColumnLayoutSnapshot Empty { get; } = new([], [], false);
}

/// <summary>
/// 列布局的持久化编码。落 ui.json 只存一段字符串，不新增嵌套结构；
/// 列名按 URI 规则转义后用分隔符拼接，避免标识符里的分隔符把记录切错。
/// </summary>
public static class ColumnLayoutCodec
{
    private const char FieldSeparator = '\u001f';
    private const char NameSeparator = '\u001e';

    /// <summary>编码；默认布局返回空串，读取端据此走默认。</summary>
    public static string Encode(ColumnLayoutSnapshot layout)
    {
        if (layout.Hidden.Count == 0 && layout.Order.Count == 0 && !layout.FreezeFirst)
        {
            return string.Empty;
        }

        return string.Join(
            FieldSeparator,
            layout.FreezeFirst ? "1" : "0",
            string.Join(NameSeparator, layout.Hidden.Select(Uri.EscapeDataString)),
            string.Join(NameSeparator, layout.Order.Select(Uri.EscapeDataString)));
    }

    /// <summary>解码；空串或段落数不对时回落默认布局，不抛给界面。</summary>
    public static ColumnLayoutSnapshot Decode(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return ColumnLayoutSnapshot.Empty;
        }

        var fields = text.Split(FieldSeparator);
        if (fields.Length != 3)
        {
            return ColumnLayoutSnapshot.Empty;
        }

        return new ColumnLayoutSnapshot(
            DecodeNames(fields[1]),
            DecodeNames(fields[2]),
            fields[0] == "1");
    }

    private static List<string> DecodeNames(string field) =>
        field.Length == 0
            ? []
            : field.Split(NameSeparator).Select(Uri.UnescapeDataString).ToList();
}
