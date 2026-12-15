using DataSurf.Core.Console;

namespace DataSurf.ContractTests;

/// <summary>
/// MSSQL 计划树契约：嵌套在 Sort / Hash Match / Nested Loop 等包装元素下的 RelOp，
/// 必须挂到最近的父 RelOp 下，不能因为只取直接子级而丢掉 Table Scan。
/// 用例形状对齐真机采集的 SHOWPLAN_XML（Sort 包 Table Scan）。
/// </summary>
public sealed class SqlServerPlanNestedRelOpTests
{
    private const string NestedPlan = """
        <ShowPlanXML xmlns="http://schemas.microsoft.com/sqlserver/2004/07/showplan">
          <BatchSequence><Batch><Statements><StmtSimple><QueryPlan>
            <RelOp NodeId="0" PhysicalOp="Sort" LogicalOp="Sort" EstimateRows="3" EstimatedTotalCost="0.0146558">
              <OutputList />
              <Sort>
                <OrderBy><OrderByColumn Ascending="1" /></OrderBy>
                <RelOp NodeId="1" PhysicalOp="Table Scan" LogicalOp="Table Scan" EstimateRows="3" EstimatedTotalCost="0.0032864">
                  <OutputList />
                  <TableScan>
                    <Object Table="[ds_plan_probe]" />
                  </TableScan>
                </RelOp>
              </Sort>
            </RelOp>
          </QueryPlan></StmtSimple></Statements></Batch></BatchSequence>
        </ShowPlanXML>
        """;

    /// <summary>嵌套 RelOp 必须被解析到父 Sort 节点之下，复解析节点数与原始 RelOp 数一致。</summary>
    [Fact]
    public void NestedRelOpIsAttachedToParentRelOp()
    {
        var result = PlanTreeParser.Parse("sqlserver", NestedPlan);

        Assert.True(result.Parsed);
        Assert.Equal(2, result.NodeCount);
        Assert.Equal("Sort", result.Root!.Operation);

        var scan = Assert.Single(result.Root.Children);
        Assert.Equal("Table Scan", scan.Operation);
        Assert.Equal("[ds_plan_probe]", scan.Object);
        Assert.Empty(scan.Children);

        // 展平顺序保持父在前、子在后，操作链为 Sort → Table Scan。
        Assert.Equal(["Sort", "Table Scan"], result.Nodes.Select(static n => n.Operation).ToArray());
    }
}
