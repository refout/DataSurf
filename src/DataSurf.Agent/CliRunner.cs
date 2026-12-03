using System.Text.Json;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Sql.Structure;

namespace DataSurf.Agent;

/// <summary>命令行入口。与界面共用 SessionHost 与执行管道，不另开一条连接路径。</summary>
public static class CliRunner
{
    public static async Task<int> RunAsync(string[] args, SessionHost host, CancellationToken cancellationToken)
    {
        if (args.Length == 0)
        {
            PrintUsage();
            return 2;
        }

        var command = args[0].ToLowerInvariant();
        var options = ParseOptions(args.AsSpan(1));

        try
        {
            switch (command)
            {
                case "providers":
                    foreach (var provider in host.Providers)
                    {
                        Console.WriteLine(provider.Id + "\t" + provider.DisplayName + "\t" + provider.Capabilities);
                    }

                    return 0;

                case "ping":
                {
                    await using var session = await host.OpenAsync(BuildProfile(options), cancellationToken);
                    await session.PingAsync(cancellationToken);
                    Console.WriteLine("PING=OK provider=" + session.Descriptor.Id);
                    return 0;
                }

                case "query":
                {
                    var sql = options.GetValueOrDefault("sql");
                    if (string.IsNullOrWhiteSpace(sql) && options.GetValueOrDefault("file") is { } path)
                    {
                        sql = await File.ReadAllTextAsync(path, cancellationToken);
                    }

                    if (string.IsNullOrWhiteSpace(sql))
                    {
                        Console.Error.WriteLine("缺少 --sql 或 --file");
                        return 2;
                    }

                    await using var session = await host.OpenAsync(BuildProfile(options), cancellationToken);
                    var pipeline = new ExecutionPipeline();
                    var outcome = await pipeline.RunAsync(session, sql, cancellationToken);
                    WriteResult(outcome.Result, options.ContainsKey("json"));
                    return 0;
                }

                case "tables":
                {
                    await using var session = await host.OpenAsync(BuildProfile(options), cancellationToken);
                    var container = options.GetValueOrDefault("container") ?? options.GetValueOrDefault("schema") ?? "public";
                    var objects = await session.GetObjectsAsync(container, cancellationToken);
                    foreach (var item in objects)
                    {
                        Console.WriteLine(item.Schema + "." + item.Name + "\t" + item.Kind);
                    }

                    return 0;
                }

                case "outline":
                {
                    var sql = await ReadSqlAsync(options, cancellationToken);
                    if (sql is null)
                    {
                        return 2;
                    }

                    var items = SqlOutline.Build(sql);
                    for (var i = 0; i < items.Count; i++)
                    {
                        var item = items[i];
                        Console.WriteLine(
                            (i + 1) + "\t" + item.Kind + "\t" + item.Start + "+" + item.Length + "\t" + item.Preview);
                    }

                    Console.WriteLine("statements=" + items.Count);
                    return 0;
                }

                case "params":
                {
                    var sql = await ReadSqlAsync(options, cancellationToken);
                    if (sql is null)
                    {
                        return 2;
                    }

                    var parameters = SqlParameters.Scan(sql);
                    foreach (var parameter in parameters)
                    {
                        Console.WriteLine(parameter.Name + "\t" + parameter.Style + "\t@" + parameter.Start);
                    }

                    Console.WriteLine("params=" + parameters.Select(static p => p.Name).Distinct().Count());
                    return 0;
                }

                case "tunnel":
                {
                    var profile = BuildProfile(options);
                    if (profile.Tunnel is null)
                    {
                        Console.Error.WriteLine("缺少 --ssh-host");
                        return 2;
                    }

                    await using var session = await host.OpenAsync(profile, cancellationToken);
                    await session.PingAsync(cancellationToken);
                    var port = session is DataSurf.Core.Tunneling.TunneledSession tunneled ? tunneled.LocalPort : 0;
                    Console.WriteLine("TUNNEL=UP ssh=" + profile.Tunnel.Host + ":" + profile.Tunnel.Port + " localPort=" + port);
                    if (options.TryGetValue("sql", out var tunnelSql) && !string.IsNullOrWhiteSpace(tunnelSql))
                    {
                        var tunnelPipeline = new ExecutionPipeline();
                        var tunnelOutcome = await tunnelPipeline.RunAsync(session, tunnelSql, cancellationToken);
                        WriteResult(tunnelOutcome.Result, options.ContainsKey("json"));
                    }

                    return 0;
                }

                case "update":
                {
                    var table = options.GetValueOrDefault("table");
                    var keyText = options.GetValueOrDefault("key");
                    var setText = options.GetValueOrDefault("set");
                    if (string.IsNullOrWhiteSpace(table) || string.IsNullOrWhiteSpace(keyText) || string.IsNullOrWhiteSpace(setText))
                    {
                        Console.Error.WriteLine("缺少 --table 或 --key 或 --set");
                        return 2;
                    }

                    var (schemaName, tableName) = SplitTable(table);
                    if (options.GetValueOrDefault("schema") is { Length: > 0 } explicitSchema)
                    {
                        schemaName = explicitSchema;
                    }

                    await using var updateSession = await host.OpenAsync(BuildProfile(options), cancellationToken);
                    var columns = await updateSession.GetColumnsAsync(schemaName, tableName, cancellationToken);
                    var keys = ParsePairs(keyText);
                    var changes = ParsePairs(setText)
                        .Select(static pair => new DataSurf.Core.Editing.CellChange(pair.Key, pair.Value))
                        .ToArray();
                    var planned = DataSurf.Core.Editing.UpdatePlanner.Plan(
                        schemaName,
                        tableName,
                        columns,
                        keys,
                        changes,
                        DataSurf.Abstractions.SqlParameterStyle.Named);

                    var updateResult = await updateSession.ExecuteWithParametersAsync(
                        planned.Sql,
                        planned.Parameters,
                        DataSurf.Abstractions.SqlParameterStyle.Named,
                        cancellationToken);
                    Console.WriteLine("SQL=" + planned.Sql);
                    WriteResult(updateResult, options.ContainsKey("json"));
                    return 0;
                }

                default:
                    PrintUsage();
                    return 2;
            }
        }
        catch (ProviderException ex)
        {
            Console.Error.WriteLine("ERROR " + ex.Kind + ": " + Describe(ex));
            return 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("ERROR Unknown: " + Describe(ex));
            return 1;
        }
    }

    /// <summary>把异常链摊平：隧道失败与数据库失败往往套在一起，只打最外层看不出原因。</summary>
    private static string Describe(Exception exception)
    {
        var text = exception.Message;
        for (var inner = exception.InnerException; inner is not null; inner = inner.InnerException)
        {
            text += " ← " + inner.GetType().Name + ": " + inner.Message;
        }

        return text;
    }

    /// <summary>把 --sql 或 --file 里的文本取出来；都没有就报错并返回 null。</summary>
    private static async Task<string?> ReadSqlAsync(Dictionary<string, string> options, CancellationToken cancellationToken)
    {
        var sql = options.GetValueOrDefault("sql");
        if (string.IsNullOrWhiteSpace(sql) && options.GetValueOrDefault("file") is { } path)
        {
            sql = await File.ReadAllTextAsync(path, cancellationToken);
        }

        if (string.IsNullOrWhiteSpace(sql))
        {
            Console.Error.WriteLine("缺少 --sql 或 --file");
            return null;
        }

        return sql;
    }

    private static ConnectionProfile BuildProfile(Dictionary<string, string> options)
    {
        var provider = options.GetValueOrDefault("provider");
        var connectionString = options.GetValueOrDefault("conn");
        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ProviderException(ProviderErrorKind.Unknown, "缺少 --provider 或 --conn");
        }

        SshTunnelOptions? tunnel = null;
        if (options.GetValueOrDefault("ssh-host") is { Length: > 0 } sshHost)
        {
            var sshPort = options.TryGetValue("ssh-port", out var rawPort) && int.TryParse(rawPort, out var parsedPort)
                ? parsedPort
                : 22;
            tunnel = new SshTunnelOptions(
                sshHost,
                sshPort,
                options.GetValueOrDefault("ssh-user"),
                options.GetValueOrDefault("ssh-password"),
                options.GetValueOrDefault("ssh-key"),
                options.GetValueOrDefault("ssh-key-pass"),
                options.ContainsKey("ssh-fingerprint-ok"),
                options.GetValueOrDefault("ssh-fingerprint"));
        }

        return new ConnectionProfile(
            provider,
            options.GetValueOrDefault("name") ?? provider,
            connectionString,
            options.ContainsKey("readonly"),
            options.GetValueOrDefault("env"),
            tunnel);
    }

    private static (string Schema, string Table) SplitTable(string text)
    {
        var dot = text.IndexOf('.', StringComparison.Ordinal);
        return dot < 0 ? ("public", text) : (text[..dot], text[(dot + 1)..]);
    }

    /// <summary>解析 "id=1,name=alice" 这类键值对；值写 null 表示 SQL NULL。</summary>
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

    private static void WriteResult(QueryResult result, bool json)
    {
        if (json)
        {
            using var stream = Console.OpenStandardOutput();
            using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
            writer.WriteStartObject();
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
            foreach (var row in result.Rows)
            {
                writer.WriteStartArray();
                foreach (var value in row)
                {
                    if (value is null)
                    {
                        writer.WriteNullValue();
                    }
                    else
                    {
                        writer.WriteStringValue(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));
                    }
                }

                writer.WriteEndArray();
            }

            writer.WriteEndArray();
            writer.WriteNumber("affected", result.AffectedRows);
            writer.WriteBoolean("truncated", result.Truncated);
            writer.WriteNumber("elapsedMs", Math.Round(result.Elapsed.TotalMilliseconds, 2));
            writer.WriteEndObject();
            writer.Flush();
            Console.WriteLine();
            return;
        }

        if (result.Columns.Count == 0)
        {
            Console.WriteLine("OK affected=" + result.AffectedRows + " elapsed=" + result.Elapsed.TotalMilliseconds.ToString("F1") + "ms");
            return;
        }

        Console.WriteLine(string.Join(" | ", result.Columns.Select(static column => column.Name)));
        foreach (var row in result.Rows)
        {
            Console.WriteLine(string.Join(" | ", row.Select(static value => value?.ToString() ?? "NULL")));
        }

        Console.WriteLine("rows=" + result.Rows.Count + " elapsed=" + result.Elapsed.TotalMilliseconds.ToString("F1") + "ms");
    }

    private static Dictionary<string, string> ParseOptions(ReadOnlySpan<string> args)
    {
        var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < args.Length; i++)
        {
            var current = args[i];
            if (!current.StartsWith("--", StringComparison.Ordinal))
            {
                continue;
            }

            var key = current[2..];
            if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                options[key] = args[++i];
            }
            else
            {
                options[key] = "true";
            }
        }

        return options;
    }

    private static void PrintUsage()
    {
        Console.WriteLine("DataSurf CLI");
        Console.WriteLine("  providers");
        Console.WriteLine("  ping    --provider <id> --conn <connection-string>");
        Console.WriteLine("  query   --provider <id> --conn <string> (--sql <text> | --file <path>) [--json] [--readonly]");
        Console.WriteLine("  tables  --provider <id> --conn <string> [--schema <name>]");
        Console.WriteLine("  outline (--sql <text> | --file <path>)");
        Console.WriteLine("  params  (--sql <text> | --file <path>)");
        Console.WriteLine("  update  --provider <id> --conn <string> --table [schema.]table --key \"id=1\" --set \"name=alice2;status=null\"");
        Console.WriteLine("  tunnel  --ssh-host <host> [--ssh-port 22] --ssh-user <u> (--ssh-password <p> | --ssh-key <path>)");
        Console.WriteLine("          --provider <id> --conn <string> [--ssh-fingerprint-ok] [--sql <text>] 建立隧道并查询");
    }
}
