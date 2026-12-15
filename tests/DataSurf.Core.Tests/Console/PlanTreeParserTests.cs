using System.Globalization;
using DataSurf.Core.Console;

namespace DataSurf.Core.Tests.Console;

/// <summary>
/// 跨方言计划归一：PG/MySQL JSON、SQLite QP 行、MSSQL XML 都要落到同一棵 PlanNode 树；
/// 拿不到计划时必须返回显式原因，不允许空壳通过。
/// </summary>
public sealed class PlanTreeParserTests
{
    private const string PgPlan = """
        [
          {
            "Plan": {
              "Node Type": "Seq Scan",
              "Relation Name": "users",
              "Plan Rows": 100,
              "Total Cost": 25.0,
              "Actual Total Time": 1.234,
              "Actual Rows": 50,
              "Plans": [
                { "Node Type": "Index Scan", "Relation Name": "idx_users_id", "Plan Rows": 5 }
              ]
            }
          }
        ]
        """;

    private const string MysqlPlan = """
        {
          "query_block": {
            "select_id": 1,
            "cost_info": { "query_cost": "1.5" },
            "table": { "table_name": "users", "access_type": "ALL", "rows_examined_per_scan": 100 }
          }
        }
        """;

    private const string SqlServerPlan = """
        <ShowPlanXML><BatchSequence><Batch><Statements><StmtSimple><QueryPlan>
          <RelOp PhysicalOp="Index Scan" EstimateRows="12" EstimateTotalCost="3.4" ActualRows="10" ActualElapsedMS="2.1">
            <Object Table="[dbo].[users]" />
            <RelOp PhysicalOp="Index Seek" EstimateRows="2" />
          </RelOp>
        </QueryPlan></StmtSimple></Statements></Batch></BatchSequence></ShowPlanXML>
        """;

    private const string SqlServerNestedPlan = """
        <ShowPlanXML><BatchSequence><Batch><Statements><StmtSimple><QueryPlan>
          <RelOp NodeId="0" PhysicalOp="Sort" LogicalOp="Sort" EstimateRows="3" EstimatedTotalCost="0.0146">
            <Sort>
              <RelOp NodeId="1" PhysicalOp="Table Scan" LogicalOp="Table Scan" EstimateRows="3" EstimatedTotalCost="0.0032">
                <TableScan>
                  <Object Table="[ds_plan_probe]" />
                </TableScan>
              </RelOp>
            </Sort>
          </RelOp>
        </QueryPlan></StmtSimple></Statements></Batch></BatchSequence></ShowPlanXML>
        """;

    [Fact]
    public void ParsesPostgresJsonIntoTreeWithMetrics()
    {
        var result = PlanTreeParser.TryParseJson(PgPlan, mysql: false);

        Assert.True(result.Parsed);
        Assert.NotNull(result.Root);
        Assert.Equal(2, result.NodeCount);
        Assert.Equal("Seq Scan", result.Root!.Operation);
        Assert.Equal("users", result.Root.Object);
        Assert.Equal(100, result.Root.EstimatedRows);
        Assert.Equal(50, result.Root.ActualRows);
        Assert.Equal(25.0, result.Root.Cost);
        Assert.Equal(1.234, result.Root.ActualTimeMs);
        Assert.Single(result.Root.Children);
        Assert.Equal("Index Scan", result.Root.Children[0].Operation);
    }

    [Fact]
    public void ParsesMysqlJsonNestedTable()
    {
        var result = PlanTreeParser.TryParseJson(MysqlPlan, mysql: true);

        Assert.True(result.Parsed);
        Assert.Equal(2, result.NodeCount);
        Assert.Equal("Query Block", result.Root!.Operation);
        Assert.Equal(1.5, result.Root.Cost);
        var table = Assert.Single(result.Root.Children);
        Assert.Equal("ALL", table.Operation);
        Assert.Equal("users", table.Object);
        Assert.Equal(100, table.EstimatedRows);
    }

    [Fact]
    public void ParsesSqliteQpRowsIntoParentTree()
    {
        var rows = new[]
        {
            new SqlitePlanRow(0, -1, "SEARCH users USING INDEX idx_users_id (id=?)"),
            new SqlitePlanRow(1, 0, "SCAN orders"),
        };

        var result = PlanTreeParser.ParseSqlite(rows);

        Assert.True(result.Parsed);
        Assert.Equal(2, result.NodeCount);
        Assert.Equal("SEARCH", result.Root!.Operation);
        Assert.Equal("users", result.Root.Object);
        Assert.Equal("SCAN", result.Root.Children[0].Operation);
        Assert.Equal("orders", result.Root.Children[0].Object);
    }

    [Fact]
    public void ParsesSqlServerXmlRelOpTree()
    {
        var result = PlanTreeParser.ParseSqlServerXml(SqlServerPlan);

        Assert.True(result.Parsed);
        Assert.Equal(2, result.NodeCount);
        Assert.Equal("Index Scan", result.Root!.Operation);
        Assert.Equal("[dbo].[users]", result.Root.Object);
        Assert.Equal(12, result.Root.EstimatedRows);
        Assert.Equal(10, result.Root.ActualRows);
        Assert.Equal(3.4, result.Root.Cost);
        Assert.Equal(2.1, result.Root.ActualTimeMs);
        Assert.Equal("Index Seek", result.Root.Children[0].Operation);
    }

    [Fact]
    public void ParsesSqlServerNestedRelOpUnderWrapperElement()
    {
        var result = PlanTreeParser.ParseSqlServerXml(SqlServerNestedPlan);

        Assert.True(result.Parsed);
        Assert.Equal(2, result.NodeCount);
        Assert.Equal("Sort", result.Root!.Operation);
        var scan = Assert.Single(result.Root.Children);
        Assert.Equal("Table Scan", scan.Operation);
        Assert.Equal("[ds_plan_probe]", scan.Object);
    }

    [Fact]
    public void SqlServerWithoutXmlReturnsExplicitDriverLimitNote()
    {
        var result = PlanTreeParser.Parse("sqlserver", string.Empty);

        Assert.False(result.Parsed);
        Assert.NotNull(result.Note);
        Assert.Contains("驱动", result.Note, StringComparison.Ordinal);
    }

    [Fact]
    public void UnknownProviderReturnsExplicitNote()
    {
        var result = PlanTreeParser.Parse("redis", "whatever");

        Assert.False(result.Parsed);
        Assert.NotNull(result.Note);
    }

    [Fact]
    public void ParsesRealPostgresPlanFromProbeDatabase()
    {
        const string pgReal = """
            [
              {
                "Plan": {
                  "Node Type": "Index Scan",
                  "Index Name": "demo_customer_pkey",
                  "Relation Name": "demo_customer",
                  "Total Cost": 8.17,
                  "Plan Rows": 1
                }
              }
            ]
            """;

        var result = PlanTreeParser.TryParseJson(pgReal, mysql: false);

        Assert.True(result.Parsed);
        Assert.Equal(1, result.NodeCount);
        Assert.Equal("Index Scan", result.Root!.Operation);
        Assert.Equal("demo_customer", result.Root.Object);
        Assert.Equal(1, result.Root.EstimatedRows);
        Assert.Equal(8.17, result.Root.Cost);
    }

    [Fact]
    public void ParsesRealMySqlPlanFromProbeDatabase()
    {
        const string mysqlReal = """
            {
              "query_block": {
                "select_id": 1,
                "cost_info": { "query_cost": "1.00" },
                "table": {
                  "table_name": "demo_orders",
                  "access_type": "const",
                  "rows_examined_per_scan": 1
                }
              }
            }
            """;

        var result = PlanTreeParser.TryParseJson(mysqlReal, mysql: true);

        Assert.True(result.Parsed);
        Assert.Equal(2, result.NodeCount);
        var table = Assert.Single(result.Root!.Children);
        Assert.Equal("const", table.Operation);
        Assert.Equal("demo_orders", table.Object);
        Assert.Equal(1, table.EstimatedRows);
        Assert.Equal("1.00", result.Root.Cost?.ToString("0.00", CultureInfo.InvariantCulture));
    }

    [Fact]
    public void ParsesRealSqlServerShowplanAllRowsFromProbeDatabase()
    {
        var rows = new[]
        {
            new ShowplanRow(1, 0, null, null, "1", 1, 0.0032831),
            new ShowplanRow(
                2,
                1,
                "Clustered Index Seek",
                "Clustered Index Seek",
                "OBJECT:([datasurf_probe].[dbo].[demo_orders].[PK__demo_ord__3213E83FAEF7DD7C]), SEEK:([dbo].[demo_orders].[id]=@1) ORDERED FORWARD",
                1,
                0.0032831),
        };

        var result = PlanTreeParser.ParseSqlServerShowplanRows(rows);

        Assert.True(result.Parsed);
        Assert.Equal(2, result.NodeCount);
        var seek = Assert.Single(result.Root!.Children);
        Assert.Equal("Clustered Index Seek", seek.Operation);
        Assert.Contains("demo_orders", seek.Object, StringComparison.Ordinal);
    }

    [Fact]
    public void MalformedJsonReturnsParseErrorNote()
    {
        var result = PlanTreeParser.TryParseJson("{ not json", mysql: false);

        Assert.False(result.Parsed);
        Assert.NotNull(result.Note);
    }

    [Fact]
    public void ParsesProbePgJsonFixtureIntoTree()
    {
        var text = LoadFixture("pg-json.txt");

        var result = PlanTreeParser.Parse("postgres", text);

        Assert.True(result.Parsed);
        Assert.Equal(5, result.NodeCount);
        Assert.Equal("Sort", result.Root!.Operation);
        Assert.Equal(72, result.Root.EstimatedRows);
        Assert.Equal(25.35, result.Root.Cost);
        var scan = result.Nodes.FirstOrDefault(node => node.Operation == "Seq Scan");
        Assert.NotNull(scan);
        Assert.Equal("demo_customer", scan!.Object);
    }

    [Fact]
    public void ParsesProbePgTextTreeFixtureWithCostAndRows()
    {
        var text = LoadFixture("pg-text.txt");

        var result = PlanTreeParser.Parse("postgres", text);

        Assert.True(result.Parsed);
        Assert.Equal(5, result.NodeCount);
        Assert.Equal("Sort", result.Root!.Operation);
        Assert.Equal(72, result.Root.EstimatedRows);
        Assert.Equal(25.35, result.Root.Cost);
        var join = Assert.Single(result.Root.Children);
        Assert.Equal("Hash Join", join.Operation);
        Assert.Equal(22.95, join.Cost);
        var scan = result.Nodes.FirstOrDefault(node => node.Object == "demo_order");
        Assert.NotNull(scan);
        Assert.Equal(72, scan!.EstimatedRows);
    }

    [Fact]
    public void ParsesProbeMysqlJsonFixtureWithOrderingOperation()
    {
        var text = LoadFixture("mysql-json.txt");

        var result = PlanTreeParser.Parse("mysql", text);

        Assert.True(result.Parsed);
        Assert.Equal(6, result.NodeCount);
        Assert.Equal("Query Block", result.Root!.Operation);
        Assert.Equal(2.45, result.Root.Cost);
        var sort = Assert.Single(result.Root.Children);
        Assert.Equal("Sort", sort.Operation);
        Assert.Equal(2, sort.Children.Count);
    }

    [Fact]
    public void ParsesProbeMysqlTreeFixtureByIndentation()
    {
        var text = LoadFixture("mysql-tree.txt");

        var result = PlanTreeParser.Parse("mysql", text);

        Assert.True(result.Parsed);
        Assert.Equal(5, result.NodeCount);
        Assert.Equal("Nested loop inner join", result.Root!.Operation);
        Assert.Equal(4, result.Root.EstimatedRows);
        Assert.Equal(1.38, result.Root.Cost);
        Assert.Equal(2, result.Root.Children.Count);
        Assert.Equal("Sort", result.Root.Children[0].Operation);
        Assert.Equal("o.amount", result.Root.Children[0].Object);
        var lookup = result.Root.Children[1];
        Assert.Equal("Single-row index lookup", lookup.Operation);
        Assert.Equal("c", lookup.Object);
        Assert.Equal(1, lookup.EstimatedRows);
    }

    [Fact]
    public void ParsesProbeMysqlTraditionalFixtureRows()
    {
        var text = LoadFixture("mysql-traditional.txt");

        var result = PlanTreeParser.Parse("mysql", text);

        Assert.True(result.Parsed);
        Assert.Equal(3, result.NodeCount);
        Assert.Equal("Select", result.Root!.Operation);
        Assert.Equal(2, result.Root.Children.Count);
        Assert.Equal("ALL", result.Root.Children[0].Operation);
        Assert.Equal("o", result.Root.Children[0].Object);
        Assert.Equal(4, result.Root.Children[0].EstimatedRows);
        Assert.Equal("eq_ref", result.Root.Children[1].Operation);
        Assert.Equal("c", result.Root.Children[1].Object);
        Assert.Equal(1, result.Root.Children[1].EstimatedRows);
    }

    private static string LoadFixture(string fileName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        var path = Path.Combine(
            dir!.FullName,
            "tests",
            "DataSurf.Core.Tests",
            "Console",
            "PlanSamples",
            fileName);
        return File.ReadAllText(path);
    }
}
