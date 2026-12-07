using DataSurf.Desktop.Schema.Tree;
using DataSurf.Core.Schema.Dependency;

namespace DataSurf.Ui.Tests;

public class HierarchyModelTests
{
    private static readonly DependencyEntry[] Entries =
    [
        new("引用者", "table", "public.demo_customer", "外键"),
        new("引用者", "view", "report.v_sales", "依赖当前视图"),
        new("被引用", "table", "public.orders", ""),
        new("被引用", "routine", "public.tax_calc", "被当前例程调用"),
    ];

    [Fact]
    public void Upstream_KeepsOnlyReferencingEntries()
    {
        var upstream = HierarchyModel.Upstream(Entries);

        Assert.Equal(2, upstream.Count);
        Assert.All(upstream, node => Assert.Equal(HierarchyModel.UpstreamDirection, node.Direction));
        Assert.Equal("public.demo_customer", upstream[0].QualifiedName);
    }

    [Fact]
    public void Downstream_KeepsOnlyReferencedEntries()
    {
        var downstream = HierarchyModel.Downstream(Entries);

        Assert.Equal(2, downstream.Count);
        Assert.All(downstream, node => Assert.Equal(HierarchyModel.DownstreamDirection, node.Direction));
        Assert.Equal("public.orders", downstream[0].QualifiedName);
    }

    [Fact]
    public void SplitQualified_ParsesLastDot()
    {
        var (container, name) = HierarchyModel.SplitQualified("report.v_sales");

        Assert.Equal("report", container);
        Assert.Equal("v_sales", name);
    }

    [Fact]
    public void SplitQualified_NoDot_FallsBackToContainer()
    {
        var (container, name) = HierarchyModel.SplitQualified("orders", "public");

        Assert.Equal("public", container);
        Assert.Equal("orders", name);
    }

    [Theory]
    [InlineData("table", true)]
    [InlineData("view", true)]
    [InlineData("外键", true)]
    [InlineData("routine", false)]
    [InlineData("procedure", false)]
    [InlineData("function", false)]
    [InlineData("index", false)]
    public void OpensAsTable_OnlyDataObjectsOpenInDataPage(string kind, bool expected)
    {
        Assert.Equal(expected, HierarchyModel.OpensAsTable(kind));
    }
}
