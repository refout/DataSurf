using System.Globalization;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;
using DataSurf.Core.Editing;
using DataSurf.Core.Sql;

namespace DataSurf.Desktop.SelfChecks.Shell.Edge;

/// <summary>
/// CORE-EDGE UI 取证自检：按 <c>DS_UI_EDGE_CASE</c> 走 lob / binary / concurrency / error / nullvis
/// 五条链路，连真实探针库种子独立 <c>de_edge_*</c> 表，经外壳真实网格/查看器/错误呈现回读实测值，
/// 向 stdout 打 <c>EDGE-ASSERT &lt;key&gt;=&lt;value&gt;</c> 与 <c>EDGE-DONE</c>，明细落 <c>DS_UI_EDGE_LOG</c>。
/// </summary>
internal static class EdgeUiSelfCheck
{
    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var ct = CancellationToken.None;

        var caseName = Env("DS_UI_EDGE_CASE") ?? string.Empty;
        var provider = Env("DS_UI_EDGE_PROVIDER") ?? string.Empty;
        var theme = Env("DS_UI_EDGE_THEME") ?? "light";
        var conn = Env("DS_UI_EDGE_CONN") ?? string.Empty;
        var shot = Env("DS_UI_EDGE_SHOT");
        var logPath = Env("DS_UI_EDGE_LOG");
        var seedDdl = Env("DS_UI_EDGE_SEED_DDL");

        var report = new EdgeReport(caseName, provider, theme);
        try
        {
            if (theme == "dark")
            {
                window.ApplyDarkThemeForTest();
            }
            else
            {
                window.ApplyLightThemeForTest();
            }

            if (string.IsNullOrWhiteSpace(conn))
            {
                throw new InvalidOperationException("DS_UI_EDGE_CONN 未设置");
            }

            await window.DebugConnectForTestAsync(provider, conn);
            var session = await WaitForSessionAsync(window);
            if (session is null)
            {
                throw new InvalidOperationException("连接失败：会话未就绪");
            }

            await PrepareTableAsync(session, TableForCase(caseName), seedDdl, ct);

            switch (caseName)
            {
                case "lob":
                    await RunLobAsync(window, session, report, ct);
                    break;
                case "binary":
                    await RunBinaryAsync(window, session, report, ct);
                    break;
                case "concurrency":
                    await RunConcurrencyAsync(window, session, provider, report, ct);
                    break;
                case "error":
                    await RunErrorAsync(window, session, report, ct);
                    break;
                case "nullvis":
                    await RunNullVisAsync(window, session, report, ct);
                    break;
                default:
                    report.Record("error", "unknown-case=" + caseName);
                    break;
            }
        }
        catch (Exception ex)
        {
            report.Record("fatal", ex.GetType().Name + ":" + ex.Message);
            Console.WriteLine("EDGE-ASSERT fatal=" + Sanitize(ex.Message));
        }
        finally
        {
            await CaptureMainWindowAsync(window, shot);
            report.Flush(logPath);
            foreach (var (key, value) in report.Asserts)
            {
                Console.WriteLine("EDGE-ASSERT " + key + "=" + Sanitize(value));
            }

            Console.WriteLine("EDGE-DONE");
            desktop.Shutdown(0);
        }
    }

    // ------------------------------------------------------------------ #region LOB

    private static async Task RunLobAsync(ShellWindow window, IDbSession session, EdgeReport report, CancellationToken ct)
    {
        var sourceText = EdgeSeedData.LobText;
        var sourceBlob = EdgeSeedData.Blob;

        await ExecParamAsync(
            session,
            "insert into de_edge_lob (id, doc, payload) values (@p1, @p2, @p3)",
            new object?[] { 1, sourceText, sourceBlob },
            ct);

        window.SetSql("select id, doc, payload from de_edge_lob order by id");
        await window.RunVisibleAsync();
        await Task.Delay(500);

        var grid = window.CurrentGridForTest;
        var result = grid?.Result;
        if (result is null || result.Rows.Count == 0)
        {
            report.Record("error", "lob: 网格无结果集");
            return;
        }

        var docIndex = ColumnIndex(result, "doc");
        var blobIndex = ColumnIndex(result, "payload");
        var row = result.Rows[0];
        var docRaw = docIndex >= 0 ? row[docIndex] as string : null;
        var blobRaw = blobIndex >= 0 ? row[blobIndex] as byte[] : null;

        var textChars = docRaw?.Length ?? -1;
        var blobBytes = blobRaw?.Length ?? -1;
        var blobSha256 = blobRaw is null ? string.Empty : EdgeSeedData.Sha256Hex(blobRaw);

        report.Record("textChars", textChars.ToString(CultureInfo.InvariantCulture));
        report.Record("blobBytes", blobBytes.ToString(CultureInfo.InvariantCulture));
        report.Record("blobSha256", blobSha256);
        report.Record("textMatch", docRaw == sourceText ? "1" : "0");
        report.Record("blobMatch", blobRaw is not null && blobRaw.AsSpan().SequenceEqual(sourceBlob) ? "1" : "0");

        // 长文本：走真实“选中单元格 → 最大化查看器”链路回读全文。
        if (grid is not null && docIndex >= 0)
        {
            grid.SelectCell(0, docIndex);
            window.ShowCurrentCellForTest();
            await Task.Delay(300);
            var viewer = window.CellTextViewerForTest();
            var viewerText = viewer?.TextForTest;
            report.Record("viewerTextChars", viewerText?.Length.ToString(CultureInfo.InvariantCulture) ?? "-1");
            report.Record("viewerTextMatch", viewerText == sourceText ? "1" : "0");
            window.CloseCellTextViewerForTest();
        }

        // 二进制：走大对象查看器链路回读字节与哈希。
        if (blobRaw is not null)
        {
            window.ShowLargeObject("payload", blobRaw);
            await Task.Delay(300);
            var lob = window.LargeObjectViewerForTest();
            report.Record("viewerBlobBytes", lob?.SizeForTest.ToString(CultureInfo.InvariantCulture) ?? "-1");
            report.Record("viewerBlobSha256", lob?.Sha256ForTest() ?? string.Empty);
        }
    }

    // ------------------------------------------------------------------ #region 二进制

    private static async Task RunBinaryAsync(ShellWindow window, IDbSession session, EdgeReport report, CancellationToken ct)
    {
        var source = EdgeSeedData.ControlBytes;
        await ExecParamAsync(
            session,
            "insert into de_edge_bin (id, payload) values (@p1, @p2)",
            new object?[] { 1, source },
            ct);

        window.SetSql("select id, payload from de_edge_bin order by id");
        await window.RunVisibleAsync();
        await Task.Delay(500);

        var grid = window.CurrentGridForTest;
        var result = grid?.Result;
        if (result is null || result.Rows.Count == 0)
        {
            report.Record("error", "binary: 网格无结果集");
            return;
        }

        var payloadIndex = ColumnIndex(result, "payload");
        var raw = payloadIndex >= 0 ? result.Rows[0][payloadIndex] as byte[] : null;
        var byteCount = raw?.Length ?? -1;
        var hex = raw is null ? string.Empty : EdgeSeedData.Hex(raw);

        report.Record("byteCount", byteCount.ToString(CultureInfo.InvariantCulture));
        report.Record("hex", hex);
        report.Record("bytesMatch", raw is not null && raw.AsSpan().SequenceEqual(source) ? "1" : "0");

        if (grid is not null)
        {
            var (columns, rows, _) = grid.BuildExtractor();
            var previewIndex = DisplayIndex(columns, "payload");
            if (rows.Length > 0 && previewIndex >= 0 && previewIndex < rows[0].Length)
            {
                report.Record("gridPreview", rows[0][previewIndex]);
            }
        }

        if (raw is not null)
        {
            window.ShowLargeObject("payload", raw);
            await Task.Delay(300);
            var lob = window.LargeObjectViewerForTest();
            report.Record("viewerHex", lob?.HexForTest() ?? string.Empty);
        }
    }

    // ------------------------------------------------------------------ #region 并发列

    private static async Task RunConcurrencyAsync(
        ShellWindow window,
        IDbSession session,
        string providerId,
        EdgeReport report,
        CancellationToken ct)
    {
        var note = "edge-concurrency-probe";
        await SeedConcurrencyRowAsync(session, providerId, note, ct);

        var container = await ResolveContainerAsync(session, ct);
        var columns = await session.GetColumnsAsync(container, "de_edge_con", ct);
        var selectSql = ConcurrencySelectSql(providerId);
        var probe = await session.ExecuteAsync(selectSql, ct);
        if (probe.Rows.Count == 0)
        {
            report.Record("error", "concurrency: 探针表无行");
            return;
        }

        var concurrency = ConcurrencyColumn(providerId);
        var probeRow = probe.Rows[0];
        var originals = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var column in columns)
        {
            var index = ColumnIndex(probe, column.Name);
            originals[column.Name] = index >= 0 ? probeRow[index] : null;
        }

        // 元数据口径：主键 / identity / 库内不存在的系统列（xmin、rowid）都属不可就地编辑列。
        var concurrencyMeta = columns.FirstOrDefault(
            column => column.Name.Equals(concurrency, StringComparison.OrdinalIgnoreCase));
        var protectedByMetadata = concurrencyMeta is null
            || concurrencyMeta.IsPrimaryKey
            || concurrencyMeta.IsIdentity;

        // Planner 口径：对并发列发起一次就地修改计划，Core 层应拒绝（主键禁改 / 系统列不存在）。
        var rejectedByPlanner = false;
        try
        {
            UpdatePlanner.Plan(
                container,
                "de_edge_con",
                columns,
                originals,
                [new CellChange(concurrency, "probe")],
                SqlParameterStyle.Named,
                CopyAsSql.FromProviderId(session.Descriptor.Id));
        }
        catch (ProviderException)
        {
            rejectedByPlanner = true;
        }

        var beforeConcurrency = ConcurrencyValue(providerId, probeRow);

        // 普通列走表数据页编辑 → 提交回库。
        var committed = false;
        var commitReason = "no-doc";
        var doc = await window.OpenTableDocumentForTestAsync(container, "de_edge_con");
        if (doc?.Result is not null)
        {
            var noteIndex = ColumnIndex(doc.Result, "note");
            if (noteIndex >= 0)
            {
                doc.DebugEditCell(0, noteIndex, "edge-concurrency-updated");
                committed = await doc.DebugCommitAsync();
                commitReason = committed ? "committed" : "rejected";
            }
            else
            {
                commitReason = "note-column-missing";
            }
        }

        var after = await session.ExecuteAsync(selectSql, ct);
        var afterRow = after.Rows.Count > 0 ? after.Rows[0] : null;
        var afterConcurrency = afterRow is null ? string.Empty : ConcurrencyValue(providerId, afterRow);
        var noteReadBack = afterRow is null ? string.Empty : (afterRow[ColumnIndex(after, "note")]?.ToString() ?? string.Empty);

        report.Record("concurrencyColumn", concurrency);
        report.Record("systemColumnEditable", protectedByMetadata && rejectedByPlanner ? "0" : "1");
        report.Record("protectedByMetadata", protectedByMetadata ? "1" : "0");
        report.Record("rejectedByPlanner", rejectedByPlanner ? "1" : "0");
        report.Record("normalCommit", committed ? "1" : "0");
        report.Record("commitReason", commitReason);
        report.Record("noteReadBack", noteReadBack);
        report.Record("concurrencyBefore", beforeConcurrency);
        report.Record("concurrencyAfter", afterConcurrency);
        report.Record("concurrencyChanged", afterConcurrency != string.Empty && afterConcurrency != beforeConcurrency ? "1" : "0");
    }

    // ------------------------------------------------------------------ #region 错误原文

    private static async Task RunErrorAsync(ShellWindow window, IDbSession session, EdgeReport report, CancellationToken ct)
    {
        // 唯一约束先落一行，重复插入才会触发冲突。
        await ExecParamAsync(
            session,
            "insert into de_edge_uq (code) values (@p1)",
            new object?[] { "dup" },
            ct);

        var triggers = new (string, string)[]
        {
            ("syntax", "select 1 where"),
            ("missing-table", "select * from de_edge_nope_xyz"),
            ("unique", "insert into de_edge_uq (code) values ('dup')"),
        };

        foreach (var (key, sql) in triggers)
        {
            window.ClearConsoleOutputForTest();
            window.SetSql(sql);
            await window.RunVisibleAsync();
            await Task.Delay(400);
            var status = window.StatusForTest;
            var output = window.OutputTextForTest;
            report.Record(key, Sanitize(status + " | " + output));
        }
    }

    // ------------------------------------------------------------------ #region NULL / 空串 / 0

    private static async Task RunNullVisAsync(ShellWindow window, IDbSession session, EdgeReport report, CancellationToken ct)
    {
        await ExecParamAsync(
            session,
            "insert into de_edge_null (id, a, b, c) values (@p1, @p2, @p3, @p4)",
            new object?[] { 1, null, string.Empty, 0 },
            ct);

        window.SetSql("select id, a, b, c from de_edge_null order by id");
        await window.RunVisibleAsync();
        await Task.Delay(500);

        var grid = window.CurrentGridForTest;
        var result = grid?.Result;
        if (result is null || result.Rows.Count == 0)
        {
            report.Record("error", "nullvis: 网格无结果集");
            return;
        }

        var row = result.Rows[0];
        var aIndex = ColumnIndex(result, "a");
        var bIndex = ColumnIndex(result, "b");
        var cIndex = ColumnIndex(result, "c");
        report.Record("rawA", row[aIndex] is null ? "null" : row[aIndex]!.ToString() ?? string.Empty);
        report.Record("rawB", row[bIndex]?.ToString() ?? string.Empty);
        report.Record("rawC", row[cIndex]?.ToString() ?? string.Empty);

        if (grid is not null)
        {
            var (columns, rows, _) = grid.BuildExtractor();
            var display = rows.Length > 0 ? rows[0] : [];
            var aDisplay = DisplayAt(columns, display, "a");
            var bDisplay = DisplayAt(columns, display, "b");
            var cDisplay = DisplayAt(columns, display, "c");
            report.Record("nullMarker", aDisplay);
            report.Record("emptyText", bDisplay);
            report.Record("zeroText", cDisplay);
        }
    }

    // ------------------------------------------------------------------ #region 辅助

    private static string? Env(string name) => Environment.GetEnvironmentVariable(name);

    private static string Sanitize(string? value) =>
        (value ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();

    private static string TableForCase(string caseName) => caseName switch
    {
        "lob" => "de_edge_lob",
        "binary" => "de_edge_bin",
        "concurrency" => "de_edge_con",
        "error" => "de_edge_uq",
        "nullvis" => "de_edge_null",
        _ => string.Empty,
    };

    private static async Task PrepareTableAsync(IDbSession session, string table, string? seedDdl, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(table))
        {
            return;
        }

        await session.ExecuteAsync($"drop table if exists {table}", ct);
        if (!string.IsNullOrWhiteSpace(seedDdl))
        {
            await session.ExecuteAsync(seedDdl, ct);
        }
    }

    private static Task<QueryResult> ExecParamAsync(
        IDbSession session,
        string sql,
        object?[] parameters,
        CancellationToken ct) =>
        session.ExecuteWithParametersAsync(sql, parameters, SqlParameterStyle.Named, ct);

    private static async Task<IDbSession?> WaitForSessionAsync(ShellWindow window)
    {
        for (var i = 0; i < 60; i += 1)
        {
            if (window.SessionForDebug is not null)
            {
                return window.SessionForDebug;
            }

            await Task.Delay(200);
        }

        return window.SessionForDebug;
    }

    private static int ColumnIndex(QueryResult result, string name)
    {
        for (var i = 0; i < result.Columns.Count; i += 1)
        {
            if (result.Columns[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static int DisplayIndex(string[] columns, string name)
    {
        for (var i = 0; i < columns.Length; i += 1)
        {
            if (columns[i].Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static string DisplayAt(string[] columns, string[] display, string name)
    {
        var index = DisplayIndex(columns, name);
        return index >= 0 && index < display.Length ? display[index] : string.Empty;
    }

    private static async Task<string> ResolveContainerAsync(IDbSession session, CancellationToken ct)
    {
        var containers = await session.GetContainersAsync(ct);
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

    private static string ConcurrencyColumn(string providerId) => providerId switch
    {
        "postgres" => "xmin",
        "mysql" => "id",
        "sqlserver" => "rv",
        "sqlite" => "rowid",
        _ => string.Empty,
    };

    private static string ConcurrencySelectSql(string providerId) => providerId switch
    {
        "postgres" => "select xmin, id, note from de_edge_con",
        "sqlserver" => "select rv, id, note from de_edge_con",
        "sqlite" => "select rowid, id, note from de_edge_con",
        _ => "select id, note from de_edge_con",
    };

    private static string ConcurrencyValue(string providerId, object?[] row)
    {
        var index = providerId switch
        {
            "postgres" => 0,
            "sqlserver" => 0,
            "sqlite" => 0,
            _ => 0,
        };
        var value = row[index];
        if (value is byte[] bytes)
        {
            return Convert.ToHexString(bytes);
        }

        return value?.ToString() ?? string.Empty;
    }

    private static async Task SeedConcurrencyRowAsync(IDbSession session, string providerId, string note, CancellationToken ct)
    {
        if (providerId == "mysql")
        {
            await ExecParamAsync(session, "insert into de_edge_con (note) values (@p1)", new object?[] { note }, ct);
        }
        else
        {
            await ExecParamAsync(
                session,
                "insert into de_edge_con (id, note) values (@p1, @p2)",
                new object?[] { 1, note },
                ct);
        }
    }

    private static async Task CaptureMainWindowAsync(ShellWindow window, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        await Task.Delay(300);
        try
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var width = Math.Max(320, (int)Math.Round(window.Bounds.Width));
            var height = Math.Max(240, (int)Math.Round(window.Bounds.Height));
            using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
            bitmap.Render(window);
            bitmap.Save(path, PngBitmapEncoderOptions.Default);
            Console.WriteLine("SHOT=" + path + " " + width + "x" + height);
        }
        catch (Exception ex)
        {
            Console.WriteLine("EDGE_SHOT_FAIL=" + ex.GetType().Name + ":" + ex.Message);
        }
    }
}
