using System.Globalization;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Export;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.SelfChecks.Shell.Smoke2;

/// <summary>
/// SMOKE2 全链路回归各步骤的具体驱动与断言。每步只调用既有公开/ForTest 入口，不改业务行为；
/// 断言失败如实返回 ok=0，不把“没崩”当通过。连不上库的步骤如实记录 session=0，不伪造证据。
/// </summary>
internal static class UiSmoke2Steps
{
    #region 连接与外壳

    internal static Task<(bool Ok, string Detail)> ShellReadyAsync(Smoke2Context context)
    {
        var count = context.Window.DocumentCountForTest;
        // 启动自带一个查询编辑器页签，基线计数 1；只断言无残留数据页签。
        var ok = count <= 1;
        return Task.FromResult((ok, "docs=" + count));
    }

    internal static async Task<(bool Ok, string Detail)> ConnectOkAsync(Smoke2Context context)
    {
        try
        {
            await UiSmoke2Runner.EnsureProbeAsync(context);
        }
        catch (Exception ex)
        {
            return (false, "probe-bootstrap=" + ex.GetType().Name + ":" + ex.Message);
        }

        var session = await UiSmoke2Runner.EnsureSessionAsync(context);
        if (session is null)
        {
            return (false, "session=0 provider=" + context.Provider);
        }

        context.Session = session;
        try
        {
            await session.PingAsync(CancellationToken.None);
            context.Schema = await UiSmoke2Runner.ResolveSchemaAsync(session, context.Provider);
            await UiSmoke2Runner.SeedProbeAsync(session, context.Schema);
            var ok = context.Window.SessionConnectedForTest;
            return (ok, "provider=" + context.Provider + " schema=" + context.Schema);
        }
        catch (Exception ex)
        {
            return (false, "ping/seed=" + ex.GetType().Name + ":" + ex.Message);
        }
    }

    internal static async Task<(bool Ok, string Detail)> ConnectFailAsync(Smoke2Context context)
    {
        var dialog = context.Window.UiSmokeNewConnectDialog(context.Provider);
        dialog.SelectProviderForTest(context.Provider);
        FillProbe(dialog, context.Provider, "wrong-pass-000");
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
            return (false, "test-ex=" + ex.GetType().Name + ":" + ex.Message);
        }

        var error = test.Error ?? string.Empty;
        var human = IsHumanReadable(error);
        var ok = !test.Ok && human;
        UiSmoke2Runner.Shoot(context.OutDir, "connect-fail", dialog, ok ? "edge" : "error");
        dialog.Close();
        return (ok, "err=" + error);
    }

    internal static async Task<(bool Ok, string Detail)> DialogFieldsAsync(Smoke2Context context)
    {
        var dialog = context.Window.UiSmokeNewConnectDialog(context.Provider);
        dialog.SelectProviderForTest(context.Provider);
        await Task.Delay(150);
        FillProbe(dialog, context.Provider, "88888888");
        // 与 connect-fail 一致：先把对话框挂到可视根走完布局与首帧绘制再截图。未 Show 的顶层窗口
        // 不参与 Measure/Arrange，Bounds 仍为 0，截图会被最小画布兜底成一张空白占位图。
        dialog.Show();
        await Task.Delay(200);

        var pages = dialog.PageCountForTest;
        var profile = dialog.ProfileForTest();
        // SQLite 走文件选择，不填文件时草稿构不成 Profile；分页可渲染即可作为本步判据。
        var ok = pages > 0;
        UiSmoke2Runner.ShootFinal(context.OutDir, "dialog-fields", dialog, ok);
        dialog.Close();
        return (ok, "pages=" + pages + " profile=" + (profile is not null ? 1 : 0));
    }

    #endregion

    #region 结构树

    internal static async Task<(bool Ok, string Detail)> TreeRefreshAsync(Smoke2Context context)
    {
        var session = await EnsureSeededAsync(context);
        if (session is null)
        {
            return (false, "session=0");
        }

        await context.Window.UiSmokeRefreshTreeAsync();
        context.Window.ExpandTreeForTest();
        await Task.Delay(600);
        var loaded = context.Window.TreeLoadedObjectsForTest().ToList();
        var ok = loaded.Count > 0;
        UiSmoke2Runner.ShootFinal(context.OutDir, "tree-refresh", context.Window, ok);
        return (ok, "objects=" + loaded.Count);
    }

    internal static async Task<(bool Ok, string Detail)> TreeSearchAsync(Smoke2Context context)
    {
        var session = await EnsureSeededAsync(context);
        if (session is null)
        {
            return (false, "session=0");
        }

        context.Window.SearchForTest(UiSmoke2Runner.ProbeTableName, activate: true);
        await Task.Delay(300);
        var selected = context.Window.SearchSelectedIndexForTest;
        var ok = selected >= 0;
        UiSmoke2Runner.ShootFinal(context.OutDir, "tree-search", context.Window, ok);
        return (ok, "selected=" + selected);
    }

    internal static async Task<(bool Ok, string Detail)> TreeMenuAsync(Smoke2Context context)
    {
        var session = await EnsureSeededAsync(context);
        if (session is null)
        {
            return (false, "session=0");
        }

        var reference = new ObjectRef(context.Schema, UiSmoke2Runner.ProbeTableName, "table");
        IReadOnlyList<string> headers;
        try
        {
            headers = context.Window.TreeForTest.ObjectMenuHeadersForTest(reference, session);
        }
        catch (Exception ex)
        {
            headers = Array.Empty<string>();
            Console.WriteLine("SMOKE2 tree menu ex=" + ex.GetType().Name + ":" + ex.Message);
        }

        var ok = headers.Count > 0 && headers.Any(header => header is "查看 DDL…" or "依赖关系…" or "复制名称");
        return (ok, "headers=" + headers.Count + " sample=" + string.Join("|", headers.Take(3)));
    }

    internal static async Task<(bool Ok, string Detail)> DdlPreviewAsync(Smoke2Context context)
    {
        var session = await EnsureSeededAsync(context);
        if (session is null)
        {
            return (false, "session=0");
        }

        var ddl = await context.Window.DebugDdlAsync(context.Schema, UiSmoke2Runner.ProbeTableName);
        var ok = !string.IsNullOrWhiteSpace(ddl) && ddl.Contains("columns=");
        UiSmoke2Runner.ShootFinal(context.OutDir, "ddl-preview", context.Window, ok);
        return (ok, ddl);
    }

    internal static async Task<(bool Ok, string Detail)> DependencyAsync(Smoke2Context context)
    {
        var session = await EnsureSeededAsync(context);
        if (session is null)
        {
            return (false, "session=0");
        }

        var result = await context.Window.DebugReferencingAsync(context.Schema, UiSmoke2Runner.ProbeTableName);
        var ok = !string.IsNullOrWhiteSpace(result) && !result.Contains("NO_DOC");
        UiSmoke2Runner.ShootFinal(context.OutDir, "dependency", context.Window, ok);
        return (ok, result);
    }

    internal static async Task<(bool Ok, string Detail)> ErDiagramAsync(Smoke2Context context)
    {
        var session = await EnsureSeededAsync(context);
        if (session is null)
        {
            return (false, "session=0");
        }

        var shot = Path.Combine(context.OutDir, "er-diagram.png");
        await context.Window.DiagramForTestAsync(context.Schema, shot);
        var ok = File.Exists(shot);
        return (ok, "shot=" + (ok ? 1 : 0));
    }

    #endregion

    #region 网格

    internal static async Task<(bool Ok, string Detail)> OpenTableAsync(Smoke2Context context)
    {
        var session = await EnsureSeededAsync(context);
        if (session is null)
        {
            return (false, "session=0");
        }

        var document = await context.Window.OpenTableDocumentForTestAsync(context.Schema, UiSmoke2Runner.ProbeTableName);
        await Task.Delay(700);
        var grid = context.Window.CurrentGridForTest;
        var rows = grid?.TotalRowCount ?? 0;
        var cols = grid?.ColumnCount ?? 0;
        var ok = document is not null && rows > 0;
        UiSmoke2Runner.ShootFinal(context.OutDir, "open-table", context.Window, ok);
        return (ok, "rows=" + rows + " cols=" + cols);
    }

    internal static async Task<(bool Ok, string Detail)> GridSortAsync(Smoke2Context context)
    {
        var session = await EnsureSeededAsync(context);
        if (session is null)
        {
            return (false, "session=0");
        }

        context.Window.SetSql("select id, label from " + Qualified(context) + " order by id");
        await context.Window.RunVisibleAsync();
        await Task.Delay(500);
        var grid = context.Window.CurrentGridForTest;
        if (grid is null || grid.TotalRowCount == 0)
        {
            return (false, "grid-empty");
        }

        var baseline = Labels(grid, 1);
        grid.SortLocal(1, descending: false);
        await Task.Delay(150);
        var asc = Labels(grid, 1);
        var ascOk = IsOrdered(asc, false);

        grid.SortLocal(1, descending: true);
        await Task.Delay(150);
        var desc = Labels(grid, 1);
        var descOk = IsOrdered(desc, true);

        grid.ClearLocalSort();
        await Task.Delay(150);
        var none = Labels(grid, 1);
        var noneOk = SequenceEqual(baseline, none);

        var ok = ascOk && descOk && noneOk;
        return (ok, "asc=" + string.Join(",", asc) + " desc=" + string.Join(",", desc));
    }

    internal static async Task<(bool Ok, string Detail)> GridFilterAsync(Smoke2Context context)
    {
        var session = await EnsureSeededAsync(context);
        if (session is null)
        {
            return (false, "session=0");
        }

        context.Window.SetSql("select id, label from " + Qualified(context) + " order by id");
        await context.Window.RunVisibleAsync();
        await Task.Delay(500);
        var grid = context.Window.CurrentGridForTest;
        if (grid is null)
        {
            return (false, "grid=null");
        }

        var total = grid.TotalRowCount;
        grid.SetFilter("alpha");
        await Task.Delay(150);
        var filtered = grid.VisibleRowCount;
        var filterOk = filtered > 0 && filtered < total;

        grid.ClearLocalView();
        grid.SetValueFilter(0, null);
        await Task.Delay(150);
        var restored = grid.VisibleRowCount;
        var restoreOk = restored == total;

        var ok = filterOk && restoreOk;
        return (ok, "total=" + total + " filtered=" + filtered + " restored=" + restored);
    }

    internal static async Task<(bool Ok, string Detail)> GridSelectAsync(Smoke2Context context)
    {
        var session = await EnsureSeededAsync(context);
        if (session is null)
        {
            return (false, "session=0");
        }

        var grid = await EnsureGridAsync(context);
        if (grid is null)
        {
            return (false, "grid=null");
        }

        grid.SelectCell(0, 0);
        await Task.Delay(150);
        var rowText = grid.CurrentRowText();
        var selected = grid.SelectedRowNumbersText();
        var ok = !string.IsNullOrWhiteSpace(rowText) || !string.IsNullOrWhiteSpace(selected);
        return (ok, "row=" + rowText + " selected=" + selected);
    }

    internal static async Task<(bool Ok, string Detail)> GridEditAsync(Smoke2Context context)
    {
        var session = await EnsureSeededAsync(context);
        if (session is null)
        {
            return (false, "session=0");
        }

        var document = await context.Window.OpenTableDocumentForTestAsync(context.Schema, UiSmoke2Runner.ProbeTableName);
        await Task.Delay(700);
        if (document is null)
        {
            return (false, "document=null");
        }

        var grid = context.Window.CurrentGridForTest ?? document.Grid;
        document.DebugEditCell(0, 1, "smoke2-committed");
        await Task.Delay(150);
        var committed = await document.DebugCommitAsync();
        await Task.Delay(400);
        var afterCommit = await UiSmoke2Runner.ScalarAsync(
            session, "select label from " + Qualified(context) + " where id=1");
        var commitOk = committed && afterCommit == "smoke2-committed";

        document.DebugEditCell(0, 1, "smoke2-revert");
        await Task.Delay(150);
        grid.ClearEdits();
        document.RefreshEditBar();
        await Task.Delay(150);
        var afterRevert = await UiSmoke2Runner.ScalarAsync(
            session, "select label from " + Qualified(context) + " where id=1");
        var revertOk = afterRevert == "smoke2-committed";

        var ok = commitOk && revertOk;
        return (ok, "afterCommit=" + afterCommit + " afterRevert=" + afterRevert);
    }

    internal static async Task<(bool Ok, string Detail)> ValueEditorAsync(Smoke2Context context)
    {
        var grid = await EnsureGridAsync(context);
        if (grid is null || grid.ColumnNames.Count == 0)
        {
            return (false, "grid-empty");
        }

        var editor = SqlExpressionEditorWindow.ForTest(grid.ColumnNames[0]);
        var preview = editor.PreviewForTest;
        var ok = !string.IsNullOrWhiteSpace(preview);
        return (ok, "preview=" + (preview ?? string.Empty).Length + " chars");
    }

    internal static async Task<(bool Ok, string Detail)> TransposeAsync(Smoke2Context context)
    {
        var grid = await EnsureGridAsync(context);
        if (grid is null)
        {
            return (false, "grid=null");
        }

        var window = GridTransposeWindow.ForTest(grid);
        var text = window.TextForTest;
        var ok = !string.IsNullOrWhiteSpace(text);
        return (ok, "text=" + (text ?? string.Empty).Length + " chars");
    }

    internal static async Task<(bool Ok, string Detail)> AggregateAsync(Smoke2Context context)
    {
        var grid = await EnsureGridAsync(context);
        if (grid is null || grid.ColumnCount == 0)
        {
            return (false, "grid-empty");
        }

        grid.SelectCell(0, 0);
        grid.EnableAllAggregators();
        var summary = grid.AggregationSummary;
        var multiLine = summary.Split('\n').Length > 1;
        var named = summary.Contains(grid.ColumnNames[0], StringComparison.Ordinal);
        grid.DisableAllAggregators();
        var ok = multiLine && named;
        return (ok, "summaryLines=" + summary.Split('\n').Length);
    }

    internal static Task<(bool Ok, string Detail)> ExportCsvAsync(Smoke2Context context)
    {
        var grid = context.Window.CurrentGridForTest;
        var result = grid?.Result;
        if (result is null || result.Columns.Count == 0)
        {
            return Task.FromResult((false, "result=null"));
        }

        var csv = ResultWriter.ToCsv(result);
        var ok = csv.Contains(result.Columns[0].Name, StringComparison.Ordinal);
        return Task.FromResult((ok, "bytes=" + csv.Length));
    }

    internal static Task<(bool Ok, string Detail)> ExportJsonAsync(Smoke2Context context)
    {
        var grid = context.Window.CurrentGridForTest;
        var result = grid?.Result;
        if (result is null || result.Columns.Count == 0)
        {
            return Task.FromResult((false, "result=null"));
        }

        var json = ResultWriter.ToJson(result);
        var ok = json.Contains("\"rows\"", StringComparison.Ordinal);
        return Task.FromResult((ok, "bytes=" + json.Length));
    }

    internal static Task<(bool Ok, string Detail)> ExportXlsxAsync(Smoke2Context context)
    {
        var grid = context.Window.CurrentGridForTest;
        var result = grid?.Result;
        if (result is null || result.Columns.Count == 0)
        {
            return Task.FromResult((false, "result=null"));
        }

        var bytes = ExcelResultWriter.ToBytes(result);
        var ok = bytes.Length > 0;
        return Task.FromResult((ok, "bytes=" + bytes.Length));
    }

    #endregion

    #region 控制台

    internal static async Task<(bool Ok, string Detail)> ConsoleExecuteAsync(Smoke2Context context)
    {
        var session = await EnsureSeededAsync(context);
        if (session is null)
        {
            return (false, "session=0");
        }

        context.Window.SetSql("select 1 as smoke_one");
        await context.Window.RunVisibleAsync();
        await Task.Delay(500);
        var grid = context.Window.CurrentGridForTest;
        var first = grid is not null && grid.TotalRowCount > 0
            ? Convert.ToString(grid.RowValuesAt(0)[0], CultureInfo.InvariantCulture) ?? string.Empty
            : string.Empty;
        var ok = first == "1";
        return (ok, "first=" + first);
    }

    internal static async Task<(bool Ok, string Detail)> ConsolePlanAsync(Smoke2Context context)
    {
        var session = await EnsureSeededAsync(context);
        if (session is null)
        {
            return (false, "session=0");
        }

        await context.Window.ExplainPlanRawForTestAsync();
        await Task.Delay(400);
        var plan = context.Window.LastPlanTextForTest;
        var ok = !string.IsNullOrWhiteSpace(plan);
        return (ok, "plan=" + plan.Length + " chars");
    }

    internal static Task<(bool Ok, string Detail)> ConsoleParamsAsync(Smoke2Context context)
    {
        context.Window.SetEditorTextForTest("select :a, @b from t");
        var summary = context.Window.ParameterKeysForTest();
        var ok = summary.Contains("params=2");
        return Task.FromResult((ok, summary));
    }

    internal static async Task<(bool Ok, string Detail)> TxCommitAsync(Smoke2Context context)
    {
        var session = await EnsureSeededAsync(context);
        if (session is null)
        {
            return (false, "session=0");
        }

        var qualified = Qualified(context);
        await session.BeginAsync(CancellationToken.None);
        await session.ExecuteAsync("update " + qualified + " set label='smoke2-commit' where id=1", CancellationToken.None);
        await session.CommitAsync(CancellationToken.None);
        var after = await UiSmoke2Runner.ScalarAsync(session, "select label from " + qualified + " where id=1");
        var ok = after == "smoke2-commit";
        return (ok, "after=" + after);
    }

    internal static async Task<(bool Ok, string Detail)> TxRollbackAsync(Smoke2Context context)
    {
        var session = await EnsureSeededAsync(context);
        if (session is null)
        {
            return (false, "session=0");
        }

        var qualified = Qualified(context);
        await session.BeginAsync(CancellationToken.None);
        await session.ExecuteAsync("update " + qualified + " set label='smoke2-rollback' where id=1", CancellationToken.None);
        await session.RollbackAsync(CancellationToken.None);
        var after = await UiSmoke2Runner.ScalarAsync(session, "select label from " + qualified + " where id=1");
        var ok = after == "alpha";
        return (ok, "after=" + after);
    }

    internal static async Task<(bool Ok, string Detail)> HistoryAsync(Smoke2Context context)
    {
        var session = await EnsureSeededAsync(context);
        if (session is null)
        {
            return (false, "session=0");
        }

        context.Window.SetSql("select 1 as smoke_history");
        await context.Window.RunVisibleAsync();
        await Task.Delay(300);
        var count = context.Window.HistoryCountForTest;
        var ok = count > 0;
        return (ok, "history=" + count);
    }

    internal static Task<(bool Ok, string Detail)> FormatSqlAsync(Smoke2Context context)
    {
        var input = "select  a, b  from  t where  x=1";
        context.Window.SetEditorTextForTest(input);
        context.Window.FormatSqlForTest();
        var formatted = context.Window.ActiveQueryTextForTest;
        var expected = SqlFormatter.Format(input);
        var ok = string.Equals(formatted, expected, StringComparison.Ordinal);
        return Task.FromResult((ok, "len=" + formatted.Length));
    }

    internal static Task<(bool Ok, string Detail)> SplitStmtsAsync(Smoke2Context context)
    {
        context.Window.SetEditorTextForTest("select 1; select 2;");
        var summary = context.Window.SplitConsoleStatementsForTest();
        var ok = summary.StartsWith("STMT=2", StringComparison.Ordinal);
        return Task.FromResult((ok, summary));
    }

    #endregion

    #region 设置 / 语言 / 帮助

    internal static async Task<(bool Ok, string Detail)> SettingsPersistAsync(Smoke2Context context)
    {
        var settings = context.Window.UiSmokeSettings;
        var originalHeight = settings.GridRowHeight;
        var originalTimeout = settings.ConnectTimeoutSeconds;
        try
        {
            settings.GridRowHeight = 34;
            settings.ConnectTimeoutSeconds = 30;
            settings.Save();

            var reloaded = UiSettingsCreateDefault();
            var ok = reloaded.GridRowHeight == 34 && reloaded.ConnectTimeoutSeconds == 30;
            return (ok, "rowHeight=" + reloaded.GridRowHeight + " connectTimeout=" + reloaded.ConnectTimeoutSeconds);
        }
        finally
        {
            settings.GridRowHeight = originalHeight;
            settings.ConnectTimeoutSeconds = originalTimeout;
            settings.Save();
            await Task.CompletedTask;
        }
    }

    internal static Task<(bool Ok, string Detail)> KeymapConflictAsync(Smoke2Context context)
    {
        var entries = new[]
        {
            ("editor.a", "Ctrl+E"),
            ("editor.b", "Ctrl+E"),
            ("editor.c", "Ctrl+K"),
        };
        var conflicts = KeymapCatalog.FindConflicts(entries);
        var ok = conflicts.Count == 1 && conflicts[0].ActionIds.Count == 2;
        return Task.FromResult((ok, "conflicts=" + conflicts.Count));
    }

    internal static async Task<(bool Ok, string Detail)> SettingsResetAsync(Smoke2Context context)
    {
        var window = context.Window.UiSmokeOpenSettingsWindow();
        if (window is not SettingsWindow settings)
        {
            window.Close();
            return (false, "window-type=0");
        }

        settings.DraftForTest.UiFontSize = 16;
        settings.SelectPageForTest(SettingsWindow.AppearancePageKey);
        settings.ResetCurrentPageForTest();
        var ok = Math.Abs(settings.DraftForTest.UiFontSize - 12) < 0.01;
        settings.Close();
        await Task.Delay(150);
        return (ok, "uiFontSize=" + settings.DraftForTest.UiFontSize);
    }

    internal static async Task<(bool Ok, string Detail)> LanguageSwitchAsync(Smoke2Context context)
    {
        var service = LocalizationService.Instance;
        service.Apply(Languages.EnUs);
        await Task.Delay(150);
        var en = service.CurrentLanguage == Languages.EnUs;
        service.Apply(Languages.ZhCn);
        await Task.Delay(150);
        var zh = service.CurrentLanguage == Languages.ZhCn;
        var ok = en && zh;
        return (ok, "en=" + (en ? 1 : 0) + " zh=" + (zh ? 1 : 0));
    }

    internal static async Task<(bool Ok, string Detail)> HelpShortcutsAsync(Smoke2Context context)
    {
        var window = context.Window.UiSmoke2OpenShortcutsForTest();
        window.Show();
        await Task.Delay(400);
        var entries = window.EntriesForTest.Count;
        var ok = entries > 0;
        UiSmoke2Runner.ShootFinal(context.OutDir, "help-shortcuts", window, ok);
        window.Close();
        return (ok, "entries=" + entries);
    }

    internal static async Task<(bool Ok, string Detail)> CloseAllAsync(Smoke2Context context)
    {
        context.Window.CloseAllDocumentsForTest();
        await Task.Delay(300);
        var count = context.Window.DocumentCountForTest;
        var ok = count == 0;
        return (ok, "docs=" + count);
    }

    #endregion

    #region 辅助

    private static async Task<IDbSession?> EnsureSeededAsync(Smoke2Context context)
    {
        var session = await UiSmoke2Runner.EnsureSessionAsync(context);
        if (session is null)
        {
            return null;
        }

        context.Session = session;
        if (string.IsNullOrEmpty(context.Schema))
        {
            context.Schema = await UiSmoke2Runner.ResolveSchemaAsync(session, context.Provider);
        }

        await UiSmoke2Runner.SeedProbeAsync(session, context.Schema);
        return session;
    }

    private static async Task<ResultGridView?> EnsureGridAsync(Smoke2Context context)
    {
        var session = await EnsureSeededAsync(context);
        if (session is null)
        {
            return null;
        }

        var document = await context.Window.OpenTableDocumentForTestAsync(context.Schema, UiSmoke2Runner.ProbeTableName);
        await Task.Delay(600);
        return context.Window.CurrentGridForTest ?? document?.Grid;
    }

    private static string Qualified(Smoke2Context context) =>
        UiSmoke2Runner.Qualified(context.Window.SessionForDebug!.Dialect, context.Schema, UiSmoke2Runner.ProbeTableName);

    private static void FillProbe(ConnectDialog dialog, string provider, string password)
    {
        var port = provider == "mysql" ? "33306" : provider == "sqlserver" ? "31433" : "54321";
        var user = provider == "mysql" ? "root" : provider == "sqlserver" ? "sa" : "postgres";
        dialog.PrefillProbeForTest("10.0.0.10", port, "datasurf_probe", user, password);
    }

    private static UiSettings UiSettingsCreateDefault() => DataSurf.Core.Settings.UiSettings.CreateDefault();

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

    private static bool IsHumanReadable(string error)
    {
        if (string.IsNullOrWhiteSpace(error))
        {
            return false;
        }

        string[] badTokens = ["Exception", "堆栈", "\n at ", "StackTrace"];
        return !badTokens.Any(token => error.Contains(token, StringComparison.Ordinal));
    }

    #endregion
}
