using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using Avalonia;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;
using DataSurf.Core.Editing;
using DataSurf.Core.Export;
using DataSurf.Core.Results;
using DataSurf.Core.Sql;
using DataSurf.Core.Values;

namespace DataSurf.Desktop.SelfChecks.Grid;

/// <summary>
/// DATAEDIT-ADV 无人值守自检：值编辑器口径、批量修改、转置视图、选区聚合、跨库搬迁计划、三格式导出。
/// 离线只跑纯逻辑与界面接线；真实四库 DML 读写回查需要探针库在线，由在线分支补证据。
/// </summary>
internal static class DataEditAdvSelfCheck
{
    private const string ProbeName = "ds_dataedit_adv";

    internal static async Task RunAsync(ShellWindow window)
    {
        if (Environment.GetEnvironmentVariable("DS_UI_DATAEDIT") != "1")
        {
            return;
        }

        var passed = 0;
        var detail = new List<string>();
        try
        {
            var grid = window.CurrentGridForTest;
            var sample = BuildSample();
            if (grid is not null)
            {
                grid.SetResult(sample);
            }

            // 1. 值编辑器：NULL 回写、日期/布尔/二进制分类。
            var valueNull = 0;
            if (grid is not null)
            {
                grid.SetCellValue(0, 1, null);
                var pending = grid.PendingEdits().ToArray();
                if (pending.Length > 0 && pending[0].Cells.TryGetValue(1, out var nullValue) && nullValue is null)
                {
                    valueNull = 1;
                }
            }

            var dateKind = ValueRules.Classify("date") == ValueShape.Date ? 1 : 0;
            var boolKind = ValueRules.Classify("boolean") == ValueShape.Boolean ? 1 : 0;
            var binaryKind = ValueRules.Classify("bytea") == ValueShape.Binary ? 1 : 0;
            passed += valueNull + dateKind + boolKind + binaryKind;
            detail.Add("editor_null=" + valueNull + " date=" + dateKind + " bool=" + boolKind + " binary=" + binaryKind);

            // 2. 批量修改：四种口径都生成改动清单。
            var bulk = 0;
            if (grid is not null)
            {
                var setNull = grid.ApplyBulkEditForTest(BulkEditMode.SetNull, null, 1);
                var setValue = grid.ApplyBulkEditForTest(BulkEditMode.SetValue, "x", 1);
                var increment = grid.ApplyBulkEditForTest(BulkEditMode.IncrementFill, 1m, 0);
                var copy = grid.ApplyBulkEditForTest(BulkEditMode.CopyToColumn, 0, 1);
                if (setNull.Changed == 5 && setValue.Changed == 5 && increment.Changed == 5 && copy.Changed == 5)
                {
                    bulk = 1;
                }

                detail.Add("bulk changes null=" + setNull.Changed + " value=" + setValue.Changed
                           + " incr=" + increment.Changed + " copy=" + copy.Changed);
            }

            passed += bulk;

            // 3. 转置视图：行列互换、列名成首列、可还原。
            var transpose = 0;
            if (grid is not null)
            {
                grid.ToggleTranspose();
                var transposedColumns = grid.ColumnCount;
                var transposedRows = grid.VisibleRowCount;
                var firstHeader = grid.ColumnNames.FirstOrDefault() ?? string.Empty;
                grid.ToggleTranspose();
                var restoredColumns = grid.ColumnCount;
                var restoredRows = grid.VisibleRowCount;
                if (grid.IsTransposed == false && transposedColumns == 6 && transposedRows == 5
                    && firstHeader == TransposeMatrix.LabelHeader && restoredColumns == 5 && restoredRows == 5)
                {
                    transpose = 1;
                }

                detail.Add("transpose " + transposedRows + "x" + transposedColumns + " header=" + firstHeader
                           + " restored=" + restoredColumns + "x" + restoredRows);
            }

            passed += transpose;

            // 4. 聚合条：计数/求和/均值/最小/最大；NULL 不计入均值分母。
            var aggregate = 0;
            if (grid is not null)
            {
                var stats = grid.AggregateForColumn(0);
                if (stats.Count == 5 && stats.Sum == 15m && stats.Average == 3.0
                    && stats.Minimum is 1L && stats.Maximum is 5L)
                {
                    aggregate = 1;
                }

                detail.Add("aggregate count=" + stats.Count + " nonnull=" + stats.NonNull
                           + " sum=" + stats.Sum + " avg=" + stats.Average
                           + " min=" + stats.Minimum + " max=" + stats.Maximum);
            }

            passed += aggregate;

            detail.Add(TransposePerf());

            // 5. 跨库复制计划：列映射 + 500 行/批；执行器在线分支再真跑。
            var copyRows = 0;
            var copyDetail = CopyPlannerCheck(out var batchInfo);
            detail.Add(copyDetail);
            if (batchInfo.Batches > 0 && batchInfo.LastBatch <= TableCopyPlanner.BatchSize)
            {
                copyRows = batchInfo.Total;
            }

            passed += copyRows > 0 ? 1 : 0;

            // 6. 导出 CSV / JSON / XLSX，落盘并校验可打开口径。
            var export = ExportCheck(sample, detail);
            passed += export.CsvOk + export.JsonOk + export.XlsxOk;

            // 在线四库互搬：PG→MySQL→MSSQL→SQLite→PG，各 1000 行 + 抽样回查。
            await RunReplicationAsync(detail);

            var copyRowsText = copyRows > 0 ? copyRows.ToString() : "0";
            Console.WriteLine("DATAEDIT value_null=" + valueNull + " date=" + dateKind + " bool=" + boolKind
                              + " bulk_=" + bulk + " transpose=" + transpose + " aggregate=" + aggregate
                              + " copy_rows=" + copyRowsText
                              + " export_csv=" + export.CsvOk + "/json=" + export.JsonOk + "/xlsx=" + export.XlsxOk
                              + " checked=" + passed);
            foreach (var line in detail)
            {
                Console.WriteLine("DATAEDIT " + line);
            }

            await CaptureShotsAsync(window, grid);
        }
        catch (Exception ex)
        {
            Console.WriteLine("DATAEDIT_ERR=" + ex.GetType().Name + ":" + ex.Message);
        }
    }

    private static string TransposePerf()
    {
        var columns = Enumerable.Range(0, 10)
            .Select(index => new ColumnInfo("c" + index, "text", true, index))
            .ToArray();
        var rows = Enumerable.Range(0, 1000)
            .Select(row => Enumerable.Range(0, 10).Select(column => (object?)(row * 10 + column)).ToArray())
            .ToArray();

        var stopwatch = Stopwatch.StartNew();
        var matrix = TransposeMatrix.Transpose(columns, rows);
        var headers = TransposeMatrix.Headers(columns, rows.Length);
        stopwatch.Stop();
        return "transpose perf 10x1000 matrix=" + matrix.Count + "x" + matrix[0].Count
               + " headers=" + headers.Count + " ms=" + stopwatch.Elapsed.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture);
    }

    private static QueryResult BuildSample()
    {
        var columns = new[]
        {
            new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true),
            new ColumnInfo("name", "text", true, 1),
            new ColumnInfo("active", "boolean", true, 2),
            new ColumnInfo("born", "date", true, 3),
            new ColumnInfo("payload", "bytea", true, 4),
        };
        var rows = new List<object?[]>
        {
            new object?[] { 1L, "alpha", true, new DateTime(2024, 1, 1), new byte[] { 1, 2, 3 } },
            new object?[] { 2L, string.Empty, false, new DateTime(2024, 2, 1), null },
            new object?[] { 3L, "beta", null, null, new byte[] { 9 } },
            new object?[] { 4L, null, true, new DateTime(2024, 4, 1), new byte[] { 4, 5 } },
            new object?[] { 5L, "gamma", false, new DateTime(2024, 5, 1), null },
        };
        return new QueryResult(columns, rows, rows.Count, TimeSpan.FromMilliseconds(12), "自检样本");
    }

    private static string CopyPlannerCheck(out (int Total, int Batches, int LastBatch) batchInfo)
    {
        var sourceColumns = new[]
        {
            new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true),
            new ColumnInfo("name", "text", true, 1),
            new ColumnInfo("note", "varchar(50)", true, 2),
        };
        var targetColumns = new[]
        {
            new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true),
            new ColumnInfo("name", "text", true, 1),
            new ColumnInfo("extra", "text", true, 2),
        };
        var rows = new List<object?[]>();
        for (var index = 0; index < 1001; index++)
        {
            rows.Add(new object?[] { (long)index, "row" + index, "src" + index });
        }

        var mappings = TableCopyPlanner.Map(sourceColumns, targetColumns);
        var batches = TableCopyPlanner.PlanInserts("public", ProbeName, mappings, rows, SqlDialect.Postgres);
        batchInfo = (rows.Count, batches.Count, batches[^1].RowCount);
        var skipped = mappings.Count(static mapping => mapping.Status == ColumnCompatibility.Incompatible);
        var warned = mappings.Count(static mapping => mapping.Status == ColumnCompatibility.WarnConvert);
        return "copy plan rows=" + rows.Count + " batches=" + batches.Count
               + " last=" + batches[^1].RowCount + " skipped=" + skipped + " warned=" + warned;
    }

    private static (int CsvOk, int JsonOk, int XlsxOk) ExportCheck(QueryResult sample, List<string> detail)
    {
        var dir = Environment.GetEnvironmentVariable("DS_UI_DATAEDIT_EXPORT_DIR");
        if (string.IsNullOrWhiteSpace(dir))
        {
            dir = Path.Combine(Path.GetTempPath(), "ds-dataedit-export");
        }

        Directory.CreateDirectory(dir);
        var csvPath = Path.Combine(dir, "dataedit-sample.csv");
        var jsonPath = Path.Combine(dir, "dataedit-sample.json");
        var xlsxPath = Path.Combine(dir, "dataedit-sample.xlsx");

        var csv = ResultWriter.ToCsv(sample);
        File.WriteAllText(csvPath, csv);
        var csvOk = csv.StartsWith("id,name,active,born,payload", StringComparison.Ordinal) ? 1 : 0;

        var json = ResultWriter.ToJson(sample);
        File.WriteAllText(jsonPath, json);
        var jsonOk = 0;
        try
        {
            using var document = JsonDocument.Parse(json);
            jsonOk = document.RootElement.GetProperty("rows").GetArrayLength() == sample.Rows.Count ? 1 : 0;
        }
        catch (JsonException)
        {
            jsonOk = 0;
        }

        var bytes = ExcelResultWriter.ToBytes(sample);
        File.WriteAllBytes(xlsxPath, bytes);
        var xlsxOk = 0;
        if (bytes.Length > 4 && bytes[0] == (byte)'P' && bytes[1] == (byte)'K')
        {
            try
            {
                using var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
                xlsxOk = archive.Entries.Count >= 5 ? 1 : 0;
            }
            catch (InvalidDataException)
            {
                xlsxOk = 0;
            }
        }

        detail.Add("export csv=" + new FileInfo(csvPath).Length + "B json=" + new FileInfo(jsonPath).Length
                   + "B xlsx=" + new FileInfo(xlsxPath).Length + "B");
        detail.Add("export paths=" + csvPath + " | " + jsonPath + " | " + xlsxPath);
        return (csvOk, jsonOk, xlsxOk);
    }

    private static async Task RunReplicationAsync(List<string> detail)
    {
        if (Environment.GetEnvironmentVariable("DS_UI_DATAEDIT_REPL") != "1" || DataSurf.Desktop.App.Host is null)
        {
            return;
        }

        var ct = CancellationToken.None;
        var sqlitePath = Path.Combine(Path.GetTempPath(), "datasurf-repl-probe.db");
        var profiles = new Dictionary<string, (string Id, string Name, string Conn)>
        {
            ["pg"] = ("postgres", "PostgreSQL 探针",
                "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe"),
            ["mysql"] = ("mysql", "MySQL 探针",
                "Host=10.0.0.10;Port=33306;Username=root;Password=88888888;Database=datasurf_probe"),
            ["mssql"] = ("sqlserver", "SQL Server 探针",
                "Server=10.0.0.10,31433;User ID=sa;Password=DataSurf2026x;Database=datasurf_probe;TrustServerCertificate=True;Encrypt=Optional"),
            ["sqlite"] = ("sqlite", "SQLite 临时库", "Data Source=" + sqlitePath),
        };

        IDbSession? pg = null;
        IDbSession? mysql = null;
        IDbSession? mssql = null;
        IDbSession? sqlite = null;
        try
        {
            pg = await OpenProbeAsync(profiles["pg"], ct);
            mysql = await OpenProbeAsync(profiles["mysql"], ct);
            mssql = await OpenProbeAsync(profiles["mssql"], ct);
            sqlite = await OpenProbeAsync(profiles["sqlite"], ct);

            foreach (var session in new[] { pg, mysql, mssql, sqlite })
            {
                foreach (var stale in new[] { "ds_repl_mysql", "ds_repl_mssql", "ds_repl_sqlite", "ds_repl_pgback" })
                {
                    await session.ExecuteAsync("drop table if exists " + stale, ct);
                }
            }

            await SeedSourceAsync(pg, "public", "ds_repl_src", 1000, ct);

            var steps = new (string From, string To, IDbSession Src, string SrcTable, IDbSession Dst, string DstTable)[]
            {
                ("pg", "mysql", pg, "ds_repl_src", mysql, "ds_repl_mysql"),
                ("mysql", "mssql", mysql, "ds_repl_mysql", mssql, "ds_repl_mssql"),
                ("mssql", "sqlite", mssql, "ds_repl_mssql", sqlite, "ds_repl_sqlite"),
                ("sqlite", "pg", sqlite, "ds_repl_sqlite", pg, "ds_repl_pgback"),
            };

            foreach (var step in steps)
            {
                var result = await TableCopyReplication.ReplicateAsync(
                    step.Src, step.SrcTable, step.Dst, step.DstTable, 1000, ct);
                var skipped = string.Join(",", result.SkippedColumns);
                var line = step.From + "->" + step.To + " rows=" + result.TargetRows
                           + " sample_match=" + result.SampleMatched + "/" + result.SampleChecked
                           + " skipped=[" + skipped + "] ok=" + (result.Ok ? 1 : 0);
                if (!string.IsNullOrEmpty(result.Error))
                {
                    line += " err=" + result.Error;
                }

                Console.WriteLine("REPL " + line);
                detail.Add(line);
            }

            await RunEdgeCaseChecksAsync(pg, mysql, mssql, sqlite, detail, ct);
        }
        catch (Exception ex)
        {
            Console.WriteLine("REPL_ERR=" + ex.GetType().Name + ":" + ex.Message);
            detail.Add("repl error=" + ex.Message);
        }
        finally
        {
            foreach (var session in new[] { pg, mysql, mssql, sqlite })
            {
                if (session is not null)
                {
                    await session.DisposeAsync();
                }
            }
        }
    }

    private static Task<IDbSession> OpenProbeAsync((string Id, string Name, string Conn) profile, CancellationToken ct) =>
        DataSurf.Desktop.App.Host!.OpenAsync(new ConnectionProfile(profile.Id, profile.Name, profile.Conn), ct);

    private static async Task SeedSourceAsync(
        IDbSession session,
        string schema,
        string table,
        int count,
        CancellationToken ct)
    {
        var dialect = CopyAsSql.FromProviderId(session.Descriptor.Id);
        var qualified = UpdatePlanner.Qualified(schema, table, dialect);
        await session.ExecuteAsync("drop table if exists " + qualified, ct);
        await session.ExecuteAsync(
            "create table " + qualified + "(id bigint primary key, name text, active text, born text, payload text)", ct);

        var columns = new[]
        {
            new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true),
            new ColumnInfo("name", "text", true, 1),
            new ColumnInfo("active", "text", true, 2),
            new ColumnInfo("born", "text", true, 3),
            new ColumnInfo("payload", "text", true, 4),
        };
        var rows = Enumerable.Range(1, count).Select(index => new object?[]
        {
            (long)index,
            "row-" + index,
            index % 2 == 0 ? "true" : "false",
            new DateTime(2024, 1, 1).AddDays(index).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            "payload-" + index,
        }).ToList();

        var mappings = TableCopyPlanner.Map(columns, columns);
        await TableCopyExecutor.ExecuteAsync(session, schema, table, mappings, rows, SqlParameterStyle.Named, null, ct);
    }

    private static async Task RunEdgeCaseChecksAsync(
        IDbSession pg,
        IDbSession mysql,
        IDbSession mssql,
        IDbSession sqlite,
        List<string> detail,
        CancellationToken ct)
    {
        // D7：SQL Server 默认容器必须解析到 dbo。
        var mssqlContainers = (await mssql.GetContainersAsync(ct))
            .Select(static container => container.Name)
            .ToList();
        var mssqlDefault = TableCopyReplication.ResolveDefaultContainer(SqlDialect.SqlServer, mssqlContainers, null);
        var d7Ok = mssqlDefault.Equals("dbo", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        var d7Line = "D7 mssql_default_container=" + mssqlDefault + " ok=" + d7Ok;
        Console.WriteLine(d7Line);
        detail.Add(d7Line);

        // D6a：PostgreSQL 非默认 schema probe2。
        await pg.ExecuteAsync("create schema if not exists probe2", ct);
        await SeedSourceAsync(pg, "probe2", "ds_repl_pg2", 20, ct);
        var pg2Mysql = await TableCopyReplication.ReplicateAsync(
            pg, "ds_repl_pg2", mysql, "ds_repl_mysql2", 20, ct, truncateTarget: true);
        ReportEdge("pg(probe2)->mysql", pg2Mysql, detail);

        // D6b：SQL Server 非默认 schema probe2。
        try
        {
            await mssql.ExecuteAsync("create schema probe2", ct);
        }
        catch (Exception)
        {
            // schema 已存在时忽略。
        }

        await SeedSourceAsync(mssql, "probe2", "ds_repl_mssql2", 20, ct);
        var mssql2Sqlite = await TableCopyReplication.ReplicateAsync(
            mssql, "ds_repl_mssql2", sqlite, "ds_repl_sqlite2", 20, ct, truncateTarget: true);
        ReportEdge("mssql(probe2)->sqlite", mssql2Sqlite, detail);

        // D6c：MySQL 另一 database（单独开连接绑定 datasurf_probe2）。
        await mysql.ExecuteAsync("create database if not exists datasurf_probe2", ct);
        var mysql2Profile = new ConnectionProfile("mysql", "MySQL 探针2",
            "Host=10.0.0.10;Port=33306;Username=root;Password=88888888;Database=datasurf_probe2");
        await using var mysql2 = await DataSurf.Desktop.App.Host!.OpenAsync(mysql2Profile, ct);
        await SeedSourceAsync(mysql2, "datasurf_probe2", "ds_repl_mysql2", 20, ct);
        var mysql2Pg = await TableCopyReplication.ReplicateAsync(
            mysql2, "ds_repl_mysql2", pg, "ds_repl_pgback2", 20, ct, truncateTarget: true);
        ReportEdge("mysql(datasurf_probe2)->pg", mysql2Pg, detail);

        // D8：目标预置 3 行；预置行主键抬到高位，避免与源 1..10 冲突。
        await SeedSourceAsync(sqlite, "main", "ds_repl_trunc", 3, ct);
        var truncQualified = UpdatePlanner.Qualified("main", "ds_repl_trunc", SqlDialect.Sqlite);
        await sqlite.ExecuteAsync("update " + truncQualified + " set id = id + 9000", ct);

        var keep = await TableCopyReplication.ReplicateAsync(
            pg, "ds_repl_src", sqlite, "ds_repl_trunc", 10, ct, truncateTarget: false);
        var keepOk = keep.TargetRows == 13 ? 1 : 0;
        var keepLine = "D8 non-truncate target=" + keep.TargetRows + " expect=13 ok=" + keepOk;
        if (!string.IsNullOrEmpty(keep.Error))
        {
            keepLine += " err=" + keep.Error;
        }

        Console.WriteLine(keepLine);
        detail.Add(keepLine);

        var truncate = await TableCopyReplication.ReplicateAsync(
            pg, "ds_repl_src", sqlite, "ds_repl_trunc", 10, ct, truncateTarget: true);
        var truncateOk = truncate.TargetRows == 10 ? 1 : 0;
        var truncateLine = "D8 truncate target=" + truncate.TargetRows + " expect=10 ok=" + truncateOk;
        Console.WriteLine(truncateLine);
        detail.Add(truncateLine);
    }

    private static void ReportEdge(string tag, ReplicationResult result, List<string> detail)
    {
        var line = tag + " rows=" + result.TargetRows
                   + " sample=" + result.SampleMatched + "/" + result.SampleChecked
                   + " skipped=[" + string.Join(",", result.SkippedColumns) + "]"
                   + " ok=" + (result.Ok ? 1 : 0);
        if (!string.IsNullOrEmpty(result.Error))
        {
            line += " err=" + result.Error;
        }

        Console.WriteLine("D6 " + line);
        detail.Add("D6 " + line);
    }

    private static async Task CaptureShotsAsync(ShellWindow window, ResultGridView? grid)
    {
        var shotDir = Environment.GetEnvironmentVariable("DS_UI_DATAEDIT_SHOT");
        if (string.IsNullOrWhiteSpace(shotDir) || grid is null)
        {
            return;
        }

        Directory.CreateDirectory(shotDir);
        window.Width = 1280;
        window.Height = 800;
        await Task.Delay(300);

        var stages = new (string Name, System.Action Action)[]
        {
            ("normal", () => { }),
            ("transpose", () => grid.ToggleTranspose()),
            ("bulk", () =>
            {
                grid.ToggleTranspose();
                grid.ApplyBulkEditForTest(BulkEditMode.SetValue, "shot", 1);
            }),
            ("aggregate", () => { }),
        };

        var index = 0;
        foreach (var stage in stages)
        {
            stage.Action();
            await Task.Delay(300);
            var path = Path.Combine(shotDir, "dataedit-" + index + "-" + stage.Name + ".png");
            try
            {
                using var bitmap = new RenderTargetBitmap(new PixelSize(1280, 800), new Vector(96, 96));
                bitmap.Render(window);
                bitmap.Save(path, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + path + " 1280x800 dataedit-" + stage.Name);
            }
            catch (Exception ex)
            {
                Console.WriteLine("DATAEDIT_SHOT_FAIL=" + stage.Name + " " + ex.GetType().Name + ":" + ex.Message);
            }

            index++;
        }

        try
        {
            var sample = BuildSample();
            var dialog = CopyTableWindow.ShowFor(
                window, null, "ds_copy_target", sample, CopyTableWindow.ProbeTargets());
            if (dialog is not null)
            {
                await Task.Delay(300);
                var copyPath = Path.Combine(shotDir, "dataedit-4-copy.png");
                using var copyBitmap = new RenderTargetBitmap(new PixelSize(820, 620), new Vector(96, 96));
                copyBitmap.Render(dialog);
                copyBitmap.Save(copyPath, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + copyPath + " 820x620 dataedit-copy");

                dialog.SetTruncateForTest(true);
                await Task.Delay(300);
                var truncatePath = Path.Combine(shotDir, "dataedit-5-copy-truncate.png");
                using var truncateBitmap = new RenderTargetBitmap(new PixelSize(820, 620), new Vector(96, 96));
                truncateBitmap.Render(dialog);
                truncateBitmap.Save(truncatePath, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + truncatePath + " 820x620 dataedit-copy-truncate");
                dialog.Close();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("DATAEDIT_SHOT_FAIL=copy " + ex.GetType().Name + ":" + ex.Message);
        }
    }
}
