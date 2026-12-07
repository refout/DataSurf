using System.Globalization;
using Avalonia;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;
using DataSurf.Core.Sql;

namespace DataSurf.Desktop.SelfChecks.Grid;

/// <summary>
/// 结果网格第四批动作的无人值守自检。App 在 DS_UI_GRID4=1 时调用 <see cref="RunAsync"/>：
/// 离线回读布局/表达式/列选项/CSV 解析/文件载入/加列 DDL/dump 语句；
/// 连接探针库时做表达式 UPDATE、加列、CSV 导入的“执行 → 回读 → 撤销”三拍，最后可截图。
/// </summary>
internal static class Grid4SelfCheck
{
    private const string ProbeTable = "ds_grid4_probe";

    internal static async Task RunAsync(ShellWindow window)
    {
        if (Environment.GetEnvironmentVariable("DS_UI_GRID4") != "1")
        {
            return;
        }

        var report = new Dictionary<string, int>();
        var detail = new List<string>();
        try
        {
            var provider = Environment.GetEnvironmentVariable("DS_PROVIDER");
            var conn = Environment.GetEnvironmentVariable("DS_CONN");
            if (window.SessionForDebug is null && !string.IsNullOrWhiteSpace(conn))
            {
                await window.DebugConnectForTestAsync(provider ?? "postgres", conn);
                for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(100);
                }
            }

            var grid = window.CurrentGridForTest;
            if (grid is null && window.SessionForDebug is not null)
            {
                window.SetSql("select 1 as probe");
                await window.RunVisibleAsync();
                await Task.Delay(300);
                grid = window.CurrentGridForTest;
            }

            if (grid is not null)
            {
                grid.ToggleHideDeletedRows();
                grid.MoveLayoutBottom();
                grid.MoveLayoutRight();
                grid.ToggleRecordLayout();
                report["max"] = 1;
            }

            var exprPg = SqlExpressionCellValue.Now.Resolve(SqlDialects.For("postgres"));
            var exprMy = SqlExpressionCellValue.Now.Resolve(SqlDialects.For("mysql"));
            var exprMs = SqlExpressionCellValue.Now.Resolve(SqlDialects.For("sqlserver"));
            var datePg = SqlExpressionCellValue.CurrentDate.Resolve(SqlDialects.For("postgres"));
            report["expr"] = exprPg == "NOW()" && exprMy == "NOW()" && exprMs == "GETDATE()" && datePg == "CURRENT_DATE" ? 1 : 0;
            detail.Add("EXPR_PG=" + SampleUpdate("postgres"));
            detail.Add("EXPR_MY=" + SampleUpdate("mysql"));
            detail.Add("EXPR_MS=" + SampleUpdate("sqlserver"));

            var (skipComputed, skipGenerated) = ResultColumnOptionsWindow.LoadPolicy();
            report["colopt"] = skipComputed && skipGenerated ? 1 : 0;

            var parsed = GridCsvParser.Parse("1,alpha\n2,beta\n", CsvImportOptions.Default);
            report["csvimport"] = parsed.Count == 2 && parsed[1][1] == "beta" ? 1 : 0;

            var tempFile = Path.Combine(Path.GetTempPath(), "ds-grid4-cell.txt");
            File.WriteAllText(tempFile, "hello grid4");
            var loaded = CellFileLoader.LoadLocalFile(tempFile, asText: true);
            var missing = CellFileLoader.LoadLocalFile(Path.Combine(Path.GetTempPath(), "ds-grid4-missing.bin"), asText: true);
            report["cellfile"] = loaded.Error is null && loaded.Value is string text && text == "hello grid4" && missing.Error is not null
                ? 1
                : 0;

            var addcolDdl = AddColumnDdlBuilder.Build(SqlDialect.Postgres, null, "probe", "note", "varchar(50)", false, string.Empty);
            report["addcol"] = addcolDdl.Contains("ADD COLUMN") ? 1 : 0;

            var dumpPg = SampleDump(SqlDialect.Postgres);
            var dumpMy = SampleDump(SqlDialect.MySql);
            var dumpMs = SampleDump(SqlDialect.SqlServer);
            report["dump"] = dumpPg.Contains("\"demo_customer\"") && dumpMy.Contains("`demo_customer`") && dumpMs.Contains("[demo_customer]")
                ? 1
                : 0;
            detail.Add("DUMP_PG=" + dumpPg);
            detail.Add("DUMP_MY=" + dumpMy);
            detail.Add("DUMP_MS=" + dumpMs);

            var session = window.SessionForDebug;
            if (session is not null)
            {
                detail.Add("ONLINE expr=" + await ExprBeatAsync(session));
                detail.Add("ONLINE addcol=" + await AddColumnBeatAsync(session));
                detail.Add("ONLINE import=" + await ImportBeatAsync(session));
                detail.Add("ONLINE demo_customer=" + await DemoCountAsync(session));
            }
            else
            {
                detail.Add("ONLINE=offline(no session)");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("GRID4_ERR=" + ex.GetType().Name + ":" + ex.Message);
        }

        var parts = new[]
        {
            "max=" + report.GetValueOrDefault("max"),
            "expr=" + report.GetValueOrDefault("expr"),
            "colopt=" + report.GetValueOrDefault("colopt"),
            "csvimport=" + report.GetValueOrDefault("csvimport"),
            "cellfile=" + report.GetValueOrDefault("cellfile"),
            "addcol=" + report.GetValueOrDefault("addcol"),
            "dump=" + report.GetValueOrDefault("dump"),
        };
        Console.WriteLine("GRID4 " + string.Join(" ", parts));
        foreach (var line in detail)
        {
            Console.WriteLine("GRID4 " + line);
        }

        var shot = Environment.GetEnvironmentVariable("DS_UI_GRID4_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        try
        {
            window.Width = 1440;
            window.Height = 900;
            await Task.Delay(300);
            using var bitmap = new RenderTargetBitmap(new PixelSize(1440, 900), new Vector(96, 96));
            bitmap.Render(window);
            bitmap.Save(shot, PngBitmapEncoderOptions.Default);
            Console.WriteLine("SHOT=" + shot + " 1440x900");
        }
        catch (Exception ex)
        {
            Console.WriteLine("GRID4_SHOT_FAIL=" + ex.GetType().Name + ":" + ex.Message);
        }
    }

    private static string SampleUpdate(string providerId)
    {
        var dialect = SqlDialects.For(providerId);
        var expr = SqlExpressionCellValue.Now.Resolve(dialect);
        return "update demo_customer set updated_at = " + expr + " where id = 1;";
    }

    private static string SampleDump(SqlDialect dialect)
    {
        var result = new QueryResult(
            new[]
            {
                new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true),
                new ColumnInfo("name", "text", true, 1),
                new ColumnInfo("img", "bytea", true, 2),
            },
            new List<object?[]> { new object?[] { 1L, "O'Brien", new byte[] { 0xDE, 0xAD } } },
            1,
            TimeSpan.Zero,
            null);
        var statements = GridDumpDialog.BuildStatements(result, new[] { 0 }, null, "demo_customer", dialect, false, false);
        return statements[0];
    }

    private static async Task<string> ExprBeatAsync(IDbSession session)
    {
        await SafeDropAsync(session);
        var timeType = session.Descriptor.Id.Equals("sqlserver", StringComparison.OrdinalIgnoreCase) ? "datetime" : "timestamp";
        await session.ExecuteAsync("create table ds_grid4_probe(id int, val " + timeType + ")", CancellationToken.None);
        await session.ExecuteAsync("insert into ds_grid4_probe values (1, null)", CancellationToken.None);
        var expr = SqlExpressionCellValue.Now.Resolve(session.Dialect);
        var update = "update ds_grid4_probe set val = " + expr + " where id = 1;";
        await session.ExecuteAsync(update, CancellationToken.None);
        var val = await ScalarAsync(session, "select val from ds_grid4_probe where id = 1");
        await SafeDropAsync(session);
        return "update=\"" + update + "\" readback=" + (string.IsNullOrEmpty(val) ? "NULL" : "NON_NULL");
    }

    private static async Task<string> AddColumnBeatAsync(IDbSession session)
    {
        await SafeDropAsync(session);
        await session.ExecuteAsync("create table ds_grid4_probe(id int)", CancellationToken.None);
        var dialect = CopyAsSql.FromProviderId(session.Descriptor.Id);
        var ddl = AddColumnDdlBuilder.Build(dialect, null, ProbeTable, "note", "varchar(50)", false, string.Empty);
        await session.ExecuteAsync(ddl, CancellationToken.None);
        await session.ExecuteAsync("insert into ds_grid4_probe(id, note) values (1, 'x')", CancellationToken.None);
        var note = await ScalarAsync(session, "select note from ds_grid4_probe where id = 1");
        await session.ExecuteAsync("ALTER TABLE ds_grid4_probe DROP COLUMN note;", CancellationToken.None);
        var restored = true;
        try
        {
            await session.ExecuteAsync("select note from ds_grid4_probe", CancellationToken.None);
            restored = false;
        }
        catch (ProviderException)
        {
            restored = true;
        }

        await SafeDropAsync(session);
        return "ddl=\"" + ddl + "\" readback=" + note + " restored=" + (restored ? 1 : 0);
    }

    private static async Task<string> ImportBeatAsync(IDbSession session)
    {
        await SafeDropAsync(session);
        await session.ExecuteAsync("create table ds_grid4_probe(id int, label varchar(50))", CancellationToken.None);
        var csv = Path.Combine(Path.GetTempPath(), "ds-grid4-import.csv");
        File.WriteAllText(csv, "id,label\n1,alpha\n2,beta\n");
        var columns = new[]
        {
            new ColumnInfo("id", "int", false, 0),
            new ColumnInfo("label", "varchar(50)", true, 1),
        };
        var report = await GridCsvImporter.ImportAsync(
            session, null, ProbeTable, columns, csv, CsvImportOptions.Default, CancellationToken.None);
        var count = await ScalarAsync(session, "select count(*) from ds_grid4_probe");
        var labels = await ColumnValuesAsync(session, "select label from ds_grid4_probe order by id");
        await SafeDropAsync(session);
        return "inserted=" + report.Inserted + " count=" + count + " labels=" + labels + " error=" + (report.Error ?? "none");
    }

    private static async Task<string> DemoCountAsync(IDbSession session)
    {
        try
        {
            return await ScalarAsync(session, "select count(*) from demo_customer");
        }
        catch (ProviderException)
        {
            return "n/a";
        }
    }

    private static async Task SafeDropAsync(IDbSession session) =>
        await session.ExecuteAsync("drop table if exists ds_grid4_probe", CancellationToken.None);

    private static async Task<string> ScalarAsync(IDbSession session, string sql)
    {
        var result = await session.ExecuteAsync(sql, CancellationToken.None);
        if (result.Rows.Count == 0 || result.Rows[0].Length == 0)
        {
            return string.Empty;
        }

        return Convert.ToString(result.Rows[0][0], CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static async Task<string> ColumnValuesAsync(IDbSession session, string sql)
    {
        var result = await session.ExecuteAsync(sql, CancellationToken.None);
        var values = result.Rows
            .Select(static row => Convert.ToString(row.Length > 0 ? row[0] : null, CultureInfo.InvariantCulture) ?? string.Empty)
            .ToArray();
        return string.Join(",", values);
    }
}
