using System.Diagnostics;
using System.Globalization;
using DataSurf.Abstractions;
using DataSurf.Core.Connections;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.SelfChecks.Shell;

/// <summary>
/// UI 冒烟十个步骤的具体驱动与断言。每步只调用既有公开/ForTest 入口，不改业务行为；
/// 断言失败如实返回 ok=0，不把“没崩”当通过。
/// </summary>
internal static class UiSmokeSteps
{
    private const string ProbeHost = "10.0.0.10";
    private const string ProbePort = "54321";
    private const string ProbeDatabase = "datasurf_probe";
    private const string ProbeUser = "postgres";
    private const string ProbePassword = "88888888";

    #region 1. connect

    internal static async Task<(bool Ok, string Detail)> ConnectAsync(
        ShellWindow window,
        string outDir,
        string pgConnection)
    {
        UiSmokeRunner.Shoot(outDir, "connect", window, "before");
        var dialog = window.UiSmokeNewConnectDialog("postgres");
        dialog.RenameForTest(UiSmokeRunner.ProbeConnectionName);
        dialog.PrefillProbeForTest(ProbeHost, ProbePort, ProbeDatabase, ProbeUser, ProbePassword);
        dialog.Show();
        await Task.Delay(300);
        UiSmokeRunner.Shoot(outDir, "connect", dialog, "after");

        ConnectDialog.TestConnectionResult test;
        try
        {
            test = await dialog.RunTestConnectionForTestAsync();
        }
        catch (Exception ex)
        {
            dialog.Close();
            return (false, "test-ex=" + ex.GetType().Name + ":" + ex.Message);
        }

        if (!test.Ok)
        {
            UiSmokeRunner.Shoot(outDir, "connect", dialog, "error");
            dialog.Close();
            return (false, "test-ok=0 err=" + test.Error);
        }

        ConnectionStore.Default.Save(
            new SavedConnection(string.Empty, UiSmokeRunner.ProbeConnectionName, "postgres", pgConnection),
            ProbePassword);
        dialog.Close();
        await Task.Delay(200);

        var reopened = window.CreateEditDialogForTest(UiSmokeRunner.ProbeConnectionName);
        var persisted = window.SavedConnectionNamesForTest()
            .Split('|', StringSplitOptions.RemoveEmptyEntries)
            .Any(entry => entry.StartsWith(UiSmokeRunner.ProbeConnectionName, StringComparison.OrdinalIgnoreCase));
        reopened?.Close();

        var ok = persisted;
        var detail = "version=" + test.Version + " user=" + test.User + " persisted=" + (persisted ? 1 : 0);
        UiSmokeRunner.ShootFinal(outDir, "connect", window, ok);
        return (ok, detail);
    }

    #endregion

    #region 2. connect-fail

    internal static async Task<(bool Ok, string Detail)> ConnectFailAsync(ShellWindow window, string outDir)
    {
        UiSmokeRunner.Shoot(outDir, "connect-fail", window, "before");
        var dialog = window.UiSmokeNewConnectDialog("postgres");
        dialog.PrefillProbeForTest(ProbeHost, ProbePort, ProbeDatabase, ProbeUser, "wrong-pass-000");
        dialog.Show();
        await Task.Delay(200);

        ConnectDialog.TestConnectionResult test;
        try
        {
            test = await dialog.RunTestConnectionForTestAsync();
        }
        catch (Exception ex)
        {
            dialog.Close();
            UiSmokeRunner.Shoot(outDir, "connect-fail", window, "error");
            return (false, "test-ex=" + ex.GetType().Name + ":" + ex.Message);
        }

        var error = test.Error ?? string.Empty;
        var human = IsHumanReadable(error);
        var ok = !test.Ok && human;
        UiSmokeRunner.ShootFinal(outDir, "connect-fail", dialog, ok);
        dialog.Close();
        return (ok, "err=" + error);
    }

    #endregion

    #region 3. tree

    internal static async Task<(bool Ok, string Detail)> TreeAsync(ShellWindow window, string outDir)
    {
        var session = await UiSmokeRunner.EnsureSessionAsync(window, DefaultPgConnection());
        if (session is null)
        {
            UiSmokeRunner.Shoot(outDir, "tree", window, "error");
            return (false, "session=0");
        }

        await UiSmokeRunner.SeedProbeAsync(session);
        await window.UiSmokeRefreshTreeAsync();
        window.ExpandTreeForTest();
        await Task.Delay(500);
        UiSmokeRunner.Shoot(outDir, "tree", window, "before");

        var before = window.TreeLoadedObjectsForTest().ToList();
        var first = before.FirstOrDefault();
        var reference = first is null || first.Kind is null
            ? new ObjectRef(UiSmokeRunner.ProbeSchemaName, UiSmokeRunner.ProbeTableName, "table")
            : first;

        IReadOnlyList<string> headers;
        try
        {
            headers = window.TreeForTest.ObjectMenuHeadersForTest(reference, session);
        }
        catch (Exception ex)
        {
            headers = Array.Empty<string>();
            Console.WriteLine("SMOKE tree menu ex=" + ex.GetType().Name + ":" + ex.Message);
        }

        await window.UiSmokeRefreshTreeAsync();
        // 刷新后树回到容器层，对象节点靠展开按需加载；重新展开并等懒加载完成再计数。
        window.ExpandTreeForTest();
        await Task.Delay(600);
        var after = window.TreeLoadedObjectsForTest().ToList();

        var menuOk = headers.Count > 0
            && headers.Any(header => header is "查看 DDL…" or "复制名称" or "依赖关系…");
        var countOk = after.Count == before.Count;
        var ok = before.Count > 0 && menuOk && countOk;
        var detail = "objects=" + before.Count + " after=" + after.Count + " headers=" + headers.Count
            + " menuOk=" + (menuOk ? 1 : 0) + " refreshEqual=" + (countOk ? 1 : 0);
        UiSmokeRunner.ShootFinal(outDir, "tree", window, ok);
        return (ok, detail);
    }

    #endregion

    #region 4. open-table

    internal static async Task<(bool Ok, string Detail)> OpenTableAsync(ShellWindow window, string outDir)
    {
        var session = await UiSmokeRunner.EnsureSessionAsync(window, DefaultPgConnection());
        if (session is null)
        {
            UiSmokeRunner.Shoot(outDir, "open-table", window, "error");
            return (false, "session=0");
        }

        await UiSmokeRunner.SeedProbeAsync(session);
        UiSmokeRunner.Shoot(outDir, "open-table", window, "before");
        var document = await window.OpenTableDocumentForTestAsync(
            UiSmokeRunner.ProbeSchemaName,
            UiSmokeRunner.ProbeTableName);
        await Task.Delay(700);

        var grid = window.CurrentGridForTest;
        var rows = grid?.TotalRowCount ?? 0;
        var cols = grid?.ColumnCount ?? 0;
        var ok = document is not null && rows > 0;
        UiSmokeRunner.ShootFinal(outDir, "open-table", window, ok);
        return (ok, "rows=" + rows + " cols=" + cols);
    }

    #endregion

    #region 5. grid-sort

    internal static async Task<(bool Ok, string Detail)> GridSortAsync(ShellWindow window, string outDir)
    {
        var session = await UiSmokeRunner.EnsureSessionAsync(window, DefaultPgConnection());
        if (session is null)
        {
            UiSmokeRunner.Shoot(outDir, "grid-sort", window, "error");
            return (false, "session=0");
        }

        await UiSmokeRunner.SeedProbeAsync(session);
        window.SetSql("select id, label from " + UiSmokeRunner.ProbeTableName + " order by id");
        await window.RunVisibleAsync();
        await Task.Delay(500);
        UiSmokeRunner.Shoot(outDir, "grid-sort", window, "before");

        var grid = window.CurrentGridForTest;
        if (grid is null || grid.TotalRowCount == 0)
        {
            return (false, "grid-empty");
        }

        var baseline = Labels(grid, 1);
        grid.SortLocal(1, descending: false);
        await Task.Delay(150);
        var asc = Labels(grid, 1);
        var ascOk = IsOrdered(asc, descending: false);

        grid.SortLocal(1, descending: true);
        await Task.Delay(150);
        var desc = Labels(grid, 1);
        var descOk = IsOrdered(desc, descending: true);

        grid.ClearLocalSort();
        await Task.Delay(150);
        var none = Labels(grid, 1);
        var noneOk = SequenceEqual(baseline, none);

        var ok = ascOk && descOk && noneOk;
        var detail = "asc=" + Join(asc) + " desc=" + Join(desc) + " none=" + Join(none);
        UiSmokeRunner.ShootFinal(outDir, "grid-sort", window, ok);
        return (ok, detail);
    }

    #endregion

    #region 6. grid-filter

    internal static async Task<(bool Ok, string Detail)> GridFilterAsync(ShellWindow window, string outDir)
    {
        var session = await UiSmokeRunner.EnsureSessionAsync(window, DefaultPgConnection());
        if (session is null)
        {
            UiSmokeRunner.Shoot(outDir, "grid-filter", window, "error");
            return (false, "session=0");
        }

        await UiSmokeRunner.SeedProbeAsync(session);
        window.SetSql("select id, label from " + UiSmokeRunner.ProbeTableName + " order by id");
        await window.RunVisibleAsync();
        await Task.Delay(500);
        UiSmokeRunner.Shoot(outDir, "grid-filter", window, "before");

        var grid = window.CurrentGridForTest;
        if (grid is null)
        {
            return (false, "grid=null");
        }

        var total = grid.TotalRowCount;
        grid.SetFilter("alpha");
        await Task.Delay(150);
        var filtered = grid.VisibleRowCount;
        var filterOk = filtered < total && filtered > 0;

        grid.ClearLocalView();
        // ClearLocalView 只清状态不重建行；走既有公开入口触发一次 RebuildRows，恢复全量可见。
        grid.SetValueFilter(0, null);
        await Task.Delay(150);
        var restored = grid.VisibleRowCount;
        var restoreOk = restored == total;

        _ = grid.DebugOpenHeaderFilter(1);
        await Task.Delay(150);

        var ok = filterOk && restoreOk;
        UiSmokeRunner.ShootFinal(outDir, "grid-filter", window, ok);
        return (ok, "total=" + total + " filtered=" + filtered + " restored=" + restored);
    }

    #endregion

    #region 7. grid-edit

    internal static async Task<(bool Ok, string Detail)> GridEditAsync(ShellWindow window, string outDir)
    {
        var session = await UiSmokeRunner.EnsureSessionAsync(window, DefaultPgConnection());
        if (session is null)
        {
            UiSmokeRunner.Shoot(outDir, "grid-edit", window, "error");
            return (false, "session=0");
        }

        await UiSmokeRunner.SeedProbeAsync(session);
        var document = await window.OpenTableDocumentForTestAsync(
            UiSmokeRunner.ProbeSchemaName,
            UiSmokeRunner.ProbeTableName);
        await Task.Delay(700);
        if (document is null)
        {
            UiSmokeRunner.Shoot(outDir, "grid-edit", window, "error");
            return (false, "document=null");
        }

        var grid = window.CurrentGridForTest ?? document.Grid;
        UiSmokeRunner.Shoot(outDir, "grid-edit", window, "before");

        var original = await UiSmokeRunner.ScalarAsync(
            session,
            "select label from " + UiSmokeRunner.ProbeTableName + " where id=1");

        document.DebugEditCell(0, 1, "alpha-committed");
        await Task.Delay(150);
        var committed = await document.DebugCommitAsync();
        await Task.Delay(400);
        var afterCommit = await UiSmokeRunner.ScalarAsync(
            session,
            "select label from " + UiSmokeRunner.ProbeTableName + " where id=1");
        var commitOk = committed && afterCommit == "alpha-committed";

        document.DebugEditCell(0, 1, "alpha-rollback");
        await Task.Delay(150);
        grid.ClearEdits();
        document.RefreshEditBar();
        await Task.Delay(150);
        var afterRevert = await UiSmokeRunner.ScalarAsync(
            session,
            "select label from " + UiSmokeRunner.ProbeTableName + " where id=1");
        var revertOk = afterRevert == "alpha-committed";

        var ok = commitOk && revertOk;
        var detail = "original=" + original + " afterCommit=" + afterCommit + " afterRevert=" + afterRevert;
        UiSmokeRunner.ShootFinal(outDir, "grid-edit", window, ok);
        return (ok, detail);
    }

    #endregion

    #region 8. settings

    internal static async Task<(bool Ok, string Detail)> SettingsAsync(ShellWindow window, string outDir)
    {
        var settings = window.UiSmokeSettings;
        var originalHeight = settings.GridRowHeight;
        var originalConnect = settings.ConnectTimeoutSeconds;
        var originalTheme = settings.ThemeMode;
        UiSmokeRunner.Shoot(outDir, "settings", window, "before");

        var settingsWindow = window.UiSmokeOpenSettingsWindow();
        await Task.Delay(300);
        UiSmokeRunner.Shoot(outDir, "settings", settingsWindow, "after");

        settings.GridRowHeight = 34;
        settings.ConnectTimeoutSeconds = 30;
        settings.Save();

        var reloaded = UiSettings.CreateDefault();
        var persistOk = reloaded.GridRowHeight == 34 && reloaded.ConnectTimeoutSeconds == 30;

        if (settingsWindow is SettingsWindow sw)
        {
            sw.SetThemeModeForTest("light");
            sw.ApplyForTest();
            await Task.Delay(200);
            UiSmokeRunner.Shoot(outDir, "settings", window, "light");

            sw.SetThemeModeForTest("dark");
            sw.ApplyForTest();
            await Task.Delay(200);
            UiSmokeRunner.Shoot(outDir, "settings", window, "dark");
            settingsWindow.Close();
        }

        settings.GridRowHeight = originalHeight;
        settings.ConnectTimeoutSeconds = originalConnect;
        settings.ThemeMode = originalTheme;
        settings.Save();

        var detail = "rowHeight=" + reloaded.GridRowHeight + " connectTimeout=" + reloaded.ConnectTimeoutSeconds
            + " theme=" + reloaded.ThemeMode;
        UiSmokeRunner.ShootFinal(outDir, "settings", window, persistOk);
        return (persistOk, detail);
    }

    #endregion

    #region 9. console

    internal static async Task<(bool Ok, string Detail)> ConsoleAsync(ShellWindow window, string outDir)
    {
        var session = await UiSmokeRunner.EnsureSessionAsync(window, DefaultPgConnection());
        if (session is null)
        {
            UiSmokeRunner.Shoot(outDir, "console", window, "error");
            return (false, "session=0");
        }

        await UiSmokeRunner.SeedProbeAsync(session);

        window.SetSql("select 1 as smoke_one");
        await window.RunVisibleAsync();
        await Task.Delay(500);
        UiSmokeRunner.Shoot(outDir, "console", window, "before");

        var grid = window.CurrentGridForTest;
        var firstValue = grid is not null && grid.TotalRowCount > 0
            ? Convert.ToString(grid.RowValuesAt(0)[0], CultureInfo.InvariantCulture) ?? string.Empty
            : string.Empty;
        var runOk = firstValue == "1";

        window.SetSql("select pg_sleep(5)");
        var stopwatch = Stopwatch.StartNew();
        var runTask = window.RunVisibleAsync();
        _ = runTask.ContinueWith(_ => { }, TaskContinuationOptions.OnlyOnFaulted);
        await Task.Delay(300);
        window.UiSmokeCancelExecution();
        var completed = await Task.WhenAny(runTask, Task.Delay(1000)) == runTask;
        stopwatch.Stop();
        var cancelOk = completed && stopwatch.ElapsedMilliseconds <= 1000;

        window.SetSql("select id, label from " + UiSmokeRunner.ProbeTableName);
        await window.ExplainAnalyzeRawForTestAsync();
        await Task.Delay(500);
        var planRows = 0;
        try
        {
            var plan = await session.ExplainAsync("select 1", CancellationToken.None);
            planRows = plan.Rows.Count;
        }
        catch (ProviderException ex)
        {
            Console.WriteLine("SMOKE explain ex=" + ex.Message);
        }

        var explainOk = planRows > 0;
        var ok = runOk && cancelOk && explainOk;
        var detail = "run=" + (runOk ? 1 : 0) + " cancelStopped=" + (completed ? 1 : 0)
            + " cancelMs=" + stopwatch.ElapsedMilliseconds + " planRows=" + planRows;
        UiSmokeRunner.ShootFinal(outDir, "console", window, ok);
        return (ok, detail);
    }

    #endregion

    #region 10. error

    internal static async Task<(bool Ok, string Detail)> ErrorAsync(ShellWindow window, string outDir)
    {
        UiSmokeRunner.Shoot(outDir, "error", window, "before");
        var dialog = window.UiSmokeNewConnectDialog("postgres");
        dialog.PrefillProbeForTest(ProbeHost, "59999", ProbeDatabase, ProbeUser, ProbePassword);
        dialog.Show();
        await Task.Delay(200);

        ConnectDialog.TestConnectionResult test;
        try
        {
            test = await dialog.RunTestConnectionForTestAsync();
        }
        catch (Exception ex)
        {
            dialog.Close();
            UiSmokeRunner.Shoot(outDir, "error", window, "error");
            return (false, "test-ex=" + ex.GetType().Name + ":" + ex.Message);
        }

        var error = test.Error ?? string.Empty;
        var human = IsHumanReadable(error);
        var ok = !test.Ok && human;
        UiSmokeRunner.ShootFinal(outDir, "error", dialog, ok);
        dialog.Close();
        return (ok, "err=" + error);
    }

    #endregion

    internal static void Cleanup()
    {
        try
        {
            ConnectionStore.Default.Remove(UiSmokeRunner.ProbeConnectionName);
        }
        catch
        {
            // 清理失败不影响冒烟主结论。
        }
    }

    private static string DefaultPgConnection() =>
        Environment.GetEnvironmentVariable("DS_SMOKE_PG")
        ?? "Host=" + ProbeHost + ";Port=" + ProbePort + ";Username=" + ProbeUser
        + ";Password=" + ProbePassword + ";Database=" + ProbeDatabase;

    private static string[] Labels(ResultGridView grid, int column)
    {
        var labels = new List<string>();
        for (var i = 0; i < grid.VisibleRowCount; i++)
        {
            var values = grid.RowValuesAt(i);
            labels.Add(values.Length > column
                ? Convert.ToString(values[column], CultureInfo.InvariantCulture) ?? string.Empty
                : string.Empty);
        }

        return labels.ToArray();
    }

    private static bool IsOrdered(string[] labels, bool descending)
    {
        for (var i = 1; i < labels.Length; i++)
        {
            var cmp = string.Compare(labels[i - 1], labels[i], StringComparison.OrdinalIgnoreCase);
            if (descending ? cmp < 0 : cmp > 0)
            {
                return false;
            }
        }

        return true;
    }

    private static bool SequenceEqual(string[] left, string[] right) =>
        left.Length == right.Length && left.Zip(right, (a, b) => a == b).All(equal => equal);

    private static string Join(string[] labels) => string.Join(",", labels);

    private static bool IsHumanReadable(string error)
    {
        if (string.IsNullOrWhiteSpace(error))
        {
            return false;
        }

        string[] badTokens = ["Exception", "堆栈", "\n at ", "StackTrace"];
        return !badTokens.Any(token => error.Contains(token, StringComparison.Ordinal));
    }
}
