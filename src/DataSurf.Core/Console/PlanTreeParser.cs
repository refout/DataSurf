using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace DataSurf.Core.Console;

/// <summary>SQLite <c>EXPLAIN QUERY PLAN</c> 的一行：节点编号、父节点编号、细节文本。</summary>
public sealed record SqlitePlanRow(int Id, int Parent, string Detail);

/// <summary>SQL Server <c>SHOWPLAN_ALL</c> 结果行：节点编号、父节点编号、物理/逻辑操作、对象参数、估算行数与代价。</summary>
public sealed record ShowplanRow(
    int NodeId,
    int Parent,
    string? PhysicalOp,
    string? LogicalOp,
    string? Argument,
    double? EstimateRows,
    double? TotalSubtreeCost);

/// <summary>
/// 跨方言计划归一：把 PG/MySQL 的 JSON 计划、SQLite 的 QP 行、MSSQL 的 XML 计划
/// 解析成同一棵 <see cref="PlanNode"/> 树。解析不了时返回显式原因，不假装拿到了计划。
/// 只做词法 / 结构映射，不补算代价与实际行数。
/// </summary>
public static class PlanTreeParser
{
    /// <summary>SQLite QP 行里的动词：行首大写词作为操作名。</summary>
    private static readonly HashSet<string> SqliteVerbs = new(StringComparer.OrdinalIgnoreCase)
    {
        "search", "scan", "use", "using", "compound", "subqueries", "open", "reorder", "use",
    };

    /// <summary>按 provider id 选择解析口径；文本形状不匹配时给出人话原因。</summary>
    public static PlanParseResult Parse(string providerId, string text, IReadOnlyList<SqlitePlanRow>? sqliteRows = null)
    {
        if (string.IsNullOrWhiteSpace(providerId))
        {
            return PlanParseResult.Empty("未识别数据源类型，无法选择计划解析口径");
        }

        if (providerId.Contains("postgres", StringComparison.OrdinalIgnoreCase))
        {
            return TryParseJson(text, mysql: false);
        }

        if (providerId.Contains("mysql", StringComparison.OrdinalIgnoreCase))
        {
            return TryParseJson(text, mysql: true);
        }

        if (providerId.Contains("sqlite", StringComparison.OrdinalIgnoreCase))
        {
            return sqliteRows is { Count: > 0 }
                ? ParseSqlite(sqliteRows)
                : PlanParseResult.Empty("SQLite 计划需要 QP 行；当前结果集没有可解析的计划行");
        }

        if (providerId.Contains("sqlserver", StringComparison.OrdinalIgnoreCase))
        {
            return ParseSqlServerXml(text);
        }

        return PlanParseResult.Empty("当前数据源（" + providerId + "）未提供可解析的计划格式");
    }

    /// <summary>解析 PG 或 MySQL 的 JSON 计划；<paramref name="mysql"/> 决定取哪个顶层结构。</summary>
    public static PlanParseResult TryParseJson(string json, bool mysql)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return PlanParseResult.Empty("计划文本为空");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            return PlanParseResult.Empty("计划不是合法 JSON：" + ex.Message);
        }

        using (document)
        {
            var root = document.RootElement;
            PlanNode? node;
            if (mysql)
            {
                if (!root.TryGetProperty("query_block", out var block))
                {
                    return PlanParseResult.Empty("MySQL 计划缺少 query_block 节点");
                }

                node = ParseMysqlBlock(block);
            }
            else
            {
                var plan = root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0
                    ? root[0].TryGetProperty("Plan", out var first) ? first : default
                    : root.TryGetProperty("Plan", out var planRoot) ? planRoot : default;

                if (plan.ValueKind == default)
                {
                    return PlanParseResult.Empty("PostgreSQL 计划缺少 Plan 节点");
                }

                node = ParsePgPlan(plan);
            }

            if (node is null)
            {
                return PlanParseResult.Empty("计划 JSON 里没有可识别的节点");
            }

            var nodes = PlanParseResult.Flatten(node);
            return new PlanParseResult(true, node, nodes, null);
        }
    }

    /// <summary>解析 MSSQL XML 计划；拿不到 RelOp 时明示驱动限制，不回退到假树。</summary>
    public static PlanParseResult ParseSqlServerXml(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
        {
            return PlanParseResult.Empty(
                "SQL Server 未返回计划 XML：当前驱动只回结果集、不回 ShowPlan（B7 已记录该限制）；可改用「估算计划原文」查看 SHOWPLAN_ALL 行。");
        }

        XDocument document;
        try
        {
            document = XDocument.Parse(xml);
        }
        catch (System.Xml.XmlException ex)
        {
            return PlanParseResult.Empty("SQL Server 计划不是合法 XML：" + ex.Message);
        }

        var relOps = document.Descendants().Where(static element =>
            element.Name.LocalName.Equals("RelOp", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (relOps.Length == 0)
        {
            return PlanParseResult.Empty(
                "SQL Server 返回的 XML 里没有 RelOp 节点：当前驱动可能只回结果集、不回计划；可改用「估算计划原文」查看 SHOWPLAN_ALL 行。");
        }

        var root = ParseSqlServerRelOp(relOps[0]);
        var nodes = PlanParseResult.Flatten(root);
        return new PlanParseResult(true, root, nodes, null);
    }

    /// <summary>
    /// 解析 SQL Server <c>SHOWPLAN_ALL</c> 结果行（驱动不回 XML 时的口径）：按 NodeId/Parent 挂树，
    /// 对象名从 Argument 的 <c>OBJECT:(...)</c> 里取。拿不到操作行时返回显式空结果。
    /// </summary>
    public static PlanParseResult ParseSqlServerShowplanRows(IReadOnlyList<ShowplanRow> rows)
    {
        if (rows.Count == 0)
        {
            return PlanParseResult.Empty("SQL Server 未返回 SHOWPLAN_ALL 计划行");
        }

        var byId = new Dictionary<int, PlanNode>();
        var childIds = new Dictionary<int, List<int>>();

        foreach (var row in rows)
        {
            var operation = row.PhysicalOp ?? row.LogicalOp ?? "Statement";
            var objectName = ExtractShowplanObject(row.Argument);
            byId[row.NodeId] = new PlanNode(
                operation, objectName, row.EstimateRows, null, row.TotalSubtreeCost, null, Array.Empty<PlanNode>());
            if (!childIds.TryGetValue(row.Parent, out var list))
            {
                childIds[row.Parent] = list = new List<int>();
            }

            list.Add(row.NodeId);
        }

        foreach (var row in rows)
        {
            var node = byId[row.NodeId];
            IReadOnlyList<PlanNode> kids = childIds.TryGetValue(row.NodeId, out var own)
                ? own.Select(id => byId[id]).ToArray()
                : Array.Empty<PlanNode>();
            byId[row.NodeId] = node with { Children = kids };
        }

        List<int> rootIds;
        if (childIds.TryGetValue(0, out var zero))
        {
            rootIds = zero;
        }
        else if (childIds.TryGetValue(-1, out var top))
        {
            rootIds = top;
        }
        else
        {
            rootIds = rows.Where(static r => r.Parent is 0 or -1).Select(static r => r.NodeId).ToList();
        }

        var rootNodes = rootIds.Select(id => byId[id]).ToList();
        if (rootNodes.Count == 1)
        {
            var single = rootNodes[0];
            return new PlanParseResult(true, single, PlanParseResult.Flatten(single), null);
        }

        var root = new PlanNode("Query", null, null, null, null, null, rootNodes.ToArray());
        return new PlanParseResult(true, root, PlanParseResult.Flatten(root), null);
    }

    private static string? ExtractShowplanObject(string? argument)
    {
        if (string.IsNullOrWhiteSpace(argument))
        {
            return null;
        }

        var match = Regex.Match(argument, @"OBJECT:\(([^)]+)\)");
        return match.Success ? match.Groups[1].Value : null;
    }

    /// <summary>解析 SQLite QP 行：按 parent 编号挂成树；父节点不存在的行挂到根下。</summary>
    public static PlanParseResult ParseSqlite(IReadOnlyList<SqlitePlanRow> rows)
    {
        if (rows.Count == 0)
        {
            return PlanParseResult.Empty("SQLite 计划行为空");
        }

        var byId = new Dictionary<int, PlanNode>();
        var childIds = new Dictionary<int, List<int>>();

        foreach (var row in rows)
        {
            var (operation, objectName) = SplitSqliteDetail(row.Detail);
            byId[row.Id] = new PlanNode(operation, objectName, null, null, null, null, Array.Empty<PlanNode>());
            if (!childIds.TryGetValue(row.Parent, out var list))
            {
                childIds[row.Parent] = list = new List<int>();
            }

            list.Add(row.Id);
        }

        foreach (var row in rows)
        {
            var node = byId[row.Id];
            IReadOnlyList<PlanNode> kids = childIds.TryGetValue(row.Id, out var own)
                ? own.Select(id => byId[id]).ToArray()
                : Array.Empty<PlanNode>();
            byId[row.Id] = node with { Children = kids };
        }

        List<int> rootIds;
        if (childIds.TryGetValue(-1, out var top))
        {
            rootIds = top;
        }
        else if (childIds.TryGetValue(0, out var zero))
        {
            rootIds = zero;
        }
        else
        {
            rootIds = rows.Where(r => r.Parent is -1 or 0).Select(static r => r.Id).ToList();
        }

        var rootNodes = rootIds.Select(id => byId[id]).ToList();
        if (rootNodes.Count == 1)
        {
            var single = rootNodes[0];
            return new PlanParseResult(true, single, PlanParseResult.Flatten(single), null);
        }

        var root = new PlanNode("Query Plan", null, null, null, null, null, rootNodes.ToArray());
        return new PlanParseResult(true, root, PlanParseResult.Flatten(root), null);
    }

    private static PlanNode? ParsePgPlan(JsonElement plan)
    {
        if (plan.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var operation = GetString(plan, "Node Type") ?? "Plan";
        var objectName = GetString(plan, "Relation Name")
            ?? GetString(plan, "Index Name")
            ?? GetString(plan, "Object Name");
        var estimated = GetNumber(plan, "Plan Rows");
        var actualRows = GetNumber(plan, "Actual Rows");
        var cost = GetNumber(plan, "Total Cost");
        var actualTime = GetNumber(plan, "Actual Total Time");

        var kids = new List<PlanNode>();
        if (plan.TryGetProperty("Plans", out var plans) && plans.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in plans.EnumerateArray())
            {
                var parsed = ParsePgPlan(child);
                if (parsed is not null)
                {
                    kids.Add(parsed);
                }
            }
        }

        return new PlanNode(operation, objectName, estimated, actualRows, cost, actualTime, kids);
    }

    private static PlanNode? ParseMysqlBlock(JsonElement block)
    {
        if (block.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var kids = new List<PlanNode>();
        if (block.TryGetProperty("table", out var table))
        {
            var node = ParseMysqlTable(table);
            if (node is not null)
            {
                kids.Add(node);
            }
        }

        if (block.TryGetProperty("nested_loop", out var nested) && nested.ValueKind == JsonValueKind.Array)
        {
            foreach (var loop in nested.EnumerateArray())
            {
                var parsed = ParseMysqlBlock(loop);
                if (parsed is not null)
                {
                    kids.Add(parsed);
                }
            }
        }

        var selectId = GetNumber(block, "select_id");
        var operation = kids.Count > 0 ? "Query Block" : "Select";
        var objectName = selectId is null ? null : "select #" + selectId.Value.ToString(CultureInfo.InvariantCulture);
        return new PlanNode(operation, objectName, null, null, GetMysqlCost(block), null, kids);
    }

    private static PlanNode? ParseMysqlTable(JsonElement table)
    {
        var objectName = GetString(table, "table_name");
        var access = GetString(table, "access_type") ?? "Table Scan";
        var estimated = GetNumber(table, "rows_examined_per_scan") ?? GetNumber(table, "rows_produced_per_join");
        return new PlanNode(access, objectName, estimated, null, null, null, Array.Empty<PlanNode>());
    }

    private static PlanNode ParseSqlServerRelOp(XElement relOp)
    {
        var operation = (string?)relOp.Attribute("PhysicalOp") ?? (string?)relOp.Attribute("LogicalOp") ?? "RelOp";
        var estimated = GetDoubleAttribute(relOp, "EstimateRows");
        var actualRows = GetDoubleAttribute(relOp, "ActualRows");
        var cost = GetDoubleAttribute(relOp, "EstimateTotalCost");
        var actualTime = GetDoubleAttribute(relOp, "ActualElapsedMS");

        var objectName = relOp.Descendants().FirstOrDefault(static e =>
            e.Name.LocalName.Equals("Object", StringComparison.OrdinalIgnoreCase))?.Attribute("Table")?.Value;

        var kids = relOp.Elements()
            .Where(static e => e.Name.LocalName.Equals("RelOp", StringComparison.OrdinalIgnoreCase))
            .Select(ParseSqlServerRelOp)
            .ToArray();

        return new PlanNode(operation, objectName, estimated, actualRows, cost, actualTime, kids);
    }

    private static (string Operation, string? Object) SplitSqliteDetail(string detail)
    {
        if (string.IsNullOrWhiteSpace(detail))
        {
            return ("Plan", null);
        }

        var tokens = detail.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 1)
        {
            return (tokens[0], null);
        }

        var verb = SqliteVerbs.Contains(tokens[0].TrimStart('*')) ? tokens[0] : "Step";
        var objectName = tokens.Skip(1).FirstOrDefault(static t => t.Contains('.')) ?? tokens.Skip(1).FirstOrDefault();
        return (verb, objectName);
    }

    private static double? GetMysqlCost(JsonElement block)
    {
        return block.TryGetProperty("cost_info", out var cost) ? GetNumber(cost, "query_cost") : null;
    }

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static double? GetNumber(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetDouble(out var number) => number,
            JsonValueKind.String when double.TryParse(value.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) => parsed,
            _ => null,
        };
    }

    private static double? GetDoubleAttribute(XElement element, string name)
    {
        var raw = (string?)element.Attribute(name);
        return raw is not null && double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
    }
}
