using System.Globalization;
using System.Text.Json;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Audit;
using DataSurf.Core.Values;
using DataSurf.Sql.Structure;

namespace DataSurf.Agent;

/// <summary>命令行入口。与界面共用 SessionHost 与执行管道，不另开一条连接路径。</summary>
public static partial class CliRunner
{
    /// <summary>解析命令行参数并在给定会话宿主上执行对应命令，返回进程退出码（0 成功，1 失败，2 参数缺失，3 不支持）。</summary>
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

                        var profile = BuildProfile(options);
                        await using var session = await host.OpenAsync(profile, cancellationToken);
                        var pipeline = new ExecutionPipeline(
                            profile.Environment,
                            options.ContainsKey("allow-dangerous"),
                            AuditStore.Default,
                            profile.Name,
                            Guid.NewGuid().ToString("N"));
                        var outcome = options.GetValueOrDefault("params") is { Length: > 0 } parameters
                            ? await RunWithTimeoutAsync(
                                profile,
                                token => pipeline.RunWithParametersAsync(
                                    session,
                                    sql,
                                    ParameterBinder.Plan(sql, profile.ProviderId, ParseParameters(parameters)),
                                    token),
                                cancellationToken)
                            : await RunWithTimeoutAsync(
                                profile,
                                token => pipeline.RunAsync(session, sql, token),
                                cancellationToken);
                        if (options.GetValueOrDefault("out") is { Length: > 0 } target)
                        {
                            var format = (options.GetValueOrDefault("format") ?? "csv").ToLowerInvariant();
                            var text = format switch
                            {
                                "csv" => DataSurf.Core.Export.ResultWriter.ToCsv(outcome.Result),
                                "json" => DataSurf.Core.Export.ResultWriter.ToJson(outcome.Result),
                                "insert" => DataSurf.Core.Export.ResultWriter.ToInsertStatements(
                                    options.GetValueOrDefault("schema") ?? "public",
                                    options.GetValueOrDefault("table") ?? throw new ProviderException(
                                        ProviderErrorKind.Unknown, "--format insert 需要 --table"),
                                    outcome.Result),
                                _ => throw new ProviderException(ProviderErrorKind.Unknown, "未知导出格式 " + format + "，可选 csv/json/insert"),
                            };
                            await File.WriteAllTextAsync(target, text, cancellationToken);
                            Console.WriteLine("saved=" + target + " format=" + format + " bytes=" + System.Text.Encoding.UTF8.GetByteCount(text));
                            return 0;
                        }

                        WriteResult(outcome.Result, options.ContainsKey("json"));
                        return 0;
                    }

                case "explain":
                    {
                        var sql = await ReadSqlAsync(options, cancellationToken);
                        if (sql is null)
                        {
                            return 2;
                        }

                        await using var session = await host.OpenAsync(BuildProfile(options), cancellationToken);
                        var plan = await session.ExplainAsync(sql, cancellationToken);
                        WriteResult(plan, options.ContainsKey("json"));
                        return 0;
                    }

                case "definition":
                    {
                        var target = options.GetValueOrDefault("table") ?? throw new ProviderException(
                            ProviderErrorKind.Unknown, "缺少 --table <对象名>");
                        var parts = SplitTable(target);
                        await using var session = await host.OpenAsync(BuildProfile(options), cancellationToken);
                        var definition = await session.GetObjectDefinitionAsync(parts.Schema, parts.Table, cancellationToken);
                        Console.WriteLine(definition ?? ("没有可展示的定义：" + parts.Schema + "." + parts.Table));
                        return definition is null ? 1 : 0;
                    }

                case "describe":
                    {
                        var target = options.GetValueOrDefault("table") ?? throw new ProviderException(
                            ProviderErrorKind.Unknown, "缺少 --table <schema.table>");
                        var parts = SplitTable(target);
                        await using var session = await host.OpenAsync(BuildProfile(options), cancellationToken);
                        var columns = await session.GetColumnsAsync(parts.Schema, parts.Table, cancellationToken);
                        var sample = session.Descriptor.Has(Capabilities.SampleValues) && options.ContainsKey("sample")
                            ? await session.GetSampleAsync(parts.Schema, parts.Table, cancellationToken)
                            : null;

                        Console.WriteLine("table=" + parts.Schema + "." + parts.Table + " columns=" + columns.Count);
                        if (sample is not null)
                        {
                            Console.WriteLine("rowEstimate=" + (sample.RowEstimate?.ToString("0", CultureInfo.InvariantCulture) ?? "?")
                                + " fromStatistics=" + sample.FromStatistics
                                + " collectedAt=" + sample.CollectedAt.ToString("O", CultureInfo.InvariantCulture));
                        }

                        foreach (var column in columns)
                        {
                            var line = column.Name + "\t" + column.TypeName
                                + (column.Nullable ? "\tnull" : "\tnot null")
                                + (column.IsPrimaryKey ? "\tpk" : string.Empty);
                            if (sample?.Columns.FirstOrDefault(c => c.Name == column.Name) is { } stat)
                            {
                                var masked = ValueSampler.Apply(stat);
                                if (masked.DistinctEstimate is { } distinct)
                                {
                                    line += "\tdistinct=" + distinct.ToString("0.###", CultureInfo.InvariantCulture);
                                }

                                if (masked.RangeLow is { Length: > 0 })
                                {
                                    line += "\trange=" + masked.RangeLow + ".." + masked.RangeHigh;
                                }

                                if (masked.TopValues.Count > 0)
                                {
                                    line += "\ttop=" + string.Join(" | ", masked.TopValues);
                                }
                            }

                            Console.WriteLine(line);
                        }

                        return 0;
                    }

                case "sessions":
                case "locks":
                    {
                        var profile = BuildProfile(options);
                        var query = args[0] == "sessions"
                            ? DataSurf.Core.Diagnostics.SessionQueries.Sessions(profile.ProviderId)
                            : DataSurf.Core.Diagnostics.SessionQueries.Locks(profile.ProviderId);
                        if (query is null)
                        {
                            Console.Error.WriteLine(DataSurf.Core.Diagnostics.SessionQueries.Unsupported(
                                profile.ProviderId, args[0] == "sessions" ? "会话" : "锁"));
                            return 3;
                        }

                        await using var session = await host.OpenAsync(profile, cancellationToken);
                        var outcome = await new ExecutionPipeline(
                            profile.Environment,
                            connectionName: profile.Name,
                            sessionId: Guid.NewGuid().ToString("N")).RunAsync(session, query, cancellationToken);
                        WriteResult(outcome.Result, options.ContainsKey("json"));
                        return 0;
                    }

                case "perf":
                    return await RunPerfAsync(host, options, cancellationToken);

                case "settings":
                    {
                        // 只读：把当前生效的偏好（含策略覆盖）列出来，命令行不提供修改
                        var settings = DataSurf.Core.Settings.UiSettings.CreateDefault();
                        Console.WriteLine("path=" + DataSurf.Core.Connections.ConnectionStore.DefaultDirectory());
                        Console.WriteLine("language=" + settings.Language);
                        Console.WriteLine("theme=" + settings.ThemeMode);
                        Console.WriteLine("timeZone=" + (string.IsNullOrEmpty(settings.TimeZone) ? "system" : settings.TimeZone));
                        Console.WriteLine("defaultRowLimit=" + settings.DefaultRowLimit);
                        Console.WriteLine("connectTimeoutSeconds=" + settings.ConnectTimeoutSeconds);
                        Console.WriteLine("commandTimeoutSeconds=" + settings.CommandTimeoutSeconds);
                        Console.WriteLine("logLevel=" + settings.LogLevel);
                        Console.WriteLine("restoreSession=" + (settings.RestoreSession ? "true" : "false"));
                        Console.WriteLine("keymap=" + settings.Keymap);
                        Console.WriteLine("gridRowHeight=" + settings.GridRowHeight);
                        Console.WriteLine("gridFontSize=" + settings.GridFontSize);
                        Console.WriteLine("exportFormat=" + settings.ExportFormat);
                        Console.WriteLine("exportEncoding=" + settings.ExportEncoding);
                        return 0;
                    }

                case "status":
                    {
                        var profile = BuildProfile(options);
                        var metrics = DataSurf.Core.Diagnostics.ServerMetrics.For(profile.ProviderId);
                        if (!metrics.Supported)
                        {
                            Console.Error.WriteLine(metrics.UnsupportedReason);
                            return 3;
                        }

                        await using var session = await host.OpenAsync(profile, cancellationToken);
                        foreach (var metric in metrics.Metrics)
                        {
                            try
                            {
                                var result = await session.ExecuteAsync(metric.Sql, cancellationToken);
                                var value = result.Rows.Count == 0
                                    ? "无数据"
                                    : string.Join(" · ", result.Columns.Select((column, index) =>
                                        result.Columns.Count == 1 || column.Name == "_"
                                            ? Convert.ToString(result.Rows[0][index], System.Globalization.CultureInfo.InvariantCulture)
                                            : column.Name + " " + Convert.ToString(result.Rows[0][index], System.Globalization.CultureInfo.InvariantCulture)));
                                Console.WriteLine(metric.Label + ": " + value + "  来源 " + metric.Source);
                            }
                            catch (ProviderException error)
                            {
                                Console.WriteLine(metric.Label + ": 采集失败（" + error.Message + "）  来源 " + metric.Source);
                            }
                        }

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

                case "compare":
                    {
                        var leftName = options.GetValueOrDefault("left") ?? throw new ProviderException(
                            ProviderErrorKind.Unknown, "缺少 --left <已保存的连接名>");
                        var rightName = options.GetValueOrDefault("right") ?? throw new ProviderException(
                            ProviderErrorKind.Unknown, "缺少 --right <已保存的连接名>");
                        var store = DataSurf.Core.Connections.ConnectionStore.Default;
                        var leftProfile = store.ToProfile(leftName);
                        var rightProfile = store.ToProfile(rightName);
                        if (!leftProfile.ProviderId.Equals(rightProfile.ProviderId, StringComparison.OrdinalIgnoreCase))
                        {
                            throw new ProviderException(ProviderErrorKind.Unknown, "两侧 provider 不同，只能比较同一 provider");
                        }

                        await using var leftSession = await host.OpenAsync(leftProfile, cancellationToken);
                        await using var rightSession = await host.OpenAsync(rightProfile, cancellationToken);
                        var leftSnapshot = await DataSurf.Core.Schema.Diff.SchemaCompare.SnapshotAsync(leftSession, cancellationToken);
                        var rightSnapshot = await DataSurf.Core.Schema.Diff.SchemaCompare.SnapshotAsync(rightSession, cancellationToken);
                        var (differences, script) = DataSurf.Core.Schema.Diff.SchemaCompare.Compare(
                            leftSnapshot,
                            rightSnapshot,
                            leftProfile.ProviderId);
                        foreach (var difference in differences)
                        {
                            Console.WriteLine(difference.Direction + "\t" + difference.Schema + "." + difference.Object
                                              + "\t" + string.Join("；", difference.Details));
                        }

                        Console.WriteLine("COMPARE left=" + leftSnapshot.Count + " right=" + rightSnapshot.Count
                                          + " leftOnly=" + differences.Count(d => d.Direction == DataSurf.Core.Schema.Diff.SchemaDiffKind.LeftOnly)
                                          + " rightOnly=" + differences.Count(d => d.Direction == DataSurf.Core.Schema.Diff.SchemaDiffKind.RightOnly)
                                          + " changed=" + differences.Count(d => d.Direction == DataSurf.Core.Schema.Diff.SchemaDiffKind.Changed));
                        if (options.GetValueOrDefault("out") is { Length: > 0 } scriptPath)
                        {
                            await File.WriteAllTextAsync(scriptPath, script, cancellationToken);
                            Console.WriteLine("script=" + scriptPath + " bytes=" + System.Text.Encoding.UTF8.GetByteCount(script));
                        }

                        return 0;
                    }

                case "import":
                    {
                        var file = options.GetValueOrDefault("file") ?? throw new ProviderException(
                            ProviderErrorKind.Unknown, "缺少 --file <路径>");
                        var target = options.GetValueOrDefault("table") ?? throw new ProviderException(
                            ProviderErrorKind.Unknown, "缺少 --table <[schema.]表名>");
                        var parts = SplitTable(target);
                        var policy = (options.GetValueOrDefault("policy") ?? "abort").ToLowerInvariant() switch
                        {
                            "skip" => DataSurf.Core.Import.ImportPolicy.SkipAndRecord,
                            "tx" => DataSurf.Core.Import.ImportPolicy.SingleTransaction,
                            "abort" => DataSurf.Core.Import.ImportPolicy.Abort,
                            var other => throw new ProviderException(ProviderErrorKind.Unknown,
                                "未知 --policy " + other + "，可选 abort/skip/tx"),
                        };
                        var encoding = (options.GetValueOrDefault("encoding") ?? "utf-8").ToLowerInvariant() switch
                        {
                            "gb18030" or "gbk" => System.Text.Encoding.GetEncoding("GB18030"),
                            _ => System.Text.Encoding.UTF8,
                        };

                        var importProfile = BuildProfile(options);
                        await using var importSession = await host.OpenAsync(importProfile, cancellationToken);
                        if (importSession.ReadOnly)
                        {
                            throw new ProviderException(ProviderErrorKind.ReadOnlyViolation, "连接为只读，不能导入数据");
                        }

                        var columns = await importSession.GetColumnsAsync(parts.Schema, parts.Table, cancellationToken);
                        var headers = DataSurf.Core.Import.DataImporter.ReadHeaders(file, encoding).ToArray();
                        var mapping = new List<DataSurf.Core.Import.ImportColumn>();
                        if (options.GetValueOrDefault("map") is { Length: > 0 } mapText)
                        {
                            foreach (var pair in mapText.Split(',', StringSplitOptions.RemoveEmptyEntries))
                            {
                                var halves = pair.Split('=', 2);
                                var index = Array.FindIndex(headers, h => h.Equals(halves[0].Trim(), StringComparison.OrdinalIgnoreCase));
                                if (index < 0)
                                {
                                    throw new ProviderException(ProviderErrorKind.Unknown, "源列不存在：" + halves[0]);
                                }

                                mapping.Add(new DataSurf.Core.Import.ImportColumn(
                                    index,
                                    halves.Length == 2 && halves[1].Trim().Length > 0 ? halves[1].Trim() : null));
                            }
                        }
                        else
                        {
                            for (var i = 0; i < headers.Length; i++)
                            {
                                var match = columns.FirstOrDefault(c => c.Name.Equals(headers[i], StringComparison.OrdinalIgnoreCase));
                                mapping.Add(new DataSurf.Core.Import.ImportColumn(i, match?.Name));
                            }
                        }

                        var importEntry = AuditStore.Default.Begin(
                            "import",
                            importProfile.Name,
                            Guid.NewGuid().ToString("N"),
                            "import " + file + " → " + target,
                            viaAgent: false);
                        var report = await DataSurf.Core.Import.DataImporter.RunAsync(importSession,
                            importProfile.ProviderId,
                            file,
                            encoding,
                            new DataSurf.Core.Import.ImportOptions(
                                parts.Schema,
                                parts.Table,
                                mapping,
                                policy,
                                encoding),
                            columns,
                            new Progress<long>(committed => Console.WriteLine("progress=" + committed)),
                            cancellationToken);
                        AuditStore.Default.Complete(
                            importEntry,
                            report.Succeeded,
                            report.Succeeded + report.Failed,
                            report.Failed == 0 && !report.Cancelled ? "ok" : "error",
                            "skipped=" + report.Skipped);
                        Console.WriteLine(
                            "IMPORT=OK succeeded=" + report.Succeeded + " skipped=" + report.Skipped
                            + " failed=" + report.Failed + " cancelled=" + report.Cancelled);
                        if (options.GetValueOrDefault("report") is { Length: > 0 } reportPath)
                        {
                            await File.WriteAllTextAsync(reportPath, report.ToCsv(), cancellationToken);
                            Console.WriteLine("report=" + reportPath);
                        }

                        return report.Failed == 0 && !report.Cancelled ? 0 : 1;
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

                case "script":
                    {
                        var sql = await ReadSqlAsync(options, cancellationToken);
                        if (sql is null)
                        {
                            return 2;
                        }

                        var scriptProfile = BuildProfile(options);
                        await using var scriptSession = await host.OpenAsync(scriptProfile, cancellationToken);
                        var scriptPipeline = new ExecutionPipeline(
                            scriptProfile.Environment,
                            options.ContainsKey("allow-dangerous"),
                            AuditStore.Default,
                            scriptProfile.Name,
                            Guid.NewGuid().ToString("N"));
                        var inTransaction = options.ContainsKey("tx");
                        if (inTransaction)
                        {
                            await scriptSession.BeginAsync(cancellationToken);
                        }

                        try
                        {
                            var outcomes = await scriptPipeline.RunScriptAsync(scriptSession, sql, cancellationToken);
                            if (inTransaction)
                            {
                                await scriptSession.CommitAsync(cancellationToken);
                            }

                            foreach (var outcome in outcomes)
                            {
                                Console.WriteLine("--- " + outcome.Statement.Replace("\n", " ", StringComparison.Ordinal) + " → "
                                    + (outcome.Result.Columns.Count == 0
                                        ? "affected=" + outcome.Result.AffectedRows
                                        : "rows=" + outcome.Result.Rows.Count));
                            }

                            Console.WriteLine("statements=" + outcomes.Count + " tx=" + (inTransaction ? "committed" : "off"));
                            return 0;
                        }
                        catch
                        {
                            if (inTransaction && scriptSession.InTransaction)
                            {
                                await scriptSession.RollbackAsync(CancellationToken.None);
                            }

                            throw;
                        }
                    }

                case "connections":
                    {
                        var store = DataSurf.Core.Connections.ConnectionStore.Default;
                        var action = options.GetValueOrDefault("action") ?? (args.Length > 1 ? args[1].ToLowerInvariant() : "list");
                        switch (action)
                        {
                            case "add":
                                return AddConnection(store, options);
                            case "remove":
                                {
                                    var name = options.GetValueOrDefault("name");
                                    if (string.IsNullOrWhiteSpace(name))
                                    {
                                        Console.Error.WriteLine("缺少 --name");
                                        return 2;
                                    }

                                    Console.WriteLine(store.Remove(name) ? "REMOVED " + name : "NOT_FOUND " + name);
                                    return 0;
                                }

                            default:
                                foreach (var item in store.List())
                                {
                                    Console.WriteLine(item.Name + "\t" + item.ProviderId + "\t" + (item.Environment ?? "-")
                                        + "\t" + (item.ReadOnly ? "readonly" : "readwrite")
                                        + "\t" + (item.AllowAgent ? "agent-on" : "agent-off")
                                        + "\t" + (item.HasSecret ? "secret" : "no-secret")
                                        + "\t" + (item.TimeZone ?? "-")
                                        + "\t" + item.ConnectionString);
                                }

                                var secretStore = DataSurf.Core.Connections.ConnectionStore.Default.SecretStore;
                                var secretBackend = secretStore.Kind switch
                                {
                                    DataSurf.Core.Connections.Secrets.SecretStoreKind.Dpapi => "dpapi",
                                    DataSurf.Core.Connections.Secrets.SecretStoreKind.Keychain => "keychain",
                                    DataSurf.Core.Connections.Secrets.SecretStoreKind.SecretService => "secret-service",
                                    _ => "unavailable",
                                };
                                Console.WriteLine("encrypted=" + secretBackend);
                                return 0;
                        }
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

                case "diagnostics":
                    {
                        var target = options.GetValueOrDefault("out");
                        if (string.IsNullOrWhiteSpace(target))
                        {
                            Console.Error.WriteLine("缺少 --out <path>");
                            return 2;
                        }

                        var package = new DataSurf.Core.Diagnostics.DiagnosticsOptions(
                            IncludeLogs: !options.ContainsKey("no-logs"),
                            IncludeConnections: !options.ContainsKey("no-connections"),
                            IncludeSettings: !options.ContainsKey("no-settings"),
                            IncludeLocalStore: !options.ContainsKey("no-local-store"),
                            IncludeStatements: options.ContainsKey("with-statements"));
                        var result = DataSurf.Core.Diagnostics.DiagnosticsPackage.Export(
                            Path.GetFullPath(target),
                            package,
                            "cli");
                        Console.WriteLine("DIAGNOSTICS OK path=" + result.Path + " bytes=" + result.Bytes + " items=" + result.Items.Count);
                        foreach (var item in result.Items)
                        {
                            Console.WriteLine("  " + item);
                        }

                        return 0;
                    }

                case "intent":
                    {
                        var kind = (options.GetValueOrDefault("kind") ?? "draft").ToLowerInvariant();
                        var source = options.GetValueOrDefault("source") ?? "cli";
                        var payload = options.GetValueOrDefault("payload");
                        if (string.IsNullOrWhiteSpace(payload))
                        {
                            var sql = options.GetValueOrDefault("sql");
                            if (string.IsNullOrWhiteSpace(sql) && options.GetValueOrDefault("file") is { } intentFile)
                            {
                                sql = await File.ReadAllTextAsync(intentFile, cancellationToken);
                            }

                            payload = kind switch
                            {
                                "draft" => DataSurf.Workspace.IntentChannel.Payload(
                                    ("title", options.GetValueOrDefault("title") ?? "CLI 草稿"),
                                    ("sql", sql ?? string.Empty)),
                                "tip" => DataSurf.Workspace.IntentChannel.Payload(
                                    ("text", options.GetValueOrDefault("text") ?? sql ?? string.Empty)),
                                "focus" => DataSurf.Workspace.IntentChannel.Payload(
                                    ("schema", options.GetValueOrDefault("schema") ?? "public"),
                                    ("table", options.GetValueOrDefault("table") ?? string.Empty)),
                                _ => null,
                            };
                        }

                        if (payload is null)
                        {
                            Console.Error.WriteLine("缺少 --payload 或对应的 --sql/--text/--table");
                            return 2;
                        }

                        var reply = await DataSurf.Workspace.IntentChannel.PublishAsync(
                            new DataSurf.Workspace.AgentIntent(kind, payload, source),
                            cancellationToken);
                        Console.WriteLine("INTENT " + reply);
                        return reply.StartsWith("OK", StringComparison.Ordinal) ? 0 : 1;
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
        if (options.GetValueOrDefault("saved") is { Length: > 0 } saved)
        {
            var stored = DataSurf.Core.Connections.ConnectionStore.Default.ToProfile(
                saved,
                options.GetValueOrDefault("password"),
                options.ContainsKey("readonly") ? true : null);
            if (!stored.AllowAgent)
            {
                throw new ProviderException(ProviderErrorKind.Unknown, "该连接未允许智能体访问，已拒绝请求：" + saved);
            }
            return stored with
            {
                Tunnel = options.GetValueOrDefault("ssh-host") is { Length: > 0 } savedSshHost
                    ? new SshTunnelOptions(
                        savedSshHost,
                        options.TryGetValue("ssh-port", out var rawSavedPort) && int.TryParse(rawSavedPort, out var savedPort) ? savedPort : 22,
                        options.GetValueOrDefault("ssh-user"),
                        options.GetValueOrDefault("ssh-password"),
                        options.GetValueOrDefault("ssh-key"),
                        options.GetValueOrDefault("ssh-key-pass"),
                        options.ContainsKey("ssh-fingerprint-ok"),
                        options.GetValueOrDefault("ssh-fingerprint"),
                        options.GetValueOrDefault("ssh-otp"))
                    : stored.Tunnel,
            };
        }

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
                options.GetValueOrDefault("ssh-fingerprint"),
                options.GetValueOrDefault("ssh-otp"));
        }

        return new ConnectionProfile(
            provider,
            options.GetValueOrDefault("name") ?? provider,
            connectionString,
            options.ContainsKey("readonly"),
            options.GetValueOrDefault("env"),
            tunnel,
            ConnectTimeoutSeconds: int.TryParse(options.GetValueOrDefault("connect-timeout"), out var directConnect) ? directConnect : null,
            CommandTimeoutSeconds: int.TryParse(options.GetValueOrDefault("command-timeout"), out var directCommand) ? directCommand : null);
    }

    /// <summary>按连接覆盖或全局默认的命令超时执行；0 表示不限。</summary>
    private static async Task<DataSurf.Core.ExecutionOutcome> RunWithTimeoutAsync(
        ConnectionProfile profile,
        Func<CancellationToken, Task<DataSurf.Core.ExecutionOutcome>> run,
        CancellationToken cancellationToken)
    {
        var seconds = profile.CommandTimeoutSeconds
                      ?? DataSurf.Core.Settings.UiSettings.CreateDefault().CommandTimeoutSeconds;
        if (seconds <= 0)
        {
            return await run(cancellationToken);
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            return await run(linked.Token);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new ProviderException(ProviderErrorKind.Unknown, "查询超过 " + seconds + " 秒，已按连接的命令超时取消");
        }
        catch (ProviderException ex) when (timeout.IsCancellationRequested
                                          && !cancellationToken.IsCancellationRequested
                                          && ex.Kind == ProviderErrorKind.Cancelled)
        {
            throw new ProviderException(ProviderErrorKind.Unknown, "查询超过 " + seconds + " 秒，已按连接的命令超时取消", ex);
        }
    }

    private static int AddConnection(DataSurf.Core.Connections.ConnectionStore store, Dictionary<string, string> options)
    {
        var name = options.GetValueOrDefault("name");
        var provider = options.GetValueOrDefault("provider");
        var connectionString = options.GetValueOrDefault("conn");
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(connectionString))
        {
            Console.Error.WriteLine("缺少 --name 或 --provider 或 --conn");
            return 2;
        }

        SshTunnelOptions? tunnel = null;
        if (options.GetValueOrDefault("ssh-host") is { Length: > 0 } sshHost)
        {
            tunnel = new SshTunnelOptions(
                sshHost,
                options.TryGetValue("ssh-port", out var rawPort) && int.TryParse(rawPort, out var port) ? port : 22,
                options.GetValueOrDefault("ssh-user"),
                null,
                options.GetValueOrDefault("ssh-key"),
                options.GetValueOrDefault("ssh-key-pass"),
                options.ContainsKey("ssh-fingerprint-ok"));
        }

        var allowAgent = options.GetValueOrDefault("allow-agent") is not ("false" or "0" or "no");
        int? connectTimeout = int.TryParse(options.GetValueOrDefault("connect-timeout"), out var parsedConnectTimeout) ? parsedConnectTimeout : null;
        int? commandTimeout = int.TryParse(options.GetValueOrDefault("command-timeout"), out var parsedCommandTimeout) ? parsedCommandTimeout : null;
        var saved = store.Save(
            new SavedConnection(name, name, provider, connectionString, options.GetValueOrDefault("env") ?? options.GetValueOrDefault("environment"), options.ContainsKey("readonly"), tunnel, AllowAgent: allowAgent, ConnectTimeoutSeconds: connectTimeout, CommandTimeoutSeconds: commandTimeout, TimeZone: options.GetValueOrDefault("timezone")),
            options.GetValueOrDefault("password"),
            options.GetValueOrDefault("ssh-password"));

        Console.WriteLine("SAVED " + saved.Name + " id=" + saved.Id + " secret=" + (saved.HasSecret ? "yes" : "no") + " allowAgent=" + allowAgent);
        return 0;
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

    /// <summary>--params 的解析：分号分隔、等号分键值，值写 null 表示 SQL NULL。</summary>
    private static IReadOnlyList<DataSurf.Sql.Structure.ParameterInput> ParseParameters(string text) =>
        text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(static part => part.Split('=', 2))
            .Where(static pair => pair.Length == 2 && pair[0].Length > 0)
            .Select(static pair => new DataSurf.Sql.Structure.ParameterInput(
                pair[0],
                pair[1],
                string.Equals(pair[1], "null", StringComparison.OrdinalIgnoreCase)))
            .ToArray();

    private static void PrintUsage()
    {
        Console.WriteLine("DataSurf CLI");
        Console.WriteLine("  providers");
        Console.WriteLine("  settings");
        Console.WriteLine("  ping    --provider <id> --conn <connection-string>");
        Console.WriteLine("  query   --provider <id> --conn <string> (--sql <text> | --file <path>) [--json] [--readonly]");
        Console.WriteLine("  tables  --provider <id> --conn <string> [--schema <name>]");
        Console.WriteLine("  outline (--sql <text> | --file <path>)");
        Console.WriteLine("  params  (--sql <text> | --file <path>)");
        Console.WriteLine("  update  --provider <id> --conn <string> --table [schema.]table --key \"id=1\" --set \"name=alice2;status=null\"");
        Console.WriteLine("  script  --provider <id> --conn <string> (--sql <text> | --file <path>) [--tx] [--allow-dangerous]");
        Console.WriteLine("  query   ... [--out <file>] [--format csv|json|insert] [--table <name>] [--params \"k=v;n=2\"]");
        Console.WriteLine("  explain --provider <id> --conn <string> (--sql <text> | --file <path>)");
        Console.WriteLine("  definition --provider <id> --conn <string> --table [schema.]<name>");
        Console.WriteLine("  sessions | locks --provider <id> --conn <string>   (目前仅 PostgreSQL)");
        Console.WriteLine("  connections [list] | connections add --name <n> --provider <id> --conn <string> [--password <p>] [--env production] [--readonly]");
        Console.WriteLine("              connections remove --name <n>");
        Console.WriteLine("  任何连接类命令都可以用 --saved <name> 代替 --provider/--conn");
        Console.WriteLine("  intent  --kind draft|tip|focus [--sql <text> | --file <path>] [--title <t>] [--text <t>] [--schema <s> --table <t>] [--source <s>]");
        Console.WriteLine("          把意图送到正在运行的界面；界面没起来会返回失败原因和退出码 1");
        Console.WriteLine("  diagnostics --out <zip> [--with-statements] [--no-logs] [--no-connections] [--no-settings] [--no-local-store]");
        Console.WriteLine("          导出诊断包；默认不含语句原文，--with-statements 才附最近 20 条");
        Console.WriteLine("  tunnel  --ssh-host <host> [--ssh-port 22] --ssh-user <u> (--ssh-password <p> | --ssh-key <path>)");
        Console.WriteLine("          --provider <id> --conn <string> [--ssh-fingerprint-ok] [--sql <text>] 建立隧道并查询");
    }
}
