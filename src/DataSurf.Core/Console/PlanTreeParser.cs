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
            var json = TryParseJson(text, mysql: false);
            return json.Parsed ? json : ParseIndentedTextTree(text, pg: true);
        }

        if (providerId.Contains("mysql", StringComparison.OrdinalIgnoreCase))
        {
            var json = TryParseJson(text, mysql: true);
            if (json.Parsed)
            {
                return json;
            }

            return LooksLikeMysqlTree(text)
                ? ParseIndentedTextTree(text, pg: false)
                : ParseMysqlTraditional(text);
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

        var relOps = document.Descendants().Where(IsRelOp).ToArray();
        if (relOps.Length == 0)
        {
            return PlanParseResult.Empty(
                "SQL Server 返回的 XML 里没有 RelOp 节点：当前驱动可能只回结果集、不回计划；可改用「估算计划原文」查看 SHOWPLAN_ALL 行。");
        }

        // 内层 RelOp 可能包在 Sort / Hash Match / Nested Loop 等包装元素之下，按“最近祖先 RelOp”
        // 确定父子，而不是只取直接子级，避免挂在包装节点下的 Table Scan 被丢掉。
        var childrenByParent = new Dictionary<XElement, List<XElement>>();
        var roots = new List<XElement>();
        foreach (var rel in relOps)
        {
            childrenByParent[rel] = new List<XElement>();
            var parent = rel.Ancestors().FirstOrDefault(IsRelOp);
            if (parent is null)
            {
                roots.Add(rel);
            }
            else
            {
                childrenByParent[parent].Add(rel);
            }
        }

        PlanNode BuildNode(XElement rel)
        {
            var kids = childrenByParent[rel].Select(BuildNode).ToArray();
            return ParseSqlServerRelOp(rel, kids);
        }

        var rootNodes = roots.Select(BuildNode).ToArray();
        var root = rootNodes.Length == 1
            ? rootNodes[0]
            : new PlanNode("Query", null, null, null, null, null, rootNodes);
        var nodes = PlanParseResult.Flatten(root);
        return new PlanParseResult(true, root, nodes, null);
    }

    private static bool IsRelOp(XElement element) =>
        element.Name.LocalName.Equals("RelOp", StringComparison.OrdinalIgnoreCase);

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

        if (block.TryGetProperty("ordering_operation", out var ordering) && ordering.ValueKind == JsonValueKind.Object)
        {
            var orderKids = CollectMysqlKids(ordering).ToArray();
            if (orderKids.Length > 0)
            {
                kids.Add(new PlanNode("Sort", null, null, null, GetMysqlCost(ordering), null, orderKids));
            }
        }

        kids.AddRange(CollectMysqlKids(block));

        var selectId = GetNumber(block, "select_id");
        var operation = kids.Count > 0 ? "Query Block" : "Select";
        var objectName = selectId is null ? null : "select #" + selectId.Value.ToString(CultureInfo.InvariantCulture);
        return new PlanNode(operation, objectName, null, null, GetMysqlCost(block), null, kids.ToArray());
    }

    private static IEnumerable<PlanNode> CollectMysqlKids(JsonElement block)
    {
        if (block.TryGetProperty("table", out var table))
        {
            var node = ParseMysqlTable(table);
            if (node is not null)
            {
                yield return node;
            }
        }

        if (block.TryGetProperty("nested_loop", out var nested) && nested.ValueKind == JsonValueKind.Array)
        {
            foreach (var loop in nested.EnumerateArray())
            {
                var parsed = ParseMysqlBlock(loop);
                if (parsed is not null)
                {
                    yield return parsed;
                }
            }
        }
    }

    private static PlanNode? ParseMysqlTable(JsonElement table)
    {
        var objectName = GetString(table, "table_name");
        var access = GetString(table, "access_type") ?? "Table Scan";
        var estimated = GetNumber(table, "rows_examined_per_scan") ?? GetNumber(table, "rows_produced_per_join");
        return new PlanNode(access, objectName, estimated, null, null, null, Array.Empty<PlanNode>());
    }

    private static PlanNode ParseSqlServerRelOp(XElement relOp, IReadOnlyList<PlanNode> children)
    {
        var operation = (string?)relOp.Attribute("PhysicalOp") ?? (string?)relOp.Attribute("LogicalOp") ?? "RelOp";
        var estimated = GetDoubleAttribute(relOp, "EstimateRows");
        var actualRows = GetDoubleAttribute(relOp, "ActualRows");
        var cost = GetDoubleAttribute(relOp, "EstimateTotalCost");
        var actualTime = GetDoubleAttribute(relOp, "ActualElapsedMS");

        var objectName = relOp.Descendants().FirstOrDefault(static e =>
            e.Name.LocalName.Equals("Object", StringComparison.OrdinalIgnoreCase))?.Attribute("Table")?.Value;

        return new PlanNode(operation, objectName, estimated, actualRows, cost, actualTime, children);
    }

    private static (string Operation, string? Object, double? Cost, double? Rows) ParseIndentedHead(string body)
    {
        var parenIndex = body.IndexOf('(');
        var head = parenIndex < 0 ? body : body[..parenIndex];
        var paren = parenIndex < 0 ? string.Empty : body[parenIndex..];

        double? cost = null;
        var costMatch = Regex.Match(paren, @"cost=([0-9.]+(?:\.\.[0-9.]+)?)");
        if (costMatch.Success)
        {
            var rawCost = costMatch.Groups[1].Value;
            var range = rawCost.Split("..", StringSplitOptions.None);
            var costText = range.Length > 1 ? range[^1] : range[0];
            if (double.TryParse(costText, NumberStyles.Any, CultureInfo.InvariantCulture, out var costValue))
            {
                cost = costValue;
            }
        }

        double? rows = null;
        var rowsMatch = Regex.Match(paren, @"rows=([0-9]+)");
        if (rowsMatch.Success && double.TryParse(rowsMatch.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var rowValue))
        {
            rows = rowValue;
        }

        string operation;
        string? objectName = null;
        var onIndex = head.IndexOf(" on ", StringComparison.OrdinalIgnoreCase);
        if (onIndex >= 0)
        {
            operation = head[..onIndex].Trim();
            var afterOn = head[(onIndex + 4)..].Trim();
            objectName = afterOn.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        }
        else
        {
            var colonIndex = head.IndexOf(':');
            if (colonIndex >= 0)
            {
                operation = head[..colonIndex].Trim();
                objectName = head[(colonIndex + 1)..].Trim();
            }
            else
            {
                operation = head.Trim();
            }
        }

        return (operation, objectName, cost, rows);
    }

    private static bool LooksLikeMysqlTree(string text) =>
        text.Contains("->", StringComparison.Ordinal)
        || text.Contains("Table scan", StringComparison.OrdinalIgnoreCase)
        || text.Contains("Nested loop", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 解析 PG 文本缩进树 / MySQL TREE 计划：按缩进挂父子，<c>-></c> 或 <c>cost=</c> 开头为节点行，
    /// 其余续行（Sort Key / Hash Cond / Filter 备注）挂到最近节点，不另建节点。
    /// </summary>
    private static PlanParseResult ParseIndentedTextTree(string text, bool pg)
    {
        var entries = new List<(int Indent, PlanNode Node)>();
        foreach (var rawLine in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (string.IsNullOrWhiteSpace(rawLine))
            {
                continue;
            }

            var indent = CountIndent(rawLine);
            var trimmed = rawLine.TrimStart();
            var hadArrow = trimmed.StartsWith("->", StringComparison.Ordinal);
            var body = hadArrow ? trimmed[2..].TrimStart() : trimmed;
            var isNode = hadArrow || body.Contains("cost=", StringComparison.Ordinal);
            if (!isNode)
            {
                continue;
            }

            var (operation, objectName, cost, rows) = ParseIndentedHead(body);
            entries.Add((indent, new PlanNode(operation, objectName, rows, null, cost, null, Array.Empty<PlanNode>())));
        }

        if (entries.Count == 0)
        {
            return PlanParseResult.Empty(pg ? "PG 文本计划里没有可识别的节点" : "MySQL TREE 计划里没有可识别的节点");
        }

        var children = new Dictionary<PlanNode, List<PlanNode>>();
        var roots = new List<PlanNode>();
        var stack = new Stack<(int Indent, PlanNode Node)>();
        foreach (var (indent, node) in entries)
        {
            while (stack.Count > 0 && stack.Peek().Indent >= indent)
            {
                stack.Pop();
            }

            if (stack.Count == 0)
            {
                roots.Add(node);
            }
            else
            {
                if (!children.TryGetValue(stack.Peek().Node, out var list))
                {
                    children[stack.Peek().Node] = list = new List<PlanNode>();
                }

                list.Add(node);
            }

            stack.Push((indent, node));
        }

        var root = roots.Count == 1
            ? roots[0]
            : new PlanNode("Query Plan", null, null, null, null, null, roots.ToArray());
        var rebuilt = RebuildTextNode(root, children);
        return new PlanParseResult(true, rebuilt, PlanParseResult.Flatten(rebuilt), null);
    }

    private static PlanNode RebuildTextNode(PlanNode node, IReadOnlyDictionary<PlanNode, List<PlanNode>> children)
    {
        var kids = children.TryGetValue(node, out var own)
            ? own.Select(child => RebuildTextNode(child, children)).ToArray()
            : Array.Empty<PlanNode>();
        return node with { Children = kids };
    }

    private static int CountIndent(string line)
    {
        var count = 0;
        foreach (var ch in line)
        {
            if (ch == ' ')
            {
                count++;
            }
            else if (ch == '\t')
            {
                count += 2;
            }
            else
            {
                break;
            }
        }

        return count;
    }

    /// <summary>解析 MySQL 传统（TRADITIONAL）表格计划：一行一张表访问，按列序取类型 / 表名 / 估算行数。</summary>
    private static PlanParseResult ParseMysqlTraditional(string text)
    {
        var rows = new List<PlanNode>();
        foreach (var rawLine in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var tokens = rawLine.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length < 10)
            {
                continue;
            }

            var objectName = tokens[2];
            var access = tokens[4];
            double? estimated = null;
            if (double.TryParse(tokens[9], NumberStyles.Any, CultureInfo.InvariantCulture, out var rowEstimate))
            {
                estimated = rowEstimate;
            }

            rows.Add(new PlanNode(access, objectName, estimated, null, null, null, Array.Empty<PlanNode>()));
        }

        if (rows.Count == 0)
        {
            return PlanParseResult.Empty("MySQL 传统计划里没有可识别的表访问行");
        }

        var root = new PlanNode("Select", null, null, null, null, null, rows.ToArray());
        return new PlanParseResult(true, root, PlanParseResult.Flatten(root), null);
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
