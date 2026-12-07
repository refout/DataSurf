using System.Globalization;
using DataSurf.Abstractions;
using DataSurf.Core.Editing;
using DataSurf.Core.History;
using DataSurf.Core.Sql;

namespace DataSurf.Desktop.SelfChecks.Workspace;

/// <summary>
/// B1 批次无人值守自检：提交改动、撤销改动、历史缺失条目还原到新页签，以及表数据页网格
/// 第四批动作（导出 INSERT / 加列 / 导入 CSV / 列选项）接线复核。App 在 DS_UI_B1=1 时调用
/// <see cref="RunAsync"/>：连接探针库后逐条拍执行 → 回查库 → 复核网格/页签状态。
/// </summary>
internal static class B1SelfCheck
{
    private const string SubmitTable = "ds_b1_submit";
    private const string RevertTable = "ds_b1_revert";
    private const string Grid4Table = "ds_b1_grid4";

    internal static async Task<int> RunAsync(ShellWindow window)
    {
        if (Environment.GetEnvironmentVariable("DS_UI_B1") != "1")
        {
            return 0;
        }

        var failed = 0;
        var provider = Environment.GetEnvironmentVariable("DS_PROVIDER") ?? "postgres";
        var conn = Environment.GetEnvironmentVariable("DS_CONN");
        try
        {
            if (window.SessionForDebug is null && !string.IsNullOrWhiteSpace(conn))
            {
                await window.DebugConnectForTestAsync(provider, conn);
                for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(100);
                }
            }

            var session = window.SessionForDebug;
            if (session is not null)
            {
                var container = await ResolveContainerAsync(session);
                failed += await SubmitBeatAsync(window, session, container);
                failed += await RevertBeatAsync(window, session, container);
                failed += await Grid4TableBeatAsync(window, session, container);
            }
            else
            {
                Console.WriteLine("B1 ONLINE=offline(no session)");
                failed += 1;
            }

            failed += await RestoreMissingBeatAsync(window);
        }
        catch (Exception ex)
        {
            Console.WriteLine("B1_ERR=" + ex.GetType().Name + ":" + ex.Message);
            failed += 1;
        }

        Console.WriteLine(failed == 0 ? "B1=PASS" : "B1=FAIL(" + failed + ")");
        return failed;
    }

    private static async Task<int> SubmitBeatAsync(ShellWindow window, IDbSession session, string container)
    {
        await SafeDropAsync(session, SubmitTable);
        await session.ExecuteAsync($"create table {SubmitTable}(id int primary key, label varchar(50))", CancellationToken.None);
        await session.ExecuteAsync($"insert into {SubmitTable}(id, label) values (1, 'b1-original')", CancellationToken.None);

        var doc = await window.OpenTableDocumentForTestAsync(container, SubmitTable);
        await Task.Delay(600);
        if (doc is null)
        {
            Console.WriteLine("B1 SUBMIT=DOC_NULL");
            return 1;
        }

        var labelIndex = ColumnIndex(doc, "label");
        var before = await ScalarAsync(session, $"select label from {SubmitTable} where id = 1");

        // 先经表数据页的插入链路补一行（产品里插入行直接写库并重取数），再在网格里改一列造出待提交改动。
        var inserted = await doc.DebugInsertRowForTestAsync(
            new[] { new CellChange("id", 2), new CellChange("label", "b1-inserted") });
        await Task.Delay(400);
        var countAfterInsert = await ScalarAsync(session, $"select count(*) from {SubmitTable}");

        doc.DebugEditCell(0, labelIndex, "b1-submitted");
        var pendingBefore = doc.PendingEditCount;

        var (ok, message) = await window.SubmitPendingAsync();
        await Task.Delay(400);
        var pendingAfter = doc.PendingEditCount;
        var after = await ScalarAsync(session, $"select label from {SubmitTable} where id = 1");
        var insertedLabel = await ScalarAsync(session, $"select label from {SubmitTable} where id = 2");
        var countAfter = await ScalarAsync(session, $"select count(*) from {SubmitTable}");
        var gridLabel = GridValue(doc, 0, labelIndex);

        var checks = new[]
        {
            inserted,
            pendingBefore == 1,
            ok,
            pendingAfter == 0,
            after == "b1-submitted",
            insertedLabel == "b1-inserted",
            countAfter == "2",
            gridLabel == "b1-submitted",
        };
        var failed = checks.Count(static value => !value);
        Console.WriteLine(
            $"B1 SUBMIT before={before} pendingBefore={pendingBefore} pendingAfter={pendingAfter} " +
            $"count={countAfterInsert}->{countAfter} readback={after} inserted={insertedLabel} " +
            $"grid={gridLabel} ok={ok} msg={message}");
        await SafeDropAsync(session, SubmitTable);
        return failed;
    }

    private static async Task<int> RevertBeatAsync(ShellWindow window, IDbSession session, string container)
    {
        await SafeDropAsync(session, RevertTable);
        await session.ExecuteAsync($"create table {RevertTable}(id int primary key, label varchar(50))", CancellationToken.None);
        await session.ExecuteAsync($"insert into {RevertTable}(id, label) values (1, 'b1-original')", CancellationToken.None);

        var doc = await window.OpenTableDocumentForTestAsync(container, RevertTable);
        await Task.Delay(600);
        if (doc is null)
        {
            Console.WriteLine("B1 REVERT=DOC_NULL");
            return 1;
        }

        var labelIndex = ColumnIndex(doc, "label");
        var before = await ScalarAsync(session, $"select label from {RevertTable} where id = 1");

        doc.DebugEditCell(0, labelIndex, "b1-reverted");
        var pendingBefore = doc.PendingEditCount;
        var records = window.CollectPendingChanges();
        var record = records.FirstOrDefault();
        if (record is null)
        {
            Console.WriteLine("B1 REVERT=NO_PENDING_RECORD");
            await SafeDropAsync(session, RevertTable);
            return 1;
        }

        var (ok, _) = window.RevertPendingRecord(record);
        var pendingAfter = doc.PendingEditCount;
        var after = await ScalarAsync(session, $"select label from {RevertTable} where id = 1");
        var gridLabel = GridValue(doc, 0, labelIndex);

        var checks = new[]
        {
            pendingBefore == 1,
            ok,
            pendingAfter == 0,
            after == "b1-original",
            gridLabel == "b1-original",
        };
        var failed = checks.Count(static value => !value);
        Console.WriteLine(
            $"B1 REVERT before={before} pendingBefore={pendingBefore} pendingAfter={pendingAfter} " +
            $"readback={after} grid={gridLabel} ok={ok}");
        await SafeDropAsync(session, RevertTable);
        return failed;
    }

    private static async Task<int> Grid4TableBeatAsync(ShellWindow window, IDbSession session, string container)
    {
        await SafeDropAsync(session, Grid4Table);
        await session.ExecuteAsync($"create table {Grid4Table}(id int primary key, label varchar(50))", CancellationToken.None);
        await session.ExecuteAsync($"insert into {Grid4Table}(id, label) values (1, 'alpha')", CancellationToken.None);

        var doc = await window.OpenTableDocumentForTestAsync(container, Grid4Table);
        await Task.Delay(600);
        if (doc is null)
        {
            Console.WriteLine("B1 GRID4TABLE=DOC_NULL");
            return 1;
        }

        var wired = doc.Grid.Grid4WiredForTest;
        var dialect = CopyAsSql.FromProviderId(session.Descriptor.Id);
        var dump = doc.Result is null
            ? Array.Empty<string>()
            : GridDumpDialog.BuildStatements(doc.Result, new[] { 0 }, doc.Schema, doc.Table, dialect, false, false);

        var ddl = AddColumnDdlBuilder.Build(dialect, doc.Schema, Grid4Table, "note", "varchar(50)", false, string.Empty);
        await session.ExecuteAsync(ddl, CancellationToken.None);
        await session.ExecuteAsync($"update {Grid4Table} set note = 'x' where id = 1", CancellationToken.None);
        var note = await ScalarAsync(session, $"select note from {Grid4Table} where id = 1");

        var csv = Path.Combine(Path.GetTempPath(), "ds-b1-grid4.csv");
        File.WriteAllText(csv, "id,label\n2,beta\n");
        var report = await GridCsvImporter.ImportAsync(
            session, doc.Schema, Grid4Table, doc.Grid.TargetColumns, csv, CsvImportOptions.Default, CancellationToken.None);
        var count = await ScalarAsync(session, $"select count(*) from {Grid4Table}");

        var (skipComputed, skipGenerated) = ResultColumnOptionsWindow.LoadPolicy();

        var checks = new[]
        {
            wired,
            dump.Count > 0 && dump[0].Contains(Grid4Table, StringComparison.OrdinalIgnoreCase),
            note == "x",
            report.Error is null && report.Inserted >= 1,
            count == "2",
        };
        var failed = checks.Count(static value => !value);
        Console.WriteLine(
            $"B1 GRID4TABLE wired={wired} dump={dump.Count} addcol_note={note} imported={report.Inserted} " +
            $"count={count} colopt=computed:{skipComputed},generated:{skipGenerated} error={report.Error ?? "none"}");
        await SafeDropAsync(session, Grid4Table);
        return failed;
    }

    private static async Task<int> RestoreMissingBeatAsync(ShellWindow window)
    {
        var temp = Path.Combine(Path.GetTempPath(), "ds-b1-history-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        var store = new FileHistoryStore(temp);
        var path = Path.Combine(temp, "missing_b1.sql");
        store.Snapshot(path, "select 1 as restored;", DateTimeOffset.Now);
        File.Delete(path);

        var tabsBefore = window.DocumentCountForTest;
        var overCurrent = 0;
        var panel = new DataSourceHistoryPanel(
            store,
            () => path,
            () => string.Empty,
            _ =>
            {
                overCurrent++;
                return Task.CompletedTask;
            },
            async content => await window.RestoreHistoryAsNewAsync(content),
            _ => { });
        panel.LoadForTest();

        var versions = panel.VersionCountForTest;
        var missing = panel.IsSourceMissingForTest;
        var currentEnabled = panel.RestoreCurrentEnabledForTest;
        var newEnabled = panel.RestoreNewEnabledForTest;
        panel.SelectForTest(0);
        await panel.RestoreNewForTestAsync();

        var pathTaken = panel.LastRestorePathForTest;
        var tabsAfter = window.DocumentCountForTest;
        var title = window.ActiveQueryTitleForTest;
        var text = window.ActiveQueryTextForTest;
        var connected = window.SessionConnectedForTest;

        var checks = new[]
        {
            versions == 1,
            missing,
            !currentEnabled,
            newEnabled,
            pathTaken == "new",
            tabsAfter > tabsBefore,
            text.Contains("select 1", StringComparison.OrdinalIgnoreCase),
            title.StartsWith("历史还原", StringComparison.OrdinalIgnoreCase),
            overCurrent == 0,
        };
        var failed = checks.Count(static value => !value);
        Console.WriteLine(
            $"B1 RESTORE_MISSING versions={versions} missing={missing} currentEnabled={currentEnabled} " +
            $"newEnabled={newEnabled} path={pathTaken} tabs={tabsBefore}->{tabsAfter} title={title} " +
            $"connected={connected} overCurrent={overCurrent}");

        try
        {
            Directory.Delete(temp, recursive: true);
        }
        catch (IOException)
        {
            // 临时目录清不掉不阻断自检结果
        }

        return failed;
    }

    private static async Task<string> ResolveContainerAsync(IDbSession session)
    {
        var containers = await session.GetContainersAsync(CancellationToken.None);
        if (containers.Count == 0)
        {
            return string.Empty;
        }

        var preferred = session.Descriptor.Id switch
        {
            "postgres" => "public",
            "sqlserver" => "dbo",
            _ => null,
        };
        if (preferred is not null)
        {
            var match = containers.FirstOrDefault(
                container => container.Name.Equals(preferred, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return match.Name;
            }
        }

        return containers[0].Name;
    }

    private static async Task SafeDropAsync(IDbSession session, string table) =>
        await session.ExecuteAsync($"drop table if exists {table}", CancellationToken.None);

    private static async Task<string> ScalarAsync(IDbSession session, string sql)
    {
        var result = await session.ExecuteAsync(sql, CancellationToken.None);
        if (result.Rows.Count == 0 || result.Rows[0].Length == 0)
        {
            return string.Empty;
        }

        return Convert.ToString(result.Rows[0][0], CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static int ColumnIndex(TableDocument doc, string name)
    {
        var result = doc.Result;
        if (result is null)
        {
            return -1;
        }

        for (var index = 0; index < result.Columns.Count; index++)
        {
            if (result.Columns[index].Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    private static string GridValue(TableDocument doc, int row, int column)
    {
        var result = doc.Result;
        if (result is null || row >= result.Rows.Count || column < 0 || column >= result.Columns.Count)
        {
            return string.Empty;
        }

        return Convert.ToString(result.Rows[row][column], CultureInfo.InvariantCulture) ?? string.Empty;
    }
}
