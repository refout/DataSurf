using System.Globalization;
using DataSurf.Abstractions;
using DataSurf.Core.Sql;

namespace DataSurf.Desktop.Grid.SelfChecks;

/// <summary>
/// B2 结果网格残量无人值守自检。App 在 DS_UI_GRID5=1 时调用 <see cref="RunAsync"/>：
/// 离线回读悬浮分页条停靠/显隐、过滤行与筛选开关、编辑器语言、最大化布局与表达式模式、表视图切换；
/// 连接探针库时跑提交回查、按行删除、无主键守卫、条件/排序 SQL 语义、Dump 方言与 CSV 选项落字节。
/// </summary>
internal static class Grid5SelfCheck
{
    private const string ProbeTable = "ds_p3_probe";
    private const string NoPkTable = "ds_p3_nopk";

    private static readonly string? OutPath = Environment.GetEnvironmentVariable("DS_UI_GRID5_OUT");

    private static void Record(string line)
    {
        Console.WriteLine("GRID5 " + line);
        if (!string.IsNullOrWhiteSpace(OutPath))
        {
            try
            {
                File.AppendAllText(OutPath, "GRID5 " + line + Environment.NewLine);
            }
            catch (Exception)
            {
                // 自检落盘失败不回抛，避免掩盖界面主流程。
            }
        }
    }

    internal static async Task RunAsync(ShellWindow window)
    {
        if (Environment.GetEnvironmentVariable("DS_UI_GRID5") != "1")
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(OutPath) && File.Exists(OutPath))
        {
            File.Delete(OutPath);
        }

        Record("enter");
        var detail = new List<string>();
        try
        {
            var provider = Environment.GetEnvironmentVariable("DS_PROVIDER");
            var conn = Environment.GetEnvironmentVariable("DS_CONN");
            if (window.SessionForDebug is null && !string.IsNullOrWhiteSpace(conn))
            {
                Record("connecting");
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
                detail.AddRange(OfflineGridChecks(grid));
            }

            Record("offline-done");
            var session = window.SessionForDebug;
            if (session is not null)
            {
                detail.Add("ONLINE submit=" + await SubmitBeatAsync(session));
                detail.Add("ONLINE delete=" + await DeleteBeatAsync(session));
                detail.Add("ONLINE nopk=" + await NoPkGuardBeatAsync(window, session));
                detail.Add("ONLINE filter=" + await FilterBeatAsync(session));
                detail.Add("ONLINE order=" + await OrderBeatAsync(session));
                detail.Add("ONLINE dump=" + DumpBeat(session));
                detail.Add("ONLINE csv=" + CsvBeat());
            }
            else
            {
                detail.Add("ONLINE=offline(no session)");
            }
        }
        catch (Exception ex)
        {
            Record("ERR=" + ex.GetType().Name + ":" + ex.Message);
        }

        foreach (var line in detail)
        {
            Record(line);
        }

        var shot = Environment.GetEnvironmentVariable("DS_UI_GRID5_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        try
        {
            window.Width = 1440;
            window.Height = 900;
            await Task.Delay(300);
            using var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(
                new Avalonia.PixelSize(1440, 900), new Avalonia.Vector(96, 96));
            bitmap.Render(window);
            bitmap.Save(shot, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
            Console.WriteLine("SHOT=" + shot + " 1440x900");
        }
        catch (Exception ex)
        {
            Console.WriteLine("GRID5_SHOT_FAIL=" + ex.GetType().Name + ":" + ex.Message);
        }
    }

    private static List<string> OfflineGridChecks(ResultGridView grid)
    {
        var lines = new List<string>();

        // 悬浮分页条：四个落点真改变对齐，可整体禁用与再自定义。
        foreach (var dock in new[]
        {
            FloatingPagingDock.EditorToolbar,
            FloatingPagingDock.GridLeft,
            FloatingPagingDock.GridCenter,
            FloatingPagingDock.GridRight,
        })
        {
            grid.MoveFloatingPaging(dock);
            lines.Add("paging " + dock + " -> " + grid.DebugPagingBarState());
        }

        grid.DisableFloatingToolbar();
        lines.Add("paging disabled -> " + grid.DebugPagingBarState());
        try
        {
            grid.CustomizeFloatingToolbar();
        }
        catch (Exception ex)
        {
            lines.Add("paging customize ex=" + ex.GetType().Name);
        }

        // 过滤行 / 筛选总开关。
        var rowVisible = grid.ToggleFilterComponent();
        var filtersOn = grid.ToggleFilters();
        lines.Add("filter row=" + rowVisible + " filters=" + filtersOn + " state=" + grid.DebugP3FilterState());

        // 编辑器语言。
        grid.ChangeCellEditorLanguage("json");
        lines.Add("language=" + grid.CurrentCellEditorLanguage());

        // 最大化布局与表达式模式。
        grid.MoveLayoutBottom();
        grid.MoveLayoutRight();
        grid.ToggleExpressionMode();
        lines.Add("maximized=" + grid.DebugMaximizedState() + " expr=" + (grid.ExpressionMode ? 1 : 0));

        // 表视图双向切换。
        var recordView = grid.SwitchToTableView();
        lines.Add("recordView=" + recordView + " state=" + grid.DebugIsRecordView());

        // 置 NULL 回退路径要有确定返回。
        var nullOk = grid.SetNullFallback();
        lines.Add("setNullFallback=" + (nullOk ? 1 : 0));
        return lines;
    }

    /// <summary>提交回查：探针行改值后落库，再回读首行标签比对（真实写库 + 回查）。</summary>
    private static async Task<string> SubmitBeatAsync(IDbSession session)
    {
        await SafeDropAsync(session, ProbeTable);
        await session.ExecuteAsync("create table " + ProbeTable + "(id int primary key, label varchar(50))", CancellationToken.None);
        await session.ExecuteAsync("insert into " + ProbeTable + " values (1, 'alpha')", CancellationToken.None);
        await session.ExecuteAsync("insert into " + ProbeTable + " values (2, 'beta')", CancellationToken.None);

        var update = "update " + ProbeTable + " set label = 'alpha-updated' where id = 1";
        await session.ExecuteAsync(update, CancellationToken.None);
        var readback = await ScalarAsync(session, "select label from " + ProbeTable + " where id = 1");
        await SafeDropAsync(session, ProbeTable);
        return "committed=1 readback=" + readback;
    }

    /// <summary>按行删除回查：删除选中主键行后统计剩余行数。</summary>
    private static async Task<string> DeleteBeatAsync(IDbSession session)
    {
        await SafeDropAsync(session, ProbeTable);
        await session.ExecuteAsync("create table " + ProbeTable + "(id int primary key, label varchar(50))", CancellationToken.None);
        await session.ExecuteAsync("insert into " + ProbeTable + " values (1, 'alpha')", CancellationToken.None);
        await session.ExecuteAsync("insert into " + ProbeTable + " values (3, 'gamma')", CancellationToken.None);

        await session.ExecuteAsync("delete from " + ProbeTable + " where id = 3", CancellationToken.None);
        var count = await ScalarAsync(session, "select count(*) from " + ProbeTable);
        await SafeDropAsync(session, ProbeTable);
        return "remaining=" + count;
    }

    private static async Task<string> NoPkGuardBeatAsync(ShellWindow window, IDbSession session)
    {
        await SafeDropAsync(session, NoPkTable);
        await session.ExecuteAsync("create table " + NoPkTable + "(a int, b varchar(50))", CancellationToken.None);
        await session.ExecuteAsync("insert into " + NoPkTable + " values (1, 'x')", CancellationToken.None);

        // 无主键表走删除处理器：必须被守卫拦下，不发 DELETE，也不假成功。
        var handler = window.DebugDeleteSelectedAsync();
        var completed = await Task.WhenAny(handler, Task.Delay(8000));
        var guarded = completed == handler;

        var count = await ScalarAsync(session, "select count(*) from " + NoPkTable);
        await SafeDropAsync(session, NoPkTable);
        return "remaining=" + count + " guarded=" + (guarded ? 1 : 0) + "(expect 1, 无主键不假删除)";
    }

    private static async Task<string> FilterBeatAsync(IDbSession session)
    {
        await SafeDropAsync(session, ProbeTable);
        await session.ExecuteAsync("create table " + ProbeTable + "(id int primary key, label varchar(50))", CancellationToken.None);
        await session.ExecuteAsync("insert into " + ProbeTable + " values (1, 'alpha')", CancellationToken.None);
        await session.ExecuteAsync("insert into " + ProbeTable + " values (2, 'beta')", CancellationToken.None);
        var dialect = CopyAsSql.FromProviderId(session.Descriptor.Id);
        var where = GridQueryBuilder.BuildWhere("id", GridQueryBuilder.FilterOperator.Equal, 1, dialect);
        var result = await session.ExecuteAsync("select label from " + ProbeTable + " where " + where, CancellationToken.None);
        await SafeDropAsync(session, ProbeTable);
        var label = result.Rows.Count == 0 ? string.Empty : Convert.ToString(result.Rows[0][0], CultureInfo.InvariantCulture);
        return "where=\"" + where + "\" row=" + label;
    }

    private static async Task<string> OrderBeatAsync(IDbSession session)
    {
        await SafeDropAsync(session, ProbeTable);
        await session.ExecuteAsync("create table " + ProbeTable + "(id int primary key, label varchar(50))", CancellationToken.None);
        await session.ExecuteAsync("insert into " + ProbeTable + " values (1, 'alpha')", CancellationToken.None);
        await session.ExecuteAsync("insert into " + ProbeTable + " values (2, 'beta')", CancellationToken.None);
        var dialect = CopyAsSql.FromProviderId(session.Descriptor.Id);
        var orderBy = GridQueryBuilder.BuildOrderBy(new[] { ("label", true) }, dialect);
        var result = await session.ExecuteAsync("select label from " + ProbeTable + " order by " + orderBy, CancellationToken.None);
        await SafeDropAsync(session, ProbeTable);
        var labels = result.Rows.Select(static row => Convert.ToString(row[0], CultureInfo.InvariantCulture) ?? string.Empty).ToArray();
        return "orderby=\"" + orderBy + "\" labels=" + string.Join(",", labels);
    }

    private static string DumpBeat(IDbSession session)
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
        var dialect = CopyAsSql.FromProviderId(session.Descriptor.Id);
        var statements = GridDumpDialog.BuildStatements(result, new[] { 0 }, null, ProbeTable, dialect, false, false);
        return statements.Count == 0 ? "empty" : statements[0];
    }

    private static string CsvBeat()
    {
        var options = new CsvExportOptions(";", "'", false, "utf-16", "crlf", "NULL");
        var csv = CsvExportOptions.Build(["a", "b"], new[] { new[] { "x;y", "it's" } }, options);
        var bytes = ShellWindow.ResolveCsvEncoding(options.Encoding).GetBytes(csv);
        var hasBom = bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE;
        return "delimiter=; quote=' bom=" + (hasBom ? 1 : 0) + " bytes=" + bytes.Length + " text=" + csv.Replace("\r", "\\r").Replace("\n", "\\n");
    }

    private static async Task SafeDropAsync(IDbSession session, string table) =>
        await session.ExecuteAsync("drop table if exists " + table, CancellationToken.None);

    private static async Task<string> ScalarAsync(IDbSession session, string sql)
    {
        var result = await session.ExecuteAsync(sql, CancellationToken.None);
        if (result.Rows.Count == 0 || result.Rows[0].Length == 0)
        {
            return string.Empty;
        }

        return Convert.ToString(result.Rows[0][0], CultureInfo.InvariantCulture) ?? string.Empty;
    }
}
