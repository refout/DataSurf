namespace DataSurf.Core.Schema.Model;

/// <summary>
/// 对象标记色与列语言标记的键口径：桌面树、设置持久化、自检回读共用同一套键，
/// 避免三处各拼一段导致重启后对不上。纯字符串拼接，不接界面。
/// </summary>
public static class ObjectTagKeys
{
    /// <summary>对象（表/视图/例程等）的着色键：容器.对象；容器为空时只落对象名。</summary>
    public static string ColorObject(string container, string name) =>
        string.IsNullOrWhiteSpace(container) ? name : container + "/" + name;

    /// <summary>schema 节点的着色键：以 @ 前缀与对象键区分，避免和同名表撞键。</summary>
    public static string ColorSchema(string container) => "@" + container;

    /// <summary>列语言标记键：表.列。</summary>
    public static string LanguageColumn(string table, string column) =>
        table + "/" + column;

    /// <summary>
    /// 解析对象最终生效的颜色：对象自有标记优先；未标记时若开启 schema 传播，
    /// 继承所在 schema 的着色；都没有返回 null。
    /// </summary>
    public static string? ResolveColor(
        IReadOnlyDictionary<string, string> tags,
        string container,
        string name,
        bool propagateToSchema)
    {
        ArgumentNullException.ThrowIfNull(tags);
        if (tags.TryGetValue(ColorObject(container, name), out var own) && !string.IsNullOrWhiteSpace(own))
        {
            return own;
        }

        if (propagateToSchema
            && !string.IsNullOrWhiteSpace(container)
            && tags.TryGetValue(ColorSchema(container), out var inherited)
            && !string.IsNullOrWhiteSpace(inherited))
        {
            return inherited;
        }

        return null;
    }
}
