using System.Globalization;
using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Core.Sql;

namespace DataSurf.Desktop.Grid.SelfChecks;

/// <summary>
/// P3 网格缺陷无人值守自检：连探针库建含 NULL 与重复值的表，按方言生成
/// NULL 位置感知的 ORDER BY 跑真实查询，断言升序 NULL 在后、降序 NULL 在前；
/// 并按环境变量导出网格 / 筛选浮层截图。门控 DS_UI_GRIDFIX=1。
/// </summary>
internal static class GridFixSelfCheck
{
    private const string SortTable = "ds_gridfix_sort";

    internal static async Task<int> RunAsync(ShellWindow window)
    {
        if (Environment.GetEnvironmentVariable("DS_UI_GRIDFIX") != "1")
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
            if (session is null)
            {
                Console.WriteLine("GRIDFIX ONLINE=offline(no session)");
                return 1;
            }

            failed += await SortBeatAsync(window, session);
            failed += await ScreenshotBeatAsync(window, session);
        }
        catch (Exception ex)
        {
            Console.WriteLine("GRIDFIX_ERR=" + ex);
            failed += 1;
        }

        Console.WriteLine(failed == 0 ? "GRIDFIX=PASS" : "GRIDFIX=FAIL(" + failed + ")");
        return failed;
    }

    private static async Task<int> SortBeatAsync(ShellWindow window, IDbSession session)
    {
        await session.ExecuteAsync($"drop table if exists {SortTable}", CancellationToken.None);
        await session.ExecuteAsync(
            $"create table {SortTable}(id integer primary key, val varchar(20))",
            CancellationToken.None);
        await session.ExecuteAsync(
            $"insert into {SortTable}(id, val) values " +
            "(1,'b'),(2,null),(3,'a'),(4,'b'),(5,null),(6,'c'),(7,'a'),(8,null)",
            CancellationToken.None);

        var dialect = CopyAsSql.FromProviderId(session.Descriptor.Id);
        var ascOrder = GridQueryBuilder.BuildOrderByNulls(new[] { ("val", false) }, dialect);
        var descOrder = GridQueryBuilder.BuildOrderByNulls(new[] { ("val", true) }, dialect);
        var multiOrder = GridQueryBuilder.BuildOrderByNulls(
            new[] { ("val", false), ("id", true) }, dialect);

        var ascTokens = await TokensAsync(session, $"select val from {SortTable} order by {ascOrder}");
        var descTokens = await TokensAsync(session, $"select val from {SortTable} order by {descOrder}");
        var multi = await session.ExecuteAsync(
            $"select val from {SortTable} order by {multiOrder}", CancellationToken.None);

        var ascRule = NullsLastAsc(ascTokens);
        var descRule = NullsFirstDesc(descTokens);
        var ruleOk = ascRule && descRule;

        Console.WriteLine(
            $"GRIDFIX_SORT provider={session.Descriptor.Id} dialect={dialect} " +
            $"ASC=[{string.Join(",", ascTokens)}] DESC=[{string.Join(",", descTokens)}] " +
            $"MULTI_ROWS={multi.Rows.Count} ASC_NULLS_LAST={ascRule} DESC_NULLS_FIRST={descRule} " +
            $"RULE={(ruleOk ? "PASS" : "FAIL")}");

        return ruleOk ? 0 : 1;
    }

    private static async Task<List<string>> TokensAsync(IDbSession session, string sql)
    {
        var result = await session.ExecuteAsync(sql, CancellationToken.None);
        var tokens = new List<string>();
        foreach (var row in result.Rows)
        {
            tokens.Add(row[0] is null ? "NULL" : Convert.ToString(row[0], CultureInfo.InvariantCulture)!);
        }

        return tokens;
    }

    /// <summary>升序：非空按字典序在前，NULL 全部排到末尾。</summary>
    private static bool NullsLastAsc(IReadOnlyList<string> tokens)
    {
        var nonNull = tokens.Where(token => token != "NULL").ToArray();
        var nullCount = tokens.Count - nonNull.Length;
        for (var i = nonNull.Length; i < tokens.Count; i++)
        {
            if (tokens[i] != "NULL")
            {
                return false;
            }
        }

        return nonNull.SequenceEqual(nonNull.OrderBy(static value => value, StringComparer.Ordinal));
    }

    /// <summary>降序：NULL 全部排在最前，非空按字典序倒序。</summary>
    private static bool NullsFirstDesc(IReadOnlyList<string> tokens)
    {
        var nonNull = tokens.Where(token => token != "NULL").ToArray();
        var nullCount = tokens.Count - nonNull.Length;
        for (var i = 0; i < nullCount; i++)
        {
            if (tokens[i] != "NULL")
            {
                return false;
            }
        }

        return nonNull.SequenceEqual(nonNull.OrderByDescending(static value => value, StringComparer.Ordinal));
    }

    private static async Task<int> ScreenshotBeatAsync(ShellWindow window, IDbSession session)
    {
        var theme = Environment.GetEnvironmentVariable("DS_UI_GRIDFIX_DARK") != "0" ? "dark" : "light";
        var dark = theme == "dark";
        if (Palette.IsDark != dark)
        {
            window.ToggleThemeForTest();
        }

        window.SetSql($"select * from {SortTable}");
        await window.RunVisibleAsync();
        await Task.Delay(700);
        var grid = window.CurrentGridForTest;
        if (grid is null)
        {
            Console.WriteLine("GRIDFIX_SHOT=GRID_NULL");
            return 1;
        }

        // 截图演示：双列回库排序，重建表头以渲染降序箭头与 1/2 优先级序号。
        grid.SortOrders = new[] { ("val", true), ("id", false) };
        grid.SetResult(grid.Result);
        await Task.Delay(300);
        grid.SelectRow(0);
        Console.WriteLine($"GRIDFIX_DIAG rows={grid.VisibleRowCount} loaded={grid.LoadedRowCount}");
        Console.WriteLine("GRIDFIX_ROWSTATE " + grid.DebugRowStateDiagnostics());

        window.Width = 1440;
        window.Height = 900;
        await Task.Delay(300);

        var scales = (Environment.GetEnvironmentVariable("DS_UI_GRIDFIX_SCALES") ?? "100,150,200")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(int.Parse)
            .ToArray();
        var dir = @"C:\ds-wt-gridfix\artifacts\ui-gridfix";
        Directory.CreateDirectory(dir);
        var width = (int)Math.Max(window.Bounds.Width, 320);
        var height = (int)Math.Max(window.Bounds.Height, 240);

        foreach (var scale in scales)
        {
            var dpi = 96.0 * scale / 100.0;
            var gridPath = Path.Combine(dir, $"grid-{theme}-{scale}.png");
            CaptureWindow(window, gridPath, width, height, dpi);
            Console.WriteLine($"SHOT={gridPath} grid {theme} {scale}%");

            var panel = grid.DebugFilterPanel(1);
            var host = new Window
            {
                Background = Palette.Background,
                Content = panel,
                SizeToContent = SizeToContent.WidthAndHeight,
            };
            host.Show();
            await Task.Delay(400);
            var hostWidth = (int)Math.Max(host.Bounds.Width, 320);
            var hostHeight = (int)Math.Max(host.Bounds.Height, 240);
            var filterPath = Path.Combine(dir, $"filter-{theme}-{scale}.png");
            CaptureWindow(host, filterPath, hostWidth, hostHeight, dpi);
            Console.WriteLine($"SHOT={filterPath} filter {theme} {scale}% {hostWidth}x{hostHeight}");
            host.Close();
            await Task.Delay(150);
        }

        return 0;
    }

    private static void CaptureWindow(Window target, string path, int width, int height, double dpi)
    {
        using var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(
            new Avalonia.PixelSize(width, height), new Avalonia.Vector(dpi, dpi));
        bitmap.Render(target);
        bitmap.Save(path, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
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
}
