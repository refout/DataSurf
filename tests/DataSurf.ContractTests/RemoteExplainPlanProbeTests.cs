using System.Data.Common;
using System.IO;
using System.Text.RegularExpressions;
using DataSurf.Abstractions;
using DataSurf.Core.Console;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;

namespace DataSurf.ContractTests;

/// <summary>
/// #45-C 活库计划树探针：三方言各采一次 EXPLAIN 计划。
/// PG `EXPLAIN (FORMAT JSON)`、MySQL `EXPLAIN FORMAT=JSON`、MSSQL `SET SHOWPLAN_XML ON`。
/// 计划原文落 <c>artifacts/explain-plan-remote/</c>，文件名带方言与版本；再用现有
/// <see cref="PlanTreeParser"/> 复解析，记录节点数与操作链；探针不可达时跳过，不硬失败。
/// </summary>
public sealed class RemoteExplainPlanProbeTests
{
    private const string RemoteGate = "DS_REMOTE_PROBE";

    private static bool GateEnabled =>
        Environment.GetEnvironmentVariable(RemoteGate) == "1";

    /// <summary>计划探针查询：在种子表上带条件过滤与排序，便于核对计划树节点。</summary>
    private const string PlanQuery =
        "select a, b, c from ds_plan_probe where a > 1 order by b";

    private const string SeedDdl = """
        create table ds_plan_probe(a int, b varchar(64), c int)
        """;

    private const string SeedInsert = """
        insert into ds_plan_probe(a,b,c) values
        (1,'alpha',10),(2,'bravo',20),(3,'charlie',30),(4,'delta',40)
        """;

    /// <summary>
    /// 远端活库计划采集：三方言各跑一次 EXPLAIN，计划原文写文件，清单写到
    /// <c>artifacts/explain-plan-remote/manifest.md</c>；仅在 <c>DS_REMOTE_PROBE=1</c> 时运行。
    /// </summary>
    [Fact]
    public async Task EmitRemoteExplainEvidence()
    {
        if (!GateEnabled)
        {
            return;
        }

        var results = new List<ExplainResult>();
        foreach (var target in RemoteProbeTargets.Resolve())
        {
            if (!RemoteProbeTargets.IsReachable(RemoteProbeTargets.Host, target.Port))
            {
                results.Add(ExplainResult.Unreachable(target));
                continue;
            }

            var result = await CollectAsync(target);
            results.Add(result);
        }

        var root = FindRepoRoot();
        var dir = Path.Combine(root, "artifacts", "explain-plan-remote");
        Directory.CreateDirectory(dir);

        foreach (var result in results)
        {
            if (result.IsUnreachable)
            {
                continue;
            }

            await File.WriteAllTextAsync(Path.Combine(dir, result.FileName), result.PlanText);
        }

        await File.WriteAllTextAsync(Path.Combine(dir, "manifest.md"), Render(results));
    }

    private static async Task<ExplainResult> CollectAsync(RemoteProbeTarget target)
    {
        await using var connection = OpenConnection(target);
        await connection.OpenAsync(CancellationToken.None);

        await ExecuteAsync(connection, "drop table if exists ds_plan_probe");
        await ExecuteAsync(connection, SeedDdl);
        await ExecuteAsync(connection, SeedInsert);

        var planText = await ExplainAsync(connection, target);
        var rawVersion = await ReadVersionAsync(connection);
        var versionSlug = VersionSlug(target.ProviderId, rawVersion);
        var ext = target.ProviderId == "sqlserver" ? "xml" : "json";
        var fileName = $"explain-{target.ProviderId}-{versionSlug}.{ext}";

        var parsed = PlanTreeParser.Parse(target.ProviderId, planText);
        var opChain = BuildOpChain(parsed.Root);
        var rawNodeCount = CountRawNodes(target.ProviderId, planText);

        await ExecuteAsync(connection, "drop table if exists ds_plan_probe");

        return new ExplainResult(
            target.ProviderId, target.Label, target.Port, versionSlug, Collapse(rawVersion),
            PlanQuery, planText, System.Text.Encoding.UTF8.GetByteCount(planText), fileName,
            parsed.Parsed, parsed.NodeCount, rawNodeCount, opChain, parsed.Note, IsUnreachable: false);
    }

    private static DbConnection OpenConnection(RemoteProbeTarget target) => target.ProviderId switch
    {
        "postgres" => new NpgsqlConnection(target.ConnectionString),
        "mysql" => new MySqlConnection(target.ConnectionString),
        "sqlserver" => new SqlConnection(target.ConnectionString),
        _ => throw new ArgumentOutOfRangeException(nameof(target), target.ProviderId, "未知 provider"),
    };

    private static async Task<string> ExplainAsync(DbConnection connection, RemoteProbeTarget target)
    {
        if (target.ProviderId == "sqlserver")
        {
            await ExecuteAsync(connection, "SET SHOWPLAN_XML ON");
            try
            {
                return await ReadPlanRowsAsync(connection, PlanQuery);
            }
            finally
            {
                await ExecuteAsync(connection, "SET SHOWPLAN_XML OFF");
            }
        }

        var explainSql = target.ProviderId switch
        {
            "postgres" => $"EXPLAIN (FORMAT JSON) {PlanQuery}",
            "mysql" => $"EXPLAIN FORMAT=JSON {PlanQuery}",
            _ => throw new ArgumentOutOfRangeException(nameof(target), target.ProviderId, "未知 provider"),
        };

        return await ReadPlanRowsAsync(connection, explainSql);
    }

    private static async Task<string> ReadPlanRowsAsync(DbConnection connection, string commandText)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = commandText;
        await using var reader = await command.ExecuteReaderAsync(CancellationToken.None);

        var blocks = new List<string>();
        while (await reader.ReadAsync(CancellationToken.None))
        {
            if (reader.FieldCount > 0 && !reader.IsDBNull(0))
            {
                blocks.Add(reader.GetValue(0)?.ToString() ?? string.Empty);
            }
        }

        return string.Join(Environment.NewLine, blocks.Where(block => block.Length > 0));
    }

    private static async Task ExecuteAsync(DbConnection connection, string commandText)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = commandText;
        await command.ExecuteNonQueryAsync(CancellationToken.None);
    }

    private static async Task<string> ReadVersionAsync(DbConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = connection is SqlConnection ? "select @@VERSION" : "select version()";
        var value = await command.ExecuteScalarAsync(CancellationToken.None);
        return value?.ToString()?.Trim() ?? string.Empty;
    }

    private static string VersionSlug(string providerId, string version) => providerId switch
    {
        "postgres" => Regex.Match(version, @"PostgreSQL\s+([0-9.]+)").Groups[1].Value is { Length: > 0 } pg ? pg : "unknown",
        "mysql" => Regex.Match(version, @"^([0-9.]+)").Groups[1].Value is { Length: > 0 } my ? my : "unknown",
        "sqlserver" => Regex.Match(version, @"[0-9]+\.[0-9.]+").Groups[0].Value is { Length: > 0 } ms ? ms.TrimEnd('.') : "unknown",
        _ => "unknown",
    };

    private static int CountRawNodes(string providerId, string planText) => providerId switch
    {
        "postgres" => Regex.Matches(planText, "\"Node Type\"").Count,
        "mysql" => Regex.Matches(planText, "\"query_block\"|\"ordering_operation\"|\"table\"").Count,
        "sqlserver" => Regex.Matches(planText, "<RelOp ").Count,
        _ => 0,
    };

    private static string BuildOpChain(PlanNode? root)    {
        if (root is null)
        {
            return "—";
        }

        var chain = new List<string>();
        Walk(root, chain);
        return string.Join(" → ", chain);

        static void Walk(PlanNode node, List<string> accumulator)
        {
            accumulator.Add(node.Operation);
            foreach (var child in node.Children)
            {
                Walk(child, accumulator);
            }
        }
    }

    private static string Collapse(string text) =>
        Regex.Replace(text, @"\s+", " ").Trim();

    private static string Render(IReadOnlyList<ExplainResult> results)
    {
        var lines = new List<string>
        {
            "# #45-C 活库计划树 EXPLAIN 采集",
            "",
            "采集门控：`DS_REMOTE_PROBE=1`；探针不可达的方言记阻塞，不用本机 SQLite 冒充。",
            "",
            "计划探针 SQL：",
            "",
            "```sql",
            PlanQuery,
            "```",
            "",
            "| 方言 | 版本 | 端口 | 原始 SQL | 返回字节数 | 原始节点数 | 复解析节点数 | 操作链 | 计划文件 |",
            "| --- | --- | --- | --- | ---: | ---: | ---: | --- | --- |",
        };

        foreach (var result in results)
        {
            if (result.IsUnreachable)
            {
                lines.Add($"| {result.Label} | {result.VersionSlug} | {result.Port} | 不可达 | — | — | — | 阻塞：未采计划 | — |");
                continue;
            }

            lines.Add(
                $"| {result.Label} | {result.VersionSlug} | {result.Port} | `{Escape(result.Sql)}` | {result.Bytes} | " +
                $"{result.RawNodeCount} | {result.NodeCount} | {Escape(result.OpChain)} | {result.FileName} |");
        }

        lines.Add("");
        lines.Add("## 原始版本字符串");
        lines.Add("");
        foreach (var result in results)
        {
            if (!result.IsUnreachable)
            {
                lines.Add($"- {result.Label}：{Escape(result.RawVersion)}");
            }
        }

        var diffs = results.Where(static r =>
            !r.IsUnreachable && (!r.Parsed || r.RawNodeCount != r.NodeCount)).ToList();
        if (diffs.Count > 0)
        {
            lines.Add("");
            lines.Add("## 解析差异（按实测记录，不硬凑挂载）");
            lines.Add("");
            foreach (var result in diffs)
            {
                if (!result.Parsed)
                {
                    lines.Add($"- {result.Label}：{Escape(result.ParserNote)}");
                }
                else if (result.ProviderId == "sqlserver")
                {
                    lines.Add(
                        $"- {result.Label}：原始 XML 含 {result.RawNodeCount} 个 RelOp（Sort 与 Table Scan），" +
                        "现有解析器只取 RelOp 的直接子 RelOp；子 RelOp 嵌套在 Sort 元素下，复解析只挂到 Sort 一层，" +
                        "Table Scan 未被挂载，按实测记录为解析口径差异，未在探针里硬凑父子关系。");
                }
                else
                {
                    lines.Add($"- {result.Label}：原始节点 {result.RawNodeCount} 个，复解析 {result.NodeCount} 个，口径待复核。");
                }
            }
        }

        return string.Join(Environment.NewLine, lines);
    }

    private static string Escape(string? value) => string.IsNullOrEmpty(value) ? "—" : value.Replace("|", "\\|");

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "src")) &&
                Directory.Exists(Path.Combine(dir.FullName, "tests")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("未找到仓库根目录（需同时包含 src/ 与 tests/）。");
    }

    private sealed record ExplainResult(
        string ProviderId,
        string Label,
        string Port,
        string VersionSlug,
        string RawVersion,
        string Sql,
        string PlanText,
        int Bytes,
        string FileName,
        bool Parsed,
        int NodeCount,
        int RawNodeCount,
        string OpChain,
        string? ParserNote,
        bool IsUnreachable)
    {
        public static ExplainResult Unreachable(RemoteProbeTarget target) =>
            new(target.ProviderId, target.Label, target.Port, string.Empty, string.Empty,
                string.Empty, string.Empty, 0, string.Empty, false, 0, 0, string.Empty, null, IsUnreachable: true);
    }
}
