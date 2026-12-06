using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Tree;

/// <summary>层次视图节点：一条依赖边解析出的可导航对象。</summary>
internal sealed record HierarchyNode(
    string Direction,
    string Kind,
    string QualifiedName,
    string Container,
    string Name,
    string Detail);

/// <summary>
/// 层次树的纯逻辑装配：把 <see cref="DependencyEntry"/> 按上游（谁引用我）/下游（我引用谁）分组，
/// 解析限定名；不碰 UI，便于在 Ui.Tests 里构造树断言。依赖边本身全部来自
/// <see cref="SchemaDependencies"/> 的真实系统目录查询，这里不另写一套 SQL。
/// </summary>
internal static class HierarchyModel
{
    /// <summary>上游方向：哪些对象引用了当前对象（子类型 / 调用者）。</summary>
    public const string UpstreamDirection = "引用者";

    /// <summary>下游方向：当前对象引用了哪些对象（父类型 / 被调用者）。</summary>
    public const string DownstreamDirection = "被引用";

    /// <summary>上游节点：谁依赖我。</summary>
    public static IReadOnlyList<HierarchyNode> Upstream(IReadOnlyList<DependencyEntry> entries) =>
        entries
            .Where(static entry => entry.Direction == UpstreamDirection)
            .Select(FromEntry)
            .ToArray();

    /// <summary>下游节点：我依赖谁。</summary>
    public static IReadOnlyList<HierarchyNode> Downstream(IReadOnlyList<DependencyEntry> entries) =>
        entries
            .Where(static entry => entry.Direction == DownstreamDirection)
            .Select(FromEntry)
            .ToArray();

    /// <summary>把一条依赖条目解析成层次节点。</summary>
    public static HierarchyNode FromEntry(DependencyEntry entry)
    {
        var (container, name) = SplitQualified(entry.QualifiedName);
        return new HierarchyNode(entry.Direction, entry.Kind, entry.QualifiedName, container, name, entry.Detail);
    }

    /// <summary>把 "schema.name" 拆成容器与对象名；没有点号时容器回退给定值。</summary>
    public static (string Container, string Name) SplitQualified(string qualified, string fallbackContainer = "")
    {
        var text = (qualified ?? string.Empty).Trim();
        var dot = text.LastIndexOf('.');
        if (dot <= 0 || dot == text.Length - 1)
        {
            return (fallbackContainer, text);
        }

        return (text[..dot], text[(dot + 1)..]);
    }

    /// <summary>
    /// 表 / 视图（含外键引用的表）可以在数据页打开；例程、索引等只展示，不挂数据页跳转。
    /// </summary>
    public static bool OpensAsTable(string kind)
    {
        var value = kind ?? string.Empty;
        if (value.Equals("routine", StringComparison.OrdinalIgnoreCase)
            || value.Equals("index", StringComparison.OrdinalIgnoreCase)
            || value.Contains("procedure", StringComparison.OrdinalIgnoreCase)
            || value.Contains("function", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }
}
