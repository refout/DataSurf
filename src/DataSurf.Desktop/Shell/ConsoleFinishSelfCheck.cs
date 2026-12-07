using DataSurf.Core.Console;
using DataSurf.Core.History;

namespace DataSurf.Desktop.Shell;

/// <summary>
/// CONSOLE-FINISH 无人值守自检：跨方言计划树节点数、对比三重标识对比度、历史清空与重跑、
/// 星号展开、代价图例、重构 diff 预览。证据行 <c>CONSOLEFIN plan_tree=… checked=N</c>。
/// </summary>
internal static class ConsoleFinishSelfCheck
{
    private const string PgSample = """
        [
          {
            "Plan": {
              "Node Type": "Seq Scan",
              "Relation Name": "users",
              "Plan Rows": 100,
              "Total Cost": 25.0,
              "Plans": [
                { "Node Type": "Index Scan", "Relation Name": "idx_users_id", "Plan Rows": 5 }
              ]
            }
          }
        ]
        """;

    private const string MysqlSample = """
        {
          "query_block": {
            "table": { "table_name": "users", "access_type": "ALL", "rows_examined_per_scan": 100 }
          }
        }
        """;

    private const string MssqlSample = """
        <ShowPlanXML><BatchSequence><Batch><Statements><StmtSimple><QueryPlan>
          <RelOp PhysicalOp="Index Scan" EstimateRows="12">
            <Object Table="[dbo].[users]" />
            <RelOp PhysicalOp="Index Seek" EstimateRows="2" />
          </RelOp>
        </QueryPlan></StmtSimple></Statements></Batch></BatchSequence></ShowPlanXML>
        """;

    /// <summary>自检入口：环境变量 <c>DS_UI_CONSOLEFIN=1</c> 触发。</summary>
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        // 四库计划树：PG / MySQL / SQLite / MSSQL 各解析一份样例，汇总节点数。
        var pg = PlanTreeParser.TryParseJson(PgSample, mysql: false);
        var mysql = PlanTreeParser.TryParseJson(MysqlSample, mysql: true);
        var sqlite = PlanTreeParser.ParseSqlite(new[]
        {
            new SqlitePlanRow(0, -1, "SEARCH users USING INDEX idx_users_id (id=?)"),
            new SqlitePlanRow(1, 0, "SCAN orders"),
        });
        var mssql = PlanTreeParser.ParseSqlServerXml(MssqlSample);
        var planTree = pg.NodeCount + mysql.NodeCount + sqlite.NodeCount + mssql.NodeCount;
        flags["plan_tree"] = planTree;

        window.LoadPlanSampleForTest("postgres", PgSample);
        flags["cost_legend"] = window.LegendVisibleForTest ? 1 : 0;

        var contrast = window.CompareMinContrastForTest;
        var contrastText = contrast.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

        // 历史清空：确认钩子直通 store.Clear()，清空后条数应为 0。
        var before = window.HistoryCountForTest;
        window.ClearHistoryForTest();
        flags["history_clear"] = window.HistoryCountForTest == 0 ? 1 : 0;
        if (before == 0 && window.HistoryCountForTest != 0)
        {
            flags["history_clear"] = 0;
        }

        // 一键重跑：新页签写入语句并执行，页签数应增加。
        var tabsBefore = window.DocumentTabCount;
        window.RerunHistoryEntryForTest(HistoryEntry.Success("自检", "postgres", "select 1", TimeSpan.Zero, 1));
        flags["rerun"] = window.DocumentTabCount > tabsBefore ? 1 : 0;

        // 星号展开：给列清单时展开成列；Core 侧缺清单降级保留星号已由单测覆盖。
        var expanded = SqlRefactor.ExpandStar("select * from users", new[] { "id", "name" });
        flags["star_expand"] = !expanded.Sql.Contains('*') ? 1 : 0;

        // 重构 diff 预览：别名补全能产出前后对照，可接受 / 拒绝。
        window.SetEditorTextForTest("select * from users where id = 1");
        var preview = window.RefactorPreviewForTest();
        flags["refactor_diff"] = preview.Contains("preview=1", StringComparison.Ordinal) ? 1 : 0;

        var checkedItems = flags.Values.Sum();
        Console.WriteLine("CONSOLEFIN plan_tree=" + planTree
                          + " compare_contrast=" + contrastText
                          + " history_clear=" + flags["history_clear"]
                          + " rerun=" + flags["rerun"]
                          + " star_expand=" + flags["star_expand"]
                          + " cost_legend=" + flags["cost_legend"]
                          + " refactor_diff=" + flags["refactor_diff"]
                          + " checked=" + checkedItems);
        await Task.CompletedTask;
    }
}
