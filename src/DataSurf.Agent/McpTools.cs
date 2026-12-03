using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Text.Json;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Audit;
using DataSurf.Core.Editing;
using DataSurf.Core.Safety;
using DataSurf.Core.Values;
using DataSurf.Sql.Structure;
using DataSurf.Workspace;
using ModelContextProtocol.Server;

namespace DataSurf.Agent;

/// <summary>
/// 暴露给智能体的工具。参数只用字符串与整数，
/// 返回一律是 JSON 文本：协议层怎么变，工具契约都不用跟着改。
/// </summary>
[McpServerToolType]
public sealed class McpTools
{
    private static SessionBroker? _broker;

    internal static SessionBroker Broker
    {
        get => _broker ?? throw new InvalidOperationException("MCP 会话登记簿尚未注入");
        set => _broker = value;
    }

    [McpServerTool(Name = "datasurf_providers"), Description("列出本机已内置的数据源类型及其能力位")]
    public string ListProviders()
    {
        return Json(writer =>
        {
            writer.WriteStartArray("providers");
            foreach (var provider in Broker.Providers)
            {
                writer.WriteStartObject();
                writer.WriteString("id", provider.Id);
                writer.WriteString("displayName", provider.DisplayName);
                writer.WriteString("capabilities", provider.Capabilities.ToString());
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        });
    }

    [McpServerTool(Name = "datasurf_connect"), Description("按连接串打开一个具名会话；同名会话会被替换")]
    public async Task<string> Connect(
        string name,
        string provider,
        string connectionString,
        bool readOnly = false,
        int timeoutSeconds = 20,
        string? sshHost = null,
        int sshPort = 22,
        string? sshUser = null,
        string? sshPassword = null,
        string? sshKeyPath = null,
        string? sshKeyPassphrase = null,
        bool sshAcceptHostKey = false,
        string? environment = null,
        bool allowAgent = true)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 5, 120)));
            SshTunnelOptions? tunnel = null;
            if (!string.IsNullOrWhiteSpace(sshHost))
            {
                tunnel = new SshTunnelOptions(
                    sshHost,
                    sshPort,
                    sshUser,
                    sshPassword,
                    sshKeyPath,
                    sshKeyPassphrase,
                    sshAcceptHostKey);
            }

            var session = await Broker.OpenAsync(name, provider, connectionString, readOnly, cts.Token, tunnel, environment, allowAgent);
            var containers = await session.GetContainersAsync(cts.Token);

            return Json(writer =>
            {
                writer.WriteBoolean("ok", true);
                writer.WriteString("name", name);
                writer.WriteString("provider", session.Descriptor.Id);
                writer.WriteBoolean("readOnly", session.ReadOnly);
                writer.WriteStartArray("containers");
                foreach (var container in containers)
                {
                    writer.WriteStringValue(container.Name);
                }

                writer.WriteEndArray();
            });
        }
        catch (Exception ex)
        {
            return Error(ex);
        }
    }

    [McpServerTool(Name = "datasurf_query"), Description("在具名会话上执行一条语句，返回列与行（默认最多 100 行）。语句含 :name/? 占位符时用 parameters 传值，格式 k=v;k2=v2")]
    public async Task<string> Query(
        string name,
        string sql,
        int maxRows = 100,
        int timeoutSeconds = 60,
        bool allowDangerous = false,
        string? parameters = null)
    {
        if (!Broker.TryGet(name, out var session))
        {
            return NotFound(name);
        }

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 5, 600)));

            // 占位符必须全部给值；缺一个就整条不执行
            var plan = ParameterBinder.Describe(sql).Count > 0
                ? ParameterBinder.Plan(sql, session.Descriptor.Id, ParseParameters(parameters))
                : null;

            // 写语句先要人在界面上点批准；界面不在就等于拒绝
            if (SqlRisk.IsWrite(sql))
            {
                var request = new ApprovalRequest(name, sql.Trim(), "mcp");
                var decision = await ApprovalChannel.RequestAsync(request, cancellationToken: cts.Token);
                if (!decision.Allowed)
                {
                    return Json(writer =>
                    {
                        writer.WriteBoolean("ok", false);
                        writer.WriteString("reason", decision.Reason);
                    });
                }
            }

            var pipeline = new ExecutionPipeline(
                Broker.EnvironmentOf(name),
                allowDangerous,
                AuditStore.Default,
                name,
                Guid.NewGuid().ToString("N"),
                viaAgent: true);
            var outcome = plan is null
                ? await pipeline.RunAsync(session, sql, cts.Token)
                : await pipeline.RunWithParametersAsync(session, sql, plan, cts.Token);
            var result = outcome.Result;
            var limit = Math.Clamp(maxRows, 1, 10_000);

            return Json(writer =>
            {
                writer.WriteBoolean("ok", true);
                writer.WriteNumber("elapsedMs", Math.Round(result.Elapsed.TotalMilliseconds, 1));
                writer.WriteNumber("affectedRows", result.AffectedRows);
                writer.WriteBoolean("truncated", result.Truncated || result.Rows.Count > limit);

                writer.WriteStartArray("columns");
                foreach (var column in result.Columns)
                {
                    writer.WriteStartObject();
                    writer.WriteString("name", column.Name);
                    writer.WriteString("type", column.TypeName);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();

                writer.WriteStartArray("rows");
                foreach (var row in result.Rows.Take(limit))
                {
                    writer.WriteStartArray();
                    foreach (var value in row)
                    {
                        WriteValue(writer, value);
                    }

                    writer.WriteEndArray();
                }

                writer.WriteEndArray();
            });
        }
        catch (Exception ex)
        {
            return Error(ex);
        }
    }

    [McpServerTool(Name = "datasurf_tables"), Description("列出会话里某个容器的表与视图")]
    public async Task<string> Tables(string name, string container, int limit = 200)
    {
        if (!Broker.TryGet(name, out var session))
        {
            return NotFound(name);
        }

        try
        {
            var objects = await session.GetObjectsAsync(container, CancellationToken.None);
            var capped = Math.Clamp(limit, 1, 5_000);

            return Json(writer =>
            {
                writer.WriteBoolean("ok", true);
                writer.WriteString("container", container);
                writer.WriteNumber("total", objects.Count);
                writer.WriteStartArray("objects");
                foreach (var item in objects.Take(capped))
                {
                    writer.WriteStartObject();
                    writer.WriteString("name", item.Name);
                    writer.WriteString("kind", item.Kind);
                    writer.WriteString("schema", item.Schema);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            });
        }
        catch (Exception ex)
        {
            return Error(ex);
        }
    }

    [McpServerTool(Name = "datasurf_columns"), Description("读取一张表的列名、类型与可空性")]
    public async Task<string> Columns(string name, string container, string table)
    {
        if (!Broker.TryGet(name, out var session))
        {
            return NotFound(name);
        }

        try
        {
            var columns = await session.GetColumnsAsync(container, table, CancellationToken.None);

            return Json(writer =>
            {
                writer.WriteBoolean("ok", true);
                writer.WriteString("table", table);
                writer.WriteStartArray("columns");
                foreach (var column in columns)
                {
                    writer.WriteStartObject();
                    writer.WriteString("name", column.Name);
                    writer.WriteString("type", column.TypeName);
                    writer.WriteBoolean("nullable", column.Nullable);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            });
        }
        catch (Exception ex)
        {
            return Error(ex);
        }
    }

    [McpServerTool(Name = "datasurf_describe"), Description("取一张表的完整上下文：列、主键、外键、行数估算、列基数与脱敏样例；container 传 schema（如 public），table 传表名；samples=false 只要结构")]
    public async Task<string> Describe(string name, string container, string table, bool samples = true)
    {
        if (!Broker.TryGet(name, out var session))
        {
            return NotFound(name);
        }

        if (!Broker.IsAgentAllowed(name))
        {
            return Json(writer =>
            {
                writer.WriteBoolean("ok", false);
                writer.WriteString("error", "该连接未允许智能体访问，已拒绝请求");
            });
        }

        try
        {
            var columns = await session.GetColumnsAsync(container, table, CancellationToken.None);
            var foreignKeys = await session.GetForeignKeysAsync(container, table, CancellationToken.None);
            TableSample? sample = null;
            if (samples && session.Descriptor.Has(Capabilities.SampleValues))
            {
                sample = await session.GetSampleAsync(container, table, CancellationToken.None);
            }

            return Json(writer =>
            {
                writer.WriteBoolean("ok", true);
                writer.WriteString("container", container);
                writer.WriteString("table", table);
                writer.WriteStartArray("columns");
                foreach (var column in columns)
                {
                    writer.WriteStartObject();
                    writer.WriteString("name", column.Name);
                    writer.WriteString("type", column.TypeName);
                    writer.WriteBoolean("nullable", column.Nullable);
                    writer.WriteBoolean("primaryKey", column.IsPrimaryKey);
                    if (column.Comment is { Length: > 0 })
                    {
                        writer.WriteString("comment", column.Comment);
                    }

                    writer.WriteEndObject();
                }

                writer.WriteEndArray();

                writer.WriteStartArray("foreignKeys");
                foreach (var key in foreignKeys)
                {
                    writer.WriteStartObject();
                    writer.WriteString("name", key.Name);
                    writer.WriteString("column", key.Column);
                    writer.WriteString("references", key.RefContainer + "." + key.RefTable + "." + key.RefColumn);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();

                if (!samples)
                {
                    writer.WriteString("samples", "structure-only");
                    return;
                }

                if (sample is null)
                {
                    writer.WriteString("samples", "unavailable");
                    return;
                }

                writer.WriteString("samples", sample.FromStatistics ? "statistics" : "structure-only");
                writer.WriteString("collectedAt", sample.CollectedAt.ToString("O", CultureInfo.InvariantCulture));
                if (sample.RowEstimate is { } rows)
                {
                    writer.WriteNumber("rowEstimate", Math.Round(rows));
                }

                writer.WriteStartArray("columnSamples");
                foreach (var column in sample.Columns)
                {
                    var masked = ValueSampler.Apply(column);
                    writer.WriteStartObject();
                    writer.WriteString("name", masked.Name);
                    writer.WriteString("type", masked.DataType);
                    if (masked.NullFraction is { } nulls)
                    {
                        writer.WriteNumber("nullFraction", Math.Round(nulls, 4));
                    }

                    if (masked.DistinctEstimate is { } distinct)
                    {
                        writer.WriteNumber("distinctEstimate", Math.Round(distinct, 3));
                    }

                    if (masked.RangeLow is { Length: > 0 })
                    {
                        writer.WriteString("rangeLow", masked.RangeLow);
                        writer.WriteString("rangeHigh", masked.RangeHigh);
                    }

                    if (masked.TopValues.Count > 0)
                    {
                        writer.WriteStartArray("topValues");
                        foreach (var value in masked.TopValues)
                        {
                            writer.WriteStringValue(value);
                        }

                        writer.WriteEndArray();
                    }

                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            });
        }
        catch (Exception ex)
        {
            return Error(ex);
        }
    }

    [McpServerTool(Name = "datasurf_ping"), Description("探活一个具名会话")]
    public async Task<string> Ping(string name)
    {
        if (!Broker.TryGet(name, out var session))
        {
            return NotFound(name);
        }

        try
        {
            await session.PingAsync(CancellationToken.None);
            return Json(writer =>
            {
                writer.WriteBoolean("ok", true);
                writer.WriteString("name", name);
            });
        }
        catch (Exception ex)
        {
            return Error(ex);
        }
    }

    [McpServerTool(Name = "datasurf_disconnect"), Description("关闭并移除一个具名会话")]
    public async Task<string> Disconnect(string name)
    {
        var closed = await Broker.CloseAsync(name);
        return Json(writer =>
        {
            writer.WriteBoolean("ok", closed);
            writer.WriteString("name", name);
        });
    }

    [McpServerTool(Name = "datasurf_update"), Description("按主键把某行的若干单元格改成新值；key 与 set 都是 k=v 形式，值写 null 表示 SQL NULL")]
    public async Task<string> Update(
        string name,
        string table,
        string key,
        string set,
        string? schema = null,
        int timeoutSeconds = 20)
    {
        try
        {
            if (!Broker.TryGet(name, out var session))
            {
                return NotFound(name);
            }

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 5, 120)));
            var (schemaName, tableName) = SplitTable(table);
            if (!string.IsNullOrWhiteSpace(schema))
            {
                schemaName = schema;
            }

            var columns = await session.GetColumnsAsync(schemaName, tableName, cts.Token);
            var planned = UpdatePlanner.Plan(
                schemaName,
                tableName,
                columns,
                ParsePairs(key),
                ParsePairs(set).Select(static pair => new CellChange(pair.Key, pair.Value)).ToArray());

            var request = new ApprovalRequest(name, planned.Sql, "mcp");
            var decision = await ApprovalChannel.RequestAsync(request, cancellationToken: cts.Token);
            if (!decision.Allowed)
            {
                return Json(writer =>
                {
                    writer.WriteBoolean("ok", false);
                    writer.WriteString("reason", decision.Reason);
                });
            }

            var pending = AuditStore.Default.Begin("write", name, Guid.NewGuid().ToString("N"), planned.Sql, viaAgent: true);
            try
            {
                var result = await session.ExecuteWithParametersAsync(planned.Sql, planned.Parameters, DataSurf.Abstractions.SqlParameterStyle.Named, cts.Token);
                AuditStore.Default.Complete(pending, result.AffectedRows, result.Elapsed.TotalMilliseconds, "ok");

                return Json(writer =>
                {
                    writer.WriteBoolean("ok", true);
                    writer.WriteString("sql", planned.Sql);
                    writer.WriteNumber("affected", result.AffectedRows);
                    writer.WriteNumber("elapsedMs", Math.Round(result.Elapsed.TotalMilliseconds, 2));
                });
            }
            catch (Exception ex)
            {
                AuditStore.Default.Complete(pending, 0, 0, "error", ex.Message);
                throw;
            }
        }
        catch (Exception ex)
        {
            return Error(ex);
        }
    }

    [McpServerTool(Name = "datasurf_explain"), Description("取一条查询的执行计划，按行返回")]
    public async Task<string> Explain(string name, string sql, int maxRows = 200)
    {
        if (!Broker.TryGet(name, out var session))
        {
            return NotFound(name);
        }

        try
        {
            var plan = await session.ExplainAsync(sql, CancellationToken.None);
            return Rows("plan", plan, maxRows);
        }
        catch (Exception ex)
        {
            return Error(ex);
        }
    }

    [McpServerTool(Name = "datasurf_definition"), Description("取一个对象的定义。视图返回服务器原文，表返回由列元数据生成的摘要")]
    public async Task<string> Definition(string name, string container, string table)
    {
        if (!Broker.TryGet(name, out var session))
        {
            return NotFound(name);
        }

        try
        {
            var definition = await session.GetObjectDefinitionAsync(container, table, CancellationToken.None);
            return Json(writer =>
            {
                writer.WriteBoolean("ok", definition is not null);
                writer.WriteString("object", container + "." + table);
                if (definition is null)
                {
                    writer.WriteString("message", "没有可展示的定义");
                }
                else
                {
                    writer.WriteString("definition", definition);
                }
            });
        }
        catch (Exception ex)
        {
            return Error(ex);
        }
    }

    [McpServerTool(Name = "datasurf_sessions"), Description("列出当前数据库上的客户端会话（目前仅 PostgreSQL）")]
    public async Task<string> Sessions(string name, int maxRows = 100)
    {
        if (!Broker.TryGet(name, out var session))
        {
            return NotFound(name);
        }

        var query = DataSurf.Core.Diagnostics.SessionQueries.Sessions(session.Descriptor.Id);
        if (query is null)
        {
            return Unsupported(session.Descriptor.Id, "会话");
        }

        try
        {
            var outcome = await new ExecutionPipeline().RunAsync(session, query, CancellationToken.None);
            return Rows("sessions", outcome.Result, maxRows);
        }
        catch (Exception ex)
        {
            return Error(ex);
        }
    }

    [McpServerTool(Name = "datasurf_locks"), Description("列出当前数据库上的锁与等待（目前仅 PostgreSQL）")]
    public async Task<string> Locks(string name, int maxRows = 100)
    {
        if (!Broker.TryGet(name, out var session))
        {
            return NotFound(name);
        }

        var query = DataSurf.Core.Diagnostics.SessionQueries.Locks(session.Descriptor.Id);
        if (query is null)
        {
            return Unsupported(session.Descriptor.Id, "锁");
        }

        try
        {
            var outcome = await new ExecutionPipeline().RunAsync(session, query, CancellationToken.None);
            return Rows("locks", outcome.Result, maxRows);
        }
        catch (Exception ex)
        {
            return Error(ex);
        }
    }

    [McpServerTool(Name = "datasurf_outline"), Description("把一段 SQL 切成语句并返回类型与区间，不需要连接")]
    public string Outline(string text)
    {
        var items = SqlOutline.Build(text);
        return Json(writer =>
        {
            writer.WriteBoolean("ok", true);
            writer.WriteNumber("count", items.Count);
            writer.WriteStartArray("statements");
            foreach (var item in items)
            {
                writer.WriteStartObject();
                writer.WriteString("kind", item.Kind);
                writer.WriteNumber("start", item.Start);
                writer.WriteNumber("length", item.Length);
                writer.WriteString("preview", item.Preview);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        });
    }

    [McpServerTool(Name = "datasurf_open_draft"), Description("把一段 SQL 作为草稿送到正在运行的界面：新标签、带来源角标、不执行")]
    public async Task<string> OpenDraft(string sql, string title = "智能体草稿", string source = "mcp")
    {
        var payload = Workspace.IntentChannel.Payload(("title", title), ("sql", sql));
        var reply = await Workspace.IntentChannel.PublishAsync(new Workspace.AgentIntent(Workspace.IntentKinds.Draft, payload, source));
        return Reply(reply);
    }

    [McpServerTool(Name = "datasurf_show_tip"), Description("在界面右下角显示一条轻提示，不抢焦点、不弹模态框")]
    public async Task<string> ShowTip(string text, string source = "mcp")
    {
        var payload = Workspace.IntentChannel.Payload(("text", text));
        var reply = await Workspace.IntentChannel.PublishAsync(new Workspace.AgentIntent(Workspace.IntentKinds.Tip, payload, source));
        return Reply(reply);
    }

    [McpServerTool(Name = "datasurf_focus_object"), Description("在结构树里展开并选中一个表或视图；界面没运行会显式失败")]
    public async Task<string> FocusObject(string table, string schema = "public", string source = "mcp")
    {
        var payload = Workspace.IntentChannel.Payload(("schema", schema), ("table", table));
        var reply = await Workspace.IntentChannel.PublishAsync(new Workspace.AgentIntent(Workspace.IntentKinds.Focus, payload, source));
        return Reply(reply);
    }

    private static string Reply(string reply) => Json(writer =>
    {
        var ok = reply.StartsWith("OK", StringComparison.Ordinal);
        writer.WriteBoolean("ok", ok);
        writer.WriteString(ok ? "message" : "reason", reply);
    });

    [McpServerTool(Name = "datasurf_params"), Description("找出 SQL 里的 $n、@name、:name 参数，不需要连接")]
    public string Params(string text)
    {
        var parameters = SqlParameters.Scan(text);
        return Json(writer =>
        {
            writer.WriteBoolean("ok", true);
            writer.WriteStartArray("parameters");
            foreach (var parameter in parameters)
            {
                writer.WriteStartObject();
                writer.WriteString("name", parameter.Name);
                writer.WriteString("style", parameter.Style.ToString());
                writer.WriteNumber("start", parameter.Start);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        });
    }

    private static (string Schema, string Table) SplitTable(string text)
    {
        var dot = text.IndexOf('.', StringComparison.Ordinal);
        return dot < 0 ? ("public", text) : (text[..dot], text[(dot + 1)..]);
    }

    /// <summary>解析 "id=1;name=alice" 这类键值对；值写 null 表示 SQL NULL。</summary>
    private static Dictionary<string, object?> ParsePairs(string text)
    {
        var map = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var segment in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = segment.Split('=', 2);
            if (parts.Length != 2)
            {
                continue;
            }

            var value = parts[1].Trim();
            map[parts[0].Trim()] = string.Equals(value, "null", StringComparison.OrdinalIgnoreCase) ? null : value;
        }

        return map;
    }

    private static string NotFound(string name) => Json(writer =>
    {
        writer.WriteBoolean("ok", false);
        writer.WriteString("error", "session_not_found");
        writer.WriteString("message", "没有名为 " + name + " 的会话，先调用 datasurf_connect");
    });

    private static string Unsupported(string provider, string what) => Json(writer =>
    {
        writer.WriteBoolean("ok", false);
        writer.WriteString("error", "unsupported");
        writer.WriteString("message", DataSurf.Core.Diagnostics.SessionQueries.Unsupported(provider, what));
    });

    /// <summary>把查询结果按统一形状返回，供执行计划与会话监视复用。</summary>
    private static string Rows(string key, QueryResult result, int maxRows)
    {
        var limit = Math.Clamp(maxRows, 1, 10_000);
        return Json(writer =>
        {
            writer.WriteBoolean("ok", true);
            writer.WriteNumber("elapsedMs", Math.Round(result.Elapsed.TotalMilliseconds, 1));
            writer.WriteNumber("total", result.Rows.Count);
            writer.WriteStartArray("columns");
            foreach (var column in result.Columns)
            {
                writer.WriteStringValue(column.Name);
            }

            writer.WriteEndArray();
            writer.WriteStartArray(key);
            foreach (var row in result.Rows.Take(limit))
            {
                writer.WriteStartArray();
                foreach (var value in row)
                {
                    WriteValue(writer, value);
                }

                writer.WriteEndArray();
            }

            writer.WriteEndArray();
        });
    }

    /// <summary>parameters 形如 k=v;k2=v2，值写 null 表示 SQL NULL。</summary>
    private static IReadOnlyList<ParameterInput> ParseParameters(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Array.Empty<ParameterInput>();
        }

        return text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(static part => part.Split('=', 2))
            .Where(static pair => pair.Length == 2 && pair[0].Length > 0)
            .Select(static pair => new ParameterInput(
                pair[0],
                pair[1],
                string.Equals(pair[1], "null", StringComparison.OrdinalIgnoreCase)))
            .ToArray();
    }

    private static string Error(Exception exception)
    {
        var kind = exception is ProviderException provider ? provider.Kind.ToString() : exception.GetType().Name;
        var message = exception.Message;

        return Json(writer =>
        {
            writer.WriteBoolean("ok", false);
            writer.WriteString("error", kind);
            writer.WriteString("message", message);
        });
    }

    private static void WriteValue(Utf8JsonWriter writer, object? value)
    {
        switch (value)
        {
            case null:
                writer.WriteNullValue();
                break;
            case bool flag:
                writer.WriteBooleanValue(flag);
                break;
            case byte or sbyte or short or ushort or int or uint or long or ulong:
                writer.WriteNumberValue(Convert.ToInt64(value, CultureInfo.InvariantCulture));
                break;
            case float or double or decimal:
                writer.WriteNumberValue(Convert.ToDouble(value, CultureInfo.InvariantCulture));
                break;
            case DateTime dateTime:
                writer.WriteStringValue(dateTime.ToString("O", CultureInfo.InvariantCulture));
                break;
            case DateTimeOffset offset:
                writer.WriteStringValue(offset.ToString("O", CultureInfo.InvariantCulture));
                break;
            case byte[] bytes:
                writer.WriteStringValue(Convert.ToHexString(bytes));
                break;
            default:
                writer.WriteStringValue(Convert.ToString(value, CultureInfo.InvariantCulture));
                break;
        }
    }

    /// <summary>手写 JSON：不依赖序列化器的反射路径，AOT 下行为确定。</summary>
    private static string Json(Action<Utf8JsonWriter> body)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            body(writer);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
