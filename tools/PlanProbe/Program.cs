using System.Globalization;
using System.Text;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Console;
using DataSurf.Providers.MySql;
using DataSurf.Providers.Postgres;
using DataSurf.Providers.Sqlite;
using DataSurf.Providers.SqlServer;

namespace PlanProbe;

/// <summary>
/// 纯命令行计划探针（不引 Avalonia）：打开真实会话，按 DS_FORMAT 抓一条 JOIN 查询的执行计划原文，
/// 落盘成 fixture 并交给 <see cref="PlanTreeParser"/> 回读节点数 / 根节点 / 代价 / 行数。
/// 仅用于 CONSOLE-FINISH 批次补计划解析证据，不参与桌面运行时。
/// </summary>
internal static class Program
{
    private static async Task Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        var provider = Env("DS_PROVIDER", "postgres")!;
        var connectionString = Env("DS_CONN") ?? throw new InvalidOperationException("DS_CONN 未设置");
        var query = Env("DS_QUERY") ?? "select 1";
        var format = Env("DS_FORMAT", "json")!;
        var fixture = Environment.GetEnvironmentVariable("DS_FIXTURE");

        var factories = new IProviderFactory[]
        {
            new PostgresProviderFactory(),
            new MySqlProviderFactory(),
            new SqlServerProviderFactory(),
            new SqliteProviderFactory(),
        };

        await using var host = new SessionHost(factories);
        await using var session = await host.OpenAsync(
            new ConnectionProfile(provider, "plan-probe", connectionString), CancellationToken.None);

        if (Env("DS_SEED", "0") == "1")
        {
            await SeedAsync(session);
        }

        QueryResult plan;
        if (provider.Contains("sqlserver", StringComparison.OrdinalIgnoreCase)
            || provider.Contains("sqlite", StringComparison.OrdinalIgnoreCase))
        {
            plan = await session.ExplainPlanRawAsync(query, CancellationToken.None);
        }
        else
        {
            var explainSql = BuildExplain(provider, format, query);
            Console.Error.WriteLine("EXPLAIN_SQL=" + explainSql);
            plan = await session.ExecuteAsync(explainSql, CancellationToken.None);
        }

        var raw = RawText(plan);
        Console.WriteLine("=== RAW BEGIN ===");
        Console.WriteLine(raw);
        Console.WriteLine("=== RAW END ===");

        if (!string.IsNullOrWhiteSpace(fixture))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(fixture)!);
            await File.WriteAllTextAsync(fixture, raw, Encoding.UTF8);
            Console.WriteLine("FIXTURE=" + fixture);
        }

        var parsed = ParsePlan(provider, plan, raw);
        Console.WriteLine("PARSED=" + (parsed.Parsed ? 1 : 0)
                          + " NODES=" + parsed.NodeCount
                          + " NOTE=" + (parsed.Note ?? string.Empty));
        if (parsed.Root is { } root)
        {
            Console.WriteLine("ROOT=" + root.Operation + " OBJECT=" + root.Object
                            + " COST=" + Fmt(root.Cost) + " ROWS=" + Fmt(root.EstimatedRows));
            foreach (var child in root.Children)
            {
                Console.WriteLine("  CHILD=" + child.Operation + " OBJECT=" + child.Object
                                + " COST=" + Fmt(child.Cost) + " ROWS=" + Fmt(child.EstimatedRows));
            }
        }
    }

    private static async Task SeedAsync(IDbSession session)
    {
        await session.ExecuteAsync("drop table if exists ds_fin_order", CancellationToken.None);
        await session.ExecuteAsync("drop table if exists ds_fin_cust", CancellationToken.None);
        await session.ExecuteAsync(
            "create table ds_fin_cust(cid bigint primary key, cname varchar(50), active varchar(10))", CancellationToken.None);
        await session.ExecuteAsync(
            "create table ds_fin_order(oid bigint primary key, cid bigint, amount decimal(10,2), note varchar(50))", CancellationToken.None);
        await session.ExecuteAsync(
            "insert into ds_fin_cust values (1,'alpha','true'),(2,'beta','true'),(3,'gamma','false')", CancellationToken.None);
        await session.ExecuteAsync(
            "insert into ds_fin_order values (11,1,10.5,'n1'),(12,1,20.0,'n2'),(13,2,5.5,'n3'),(14,3,15.0,'n4')", CancellationToken.None);
    }

    private static string BuildExplain(string provider, string format, string query)
    {
        var body = query.Trim().TrimEnd(';');
        return provider switch
        {
            "postgres" => format.ToLowerInvariant() switch
            {
                "text" => "explain (format text) " + body,
                _ => "explain (format json, verbose false) " + body,
            },
            "mysql" => format.ToLowerInvariant() switch
            {
                "tree" => "explain format=tree " + body,
                "traditional" => "explain " + body,
                _ => "explain format=json " + body,
            },
            "sqlite" => "explain query plan " + body,
            _ => "explain " + body,
        };
    }

    private static IReadOnlyList<SqlitePlanRow>? SqliteRows(string provider, QueryResult plan)
    {
        if (!provider.Contains("sqlite", StringComparison.OrdinalIgnoreCase)
            || plan.Rows.Count == 0 || plan.Rows[0].Length < 4)
        {
            return null;
        }

        return plan.Rows.Select(row => new SqlitePlanRow(
            Convert.ToInt32(row[0], CultureInfo.InvariantCulture),
            Convert.ToInt32(row[1], CultureInfo.InvariantCulture),
            // QP 列为 id / parent / notused / detail，对象与动作在第 4 列。
            row[3]?.ToString() ?? string.Empty)).ToArray();
    }

    private static PlanParseResult ParsePlan(string provider, QueryResult plan, string raw)
    {
        if (provider.Contains("sqlite", StringComparison.OrdinalIgnoreCase))
        {
            var rows = SqliteRows(provider, plan);
            return rows is null ? PlanParseResult.Empty("SQLite 计划缺少 QP 行") : PlanTreeParser.ParseSqlite(rows);
        }

        if (provider.Contains("sqlserver", StringComparison.OrdinalIgnoreCase))
        {
            var xml = PlanTreeParser.ParseSqlServerXml(raw);
            if (xml.Parsed)
            {
                return xml;
            }

            var showplan = plan.Rows
                .Select(row => ToShowplanRow(row, plan.Columns))
                .Where(static row => row is not null)
                .ToArray();
            return showplan.Length == 0
                ? xml
                : PlanTreeParser.ParseSqlServerShowplanRows(showplan!);
        }

        return PlanTreeParser.Parse(provider, raw);
    }

    private static ShowplanRow? ToShowplanRow(object?[] row, IReadOnlyList<ColumnInfo> columns)
    {
        var nodeIdx = ColumnIndex(columns, "NodeId");
        if (nodeIdx < 0)
        {
            return null;
        }

        int ParentIndex() => ColumnIndex(columns, "Parent");
        string? TextAt(string name)
        {
            var idx = ColumnIndex(columns, name);
            return idx < 0 || row[idx] is null ? null : row[idx]?.ToString();
        }

        double? NumberAt(string name)
        {
            var idx = ColumnIndex(columns, name);
            if (idx < 0 || row[idx] is null)
            {
                return null;
            }

            return Convert.ToDouble(row[idx], CultureInfo.InvariantCulture);
        }

        var parentIdx = ParentIndex();
        return new ShowplanRow(
            Convert.ToInt32(row[nodeIdx], CultureInfo.InvariantCulture),
            parentIdx < 0 ? -1 : Convert.ToInt32(row[parentIdx], CultureInfo.InvariantCulture),
            TextAt("PhysicalOp"),
            TextAt("LogicalOp"),
            TextAt("Argument"),
            NumberAt("EstimateRows"),
            NumberAt("TotalSubtreeCost"));
    }

    private static int ColumnIndex(IReadOnlyList<ColumnInfo> columns, string name)
    {
        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static string RawText(QueryResult plan)
    {
        var lines = new StringBuilder();
        lines.Append(plan.Message ?? string.Empty);
        foreach (var row in plan.Rows)
        {
            lines.Append('\n').Append(string.Join("  ", row.Select(static value => value?.ToString() ?? "NULL")));
        }

        return lines.ToString();
    }

    private static string? Fmt(double? value) =>
        value is null ? string.Empty : value.Value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string? Env(string name, string? fallback = null)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }
}
