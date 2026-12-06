namespace DataSurf.Core.Console;

/// <summary>
/// 跨方言归一后的计划节点：操作名、对象、估算/实际行数、代价与实际耗时。
/// 桌面侧计划树只认这一种模型，不直接耦合 PG JSON 或 MySQL JSON 的原始形状。
/// </summary>
public sealed record PlanNode(
    string Operation,
    string? Object,
    double? EstimatedRows,
    double? ActualRows,
    double? Cost,
    double? ActualTimeMs,
    IReadOnlyList<PlanNode> Children);

/// <summary>解析结果：解析失败时 <see cref="Root"/> 为 null，<see cref="Note"/> 写明原因与可点入口口径。</summary>
public sealed record PlanParseResult(
    bool Parsed,
    PlanNode? Root,
    IReadOnlyList<PlanNode> Nodes,
    string? Note)
{
    /// <summary>整棵树的节点总数（含根）。</summary>
    public int NodeCount => Nodes.Count;

    /// <summary>没有解析出节点的空结果。</summary>
    public static PlanParseResult Empty(string note) =>
        new(false, null, Array.Empty<PlanNode>(), note);

    /// <summary>从根节点展开成扁平清单，便于自检计数与热度排序。</summary>
    public static IReadOnlyList<PlanNode> Flatten(PlanNode root)
    {
        var list = new List<PlanNode>();
        Walk(root, list);
        return list;

        static void Walk(PlanNode node, List<PlanNode> accumulator)
        {
            accumulator.Add(node);
            foreach (var child in node.Children)
            {
                Walk(child, accumulator);
            }
        }
    }
}
