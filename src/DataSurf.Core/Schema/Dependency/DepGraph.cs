using System.Text.RegularExpressions;
using DataSurf.Abstractions;

namespace DataSurf.Core.Schema.Dependency;

/// <summary>图上一个对象节点：限定名 + 类型。</summary>
public sealed record DepNode(string QualifiedName, string Kind);

/// <summary>一条有向依赖边：Source → Target，关系口径来自目录条目方向。</summary>
public sealed record DepEdge(string Source, string Target, string Relation);

/// <summary>对象引用图：节点与边集合，方向与口径全部保留，供界面展开。</summary>
public sealed record DepGraph(IReadOnlyList<DepNode> Nodes, IReadOnlyList<DepEdge> Edges)
{
    /// <summary>取某个节点的直接邻居（引用者与被引用合并）。</summary>
    public IReadOnlyList<DepNode> Neighbors(string qualifiedName)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var edge in Edges)
        {
            if (edge.Source.Equals(qualifiedName, StringComparison.OrdinalIgnoreCase))
            {
                names.Add(edge.Target);
            }
            else if (edge.Target.Equals(qualifiedName, StringComparison.OrdinalIgnoreCase))
            {
                names.Add(edge.Source);
            }
        }

        return Nodes.Where(node => names.Contains(node.QualifiedName, StringComparer.OrdinalIgnoreCase)).ToList();
    }
}

/// <summary>
/// 由目录条目建树：种子节点为根，「引用者」是引用种子的对象（边指向种子），
/// 「被引用」是种子引用的对象（边从种子指出）。
/// </summary>
public static class DepGraphBuilder
{
    /// <summary>用种子对象 + 双向目录条目构建引用图。</summary>
    public static DepGraph Build(DbObject seed, IEnumerable<DependencyEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(seed);

        var seedQualified = Qualified(seed.Schema, seed.Name);
        var nodes = new Dictionary<string, DepNode>(StringComparer.OrdinalIgnoreCase)
        {
            [seedQualified] = new DepNode(seedQualified, seed.Kind),
        };
        var edges = new List<DepEdge>();

        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.QualifiedName))
            {
                continue;
            }

            var target = entry.QualifiedName;
            nodes[target] = new DepNode(target, entry.Kind);

            if (entry.Direction.Equals("引用者", StringComparison.OrdinalIgnoreCase))
            {
                // 对方引用种子：对方 → 种子。
                edges.Add(new DepEdge(target, seedQualified, "引用者"));
            }
            else
            {
                // 种子引用对方：种子 → 对方。
                edges.Add(new DepEdge(seedQualified, target, "被引用"));
            }
        }

        return new DepGraph(nodes.Values.ToList(), edges.Distinct().ToList());
    }

    /// <summary>拼方言无关的限定名（schema.name），节点键统一用小写比较。</summary>
    internal static string Qualified(string schema, string name) =>
        string.IsNullOrEmpty(schema) ? name : schema + "." + name;
}

/// <summary>
/// SQLite 正文解析：目录不暴露依赖，从 <c>sqlite_master.sql</c> 定义文本里
/// 按已知对象名做词法匹配，识别视图 / 例程对表与视图的引用。只认已知名单内的词，不猜。
/// </summary>
public static class SqliteReferenceParser
{
    private static readonly Regex Token = new(
        """(?:"(?<q>[^"]+)")|(?<w>[A-Za-z_][A-Za-z0-9_]*)""",
        RegexOptions.Compiled);

    /// <summary>从定义文本里找出出现在 <paramref name="knownNames"/> 内的被引用对象名。</summary>
    public static IReadOnlyList<string> Extract(string sql, IReadOnlyCollection<string> knownNames)
    {
        ArgumentNullException.ThrowIfNull(sql);
        ArgumentNullException.ThrowIfNull(knownNames);

        var known = knownNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var found = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Match match in Token.Matches(sql))
        {
            var token = match.Groups["q"].Success ? match.Groups["q"].Value : match.Groups["w"].Value;
            if (known.Contains(token) && seen.Add(token))
            {
                found.Add(token);
            }
        }

        return found;
    }
}
