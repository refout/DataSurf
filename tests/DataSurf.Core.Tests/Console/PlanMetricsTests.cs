using DataSurf.Core.Console;

namespace DataSurf.Core.Tests.Console;

/// <summary>计划代价占比分档与子树文本导出：自身成本要扣掉子节点成本，占比为 0 时回落低档。</summary>
public sealed class PlanMetricsTests
{
    private static PlanNode Node(string op, double? cost, params PlanNode[] children) =>
        new(op, null, null, null, cost, null, children);

    [Fact]
    public void SelfCostSubtractsChildrenCost()
    {
        var child = Node("Index Scan", 20);
        var root = Node("Seq Scan", 100, child);

        Assert.Equal(80, PlanMetrics.SelfCost(root));
        Assert.Equal(20, PlanMetrics.SelfCost(child));
    }

    [Fact]
    public void ShareClassifiesHighAndLowBands()
    {
        var heavy = Node("Seq Scan", 90);
        var light = Node("Index Scan", 10);
        var root = Node("Root", 100, heavy, light);

        Assert.Equal(CostBand.High, PlanMetrics.Band(heavy, root));
        Assert.Equal(CostBand.Low, PlanMetrics.Band(light, root));
    }

    [Fact]
    public void ZeroRootCostFallsBackToLowBand()
    {
        var node = Node("Scan", null);

        Assert.Equal(CostBand.Low, PlanMetrics.Band(node, node));
        Assert.Equal(0, PlanMetrics.Share(node, node));
    }

    [Fact]
    public void ToTextWalksSubtreeWithIndentation()
    {
        var child = Node("Index Scan", 20);
        var root = Node("Seq Scan", 100, child);

        var text = PlanMetrics.ToText(root);

        Assert.Contains("Seq Scan", text, StringComparison.Ordinal);
        Assert.Contains("  Index Scan", text, StringComparison.Ordinal);
        Assert.Contains("cost 100", text, StringComparison.Ordinal);
    }
}
