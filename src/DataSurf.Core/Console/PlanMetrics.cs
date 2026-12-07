namespace DataSurf.Core.Console;

/// <summary>计划节点代价分档：按自身代价占整棵树的比例归到高 / 中 / 低三档，供同色系着色。</summary>
public enum CostBand
{
    /// <summary>自身代价占比 ≥ 33%。</summary>
    High,

    /// <summary>自身代价占比 ≥ 12%。</summary>
    Mid,

    /// <summary>其余。</summary>
    Low,
}

/// <summary>计划代价占比与文本导出：桌面计划树与自检只认这套口径，不直接读原始 JSON。</summary>
public static class PlanMetrics
{
    /// <summary>节点自身代价 = 节点总成本减去子节点总成本之和，避免根节点永远最重。</summary>
    public static double SelfCost(PlanNode node)
    {
        var total = node.Cost ?? 0;
        foreach (var child in node.Children)
        {
            total -= child.Cost ?? 0;
        }

        return Math.Max(0, total);
    }

    /// <summary>自身代价占整棵计划总成本的比例；根成本为 0 或取不到代价时返回 0。</summary>
    public static double Share(PlanNode node, PlanNode root)
    {
        var rootCost = root.Cost ?? 0;
        if (rootCost <= 0)
        {
            return 0;
        }

        return Math.Min(1, SelfCost(node) / rootCost);
    }

    /// <summary>按自身代价占比分档。</summary>
    public static CostBand Band(PlanNode node, PlanNode root)
    {
        var share = Share(node, root);
        return share >= 0.33 ? CostBand.High : share >= 0.12 ? CostBand.Mid : CostBand.Low;
    }

    /// <summary>把整棵子树导出为缩进可读文本，供复制子树与“原始”页使用。</summary>
    public static string ToText(PlanNode root, int indent = 0)
    {
        var builder = new System.Text.StringBuilder();
        Dump(root, indent, builder);
        return builder.ToString().TrimEnd();

        static void Dump(PlanNode node, int level, System.Text.StringBuilder output)
        {
            var pad = new string(' ', level * 2);
            output.Append(pad).Append(node.Operation);
            if (!string.IsNullOrEmpty(node.Object))
            {
                output.Append(" · ").Append(node.Object);
            }

            var metrics = new List<string>();
            if (node.Cost is { } cost)
            {
                metrics.Add("cost " + cost.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            }

            if (node.EstimatedRows is { } rows)
            {
                metrics.Add("rows " + rows.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            }

            if (node.ActualRows is { } actual)
            {
                metrics.Add("actual " + actual.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            }

            if (node.ActualTimeMs is { } time)
            {
                metrics.Add(time.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " ms");
            }

            if (metrics.Count > 0)
            {
                output.Append("  [").Append(string.Join(" · ", metrics)).Append(']');
            }

            output.Append('\n');
            foreach (var child in node.Children)
            {
                Dump(child, level + 1, output);
            }
        }
    }
}
