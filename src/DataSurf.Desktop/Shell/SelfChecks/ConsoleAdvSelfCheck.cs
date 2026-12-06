using DataSurf.Core.Console;

namespace DataSurf.Desktop.Shell.SelfChecks;

/// <summary>
/// CONSOLE-ADV 无人值守自检：离线跑通四库计划样例解析、参数识别与重构往返，
/// 连上会话后回读历史 / 事务接缝。证据行 <c>CONSOLEADV plan_pg=… checked=N</c>。
/// </summary>
internal static class ConsoleAdvSelfCheck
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
            "select_id": 1,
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

    /// <summary>自检入口：环境变量 <c>DS_UI_CONSOLEADV=1</c> 触发。</summary>
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        var pg = PlanTreeParser.TryParseJson(PgSample, mysql: false);
        flags["plan_pg"] = pg.Parsed ? pg.NodeCount : 0;

        var mysql = PlanTreeParser.TryParseJson(MysqlSample, mysql: true);
        flags["plan_mysql"] = mysql.Parsed ? mysql.NodeCount : 0;

        var sqlite = PlanTreeParser.ParseSqlite(new[]
        {
            new SqlitePlanRow(0, -1, "SEARCH users USING INDEX idx_users_id (id=?)"),
            new SqlitePlanRow(1, 0, "SCAN orders"),
        });
        flags["plan_sqlite"] = sqlite.Parsed ? sqlite.NodeCount : 0;

        var mssql = PlanTreeParser.ParseSqlServerXml(MssqlSample);
        flags["plan_mssql"] = mssql.Parsed ? mssql.NodeCount : 0;

        window.SetEditorTextForTest("select * from users where id = :id and name = @name");
        var parameterSummary = window.ParameterKeysForTest();
        flags["params"] = ExtractCount(parameterSummary);

        window.SetEditorTextForTest("select * from users where id = 1");
        flags["refactor_alias"] = window.RefactorIntroduceAliasForTest().Contains("refactor=1", StringComparison.Ordinal) ? 1 : 0;

        window.SetEditorTextForTest("select * from (select id, name from users) x where x.id > 1");
        flags["refactor_cte"] = window.RefactorLiftCteForTest().Contains("refactor=1", StringComparison.Ordinal) ? 1 : 0;

        window.SetEditorTextForTest("select * from users");
        var expand = window.RefactorExpandStarForTest();
        flags["expand_star"] = expand.Contains("refactor=1", StringComparison.Ordinal) ? 1 : 0;

        flags["history"] = window.HistoryCountForTest;
        flags["tx_state"] = window.StatusForTest.Contains("事务", StringComparison.Ordinal) ? 1 : 0;

        var checkedItems = flags.Values.Sum();
        Console.WriteLine("CONSOLEADV " + Format(flags) + " checked=" + checkedItems);
        await Task.CompletedTask;
    }

    private static int ExtractCount(string summary)
    {
        var marker = "params=";
        var index = summary.IndexOf(marker, StringComparison.Ordinal);
        if (index < 0)
        {
            return 0;
        }

        var end = summary.IndexOf(' ', index + marker.Length);
        var text = end < 0 ? summary[(index + marker.Length)..] : summary[(index + marker.Length)..end];
        return int.TryParse(text, out var count) ? count : 0;
    }

    private static string Format(IReadOnlyDictionary<string, int> flags) =>
        string.Join(" ", flags.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
            .Select(static pair => pair.Key + "=" + pair.Value));
}
