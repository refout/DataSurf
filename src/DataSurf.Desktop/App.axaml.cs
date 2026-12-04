using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using DataSurf.Core;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop;

/// <summary>应用本体。主题与 AvaloniaEdit 样式在 App.axaml 里声明，这里只负责开窗。</summary>
public partial class App : Application
{
    /// <summary>组合根建的会话宿主，由 DesktopShell 在启动前塞进来。</summary>
    internal static SessionHost? Host { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // 主题在开窗之前应用，避免首帧闪一下深色
            var settings = UiSettings.CreateDefault();
            if (Environment.GetEnvironmentVariable("DS_THEME") is { Length: > 0 } theme)
            {
                settings.DarkTheme = !theme.Equals("light", StringComparison.OrdinalIgnoreCase);
            }

            ThemeManager.Apply(settings);
            DataSurf.Core.Diagnostics.Log.SetLevel(settings.LogLevel);

            var window = new ShellWindow(Host ?? throw new InvalidOperationException("SessionHost 未注入"), settings);
            desktop.MainWindow = window;

            var shot = Environment.GetEnvironmentVariable("DS_UI_SHOT");
            if (!string.IsNullOrWhiteSpace(shot))
            {
                window.Opened += async (_, _) => await CaptureAsync(desktop, window, shot);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// 无人值守截图：连库、写 SQL、（可选）检查与执行，再把窗口渲成 PNG 后退出。
    /// 用来在没有手工点按的情况下复核界面真的长成什么样。
    /// </summary>
    private static async Task CaptureAsync(
        IClassicDesktopStyleApplicationLifetime desktop,
        ShellWindow window,
        string path)
    {
        var failed = 0;
        try
        {
            await Task.Delay(1500);

            var sql = Environment.GetEnvironmentVariable("DS_UI_SQL");
            if (!string.IsNullOrWhiteSpace(sql))
            {
                window.SetSql(sql);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_RUN") == "1")
            {
                // 自动连接是异步的，执行前先等会话就绪
                for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(100);
                }

                await window.RunVisibleAsync();
            }

            if (Environment.GetEnvironmentVariable("DS_UI_RESULTFILTER") is { Length: > 0 } resultFilter)
            {
                await Task.Delay(300);
                window.DebugFilterResult(resultFilter);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_RESULTSORT") is { Length: > 0 } resultSort)
            {
                await Task.Delay(300);
                window.DebugSortResult(int.Parse(resultSort));
            }

            if (Environment.GetEnvironmentVariable("DS_UI_LAYOUT") == "1")
            {
                window.LogLayout();
            }

            if (Environment.GetEnvironmentVariable("DS_UI_MENU") == "1")
            {
                window.OpenMenuForTest();
                await Task.Delay(600);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_HISTORY") == "1")
            {
                window.ShowHistoryForTest();
                await Task.Delay(300);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_TREE_MENU") == "1")
            {
                await window.OpenTreeMenuForTestAsync();
                await Task.Delay(600);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_COMPLETE") == "1")
            {
                var count = await window.CountCompletionsAsync();
                Console.WriteLine("COMPLETIONS=" + count);
                if (count == 0)
                {
                    failed = 1;
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_CHECK") == "1")
            {
                window.CheckVisible();
            }

            if (Environment.GetEnvironmentVariable("DS_UI_OPEN") is { Length: > 0 } open)
            {
                var openParts = open.Split('/', 2);
                await window.OpenTableDocumentForTestAsync(
                    openParts.Length == 2 ? openParts[0] : "public",
                    openParts[^1]);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_COLFILTER") is { Length: > 0 } colFilter)
            {
                // 格式：public/users:4:false
                var parts = colFilter.Split(':');
                var table = parts[0].Split('/', 2);
                var document = await window.OpenTableDocumentForTestAsync(
                    table.Length == 2 ? table[0] : "public",
                    table[^1]);
                await Task.Delay(600);
                if (document is not null)
                {
                    var column = int.Parse(parts.Length > 1 ? parts[1] : "0");
                    var value = parts.Length > 2 ? parts[2] : "false";
                    document.DebugFilterColumn(column, value);
                    if (Environment.GetEnvironmentVariable("DS_UI_COLFILTER2") is { Length: > 0 } second)
                    {
                        var secondParts = second.Split(':');
                        if (secondParts.Length == 2)
                        {
                            document.DebugFilterColumn(int.Parse(secondParts[0]), secondParts[1]);
                        }
                    }

                    if (Environment.GetEnvironmentVariable("DS_UI_COLFILTER_SORT") == "1")
                    {
                        await document.DebugSortColumnAsync(column);
                    }
                }

                await Task.Delay(400);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_COLDRAG") is { Length: > 0 } dragTarget)
            {
                // 格式：public/users:2:0（列序号 → 目标显示位置）
                var parts = dragTarget.Split(':');
                var table = parts[0].Split('/', 2);
                var dragDocument = await window.OpenTableDocumentForTestAsync(
                    table.Length == 2 ? table[0] : "public",
                    table[^1]);
                await Task.Delay(600);
                if (dragDocument is not null)
                {
                    await dragDocument.DebugDragColumnAsync(
                        int.Parse(parts.Length > 1 ? parts[1] : "1"),
                        int.Parse(parts.Length > 2 ? parts[2] : "0"));
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_MORE") is { Length: > 0 } moreTarget)
            {
                var moreParts = moreTarget.Split('/', 2);
                var moreDocument = await window.OpenTableDocumentForTestAsync(
                    moreParts.Length == 2 ? moreParts[0] : "public",
                    moreParts[^1]);
                await Task.Delay(600);
                if (moreDocument is not null)
                {
                    await moreDocument.DebugTakeMoreAsync();
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_COLUMNS") is { Length: > 0 } columnsTarget)
            {
                var parts = columnsTarget.Split('/', 2);
                var document = await window.OpenTableDocumentForTestAsync(
                    parts.Length == 2 ? parts[0] : "public",
                    parts[^1]);
                await Task.Delay(800);
                document?.DebugOpenColumns();
                await Task.Delay(600);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_DETAIL") is { Length: > 0 } target)
            {
                var parts = target.Split('/', 2);
                await window.ShowObjectDetailAsync(parts.Length == 2 ? parts[0] : "public", parts[^1]);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_DDL") == "1")
            {
                await window.DebugShowDdlAsync();
            }

            if (Environment.GetEnvironmentVariable("DS_UI_PACK") == "1")
            {
                var packWindow = new ConfigPackWindow(
                    DataSurf.Core.Connections.ConnectionStore.Default,
                    DataSurf.Core.Actions.CustomActionStore.Default,
                    DataSurf.Core.Connections.ConnectionStore.DefaultDirectory());
                packWindow.Show();
                await Task.Delay(500);
                if (Environment.GetEnvironmentVariable("DS_UI_PACK_SHOT") is { Length: > 0 } packShot)
                {
                    using var packBitmap = new RenderTargetBitmap(new PixelSize(780, 620), new Vector(96, 96));
                    packBitmap.Render(packWindow);
                    packBitmap.Save(packShot, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + packShot + " 780x620 pack");
                }

                packWindow.Close();
            }

            if (Environment.GetEnvironmentVariable("DS_UI_STATUS") == "1" && window.SessionForDebug is { } statusSession)
            {
                var statusWindow = StatusWindow.For(statusSession, statusSession.Descriptor);
                statusWindow.Show();
                await Task.Delay(1500);
                if (Environment.GetEnvironmentVariable("DS_UI_STATUS_SHOT") is { Length: > 0 } statusShot)
                {
                    using var statusBitmap = new RenderTargetBitmap(new PixelSize(880, 640), new Vector(96, 96));
                    statusBitmap.Render(statusWindow);
                    statusBitmap.Save(statusShot, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + statusShot + " 880x640 status");
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_SESSIONS") == "1")
            {
                for (var wait = 0; wait < 30 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(200);
                }

                if (window.SessionForDebug is { } sessionsSession)
                {
                    var sessionsWindow = SessionsWindow.ForTest(sessionsSession, "test");
                    sessionsWindow.Show();
                    await Task.Delay(1800);
                    Console.WriteLine("SESSIONS_SUMMARY=" + sessionsWindow.SummaryForTest);
                    if (Environment.GetEnvironmentVariable("DS_UI_SESSIONS_SHOT") is { Length: > 0 } sessionsShot)
                    {
                        using var sessionsBitmap = new RenderTargetBitmap(new PixelSize(1000, 660), new Vector(96, 96));
                        sessionsBitmap.Render(sessionsWindow);
                        sessionsBitmap.Save(sessionsShot, PngBitmapEncoderOptions.Default);
                        Console.WriteLine("SHOT=" + sessionsShot + " 1000x660 sessions");
                    }
                }
                else
                {
                    Console.WriteLine("SESSIONS=NO_SESSION");
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_ACTIONS") == "1")
            {
                var actionsWindow = window.DebugShowActions();
                actionsWindow.Show();
                await Task.Delay(500);
                if (Environment.GetEnvironmentVariable("DS_UI_ACTIONS_SHOT") is { Length: > 0 } actionsShot)
                {
                    using var actionsBitmap = new RenderTargetBitmap(new PixelSize(760, 620), new Vector(96, 96));
                    actionsBitmap.Render(actionsWindow);
                    actionsBitmap.Save(actionsShot, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + actionsShot + " 760x620 actions");
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_SCHEMACMP") == "1")
            {
                var compareWindow = window.DebugShowSchemaCompare();
                compareWindow.Show();
                await Task.Delay(600);
                if (Environment.GetEnvironmentVariable("DS_UI_SCHEMACMP_SHOT") is { Length: > 0 } compareShot)
                {
                    using var compareBitmap = new RenderTargetBitmap(new PixelSize(900, 640), new Vector(96, 96));
                    compareBitmap.Render(compareWindow);
                    compareBitmap.Save(compareShot, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + compareShot + " 900x640 schemacmp");
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_EDIT_CONN") is { Length: > 0 } editConnection)
            {
                var dialog = window.CreateEditDialogForTest(editConnection);
                if (dialog is not null)
                {
                    dialog.Show();
                    await Task.Delay(600);
                    if (Environment.GetEnvironmentVariable("DS_UI_EDIT_CONN_SHOT") is { Length: > 0 } editShot)
                    {
                        using var editBitmap = new RenderTargetBitmap(new PixelSize(600, 660), new Vector(96, 96));
                        editBitmap.Render(dialog);
                        editBitmap.Save(editShot, PngBitmapEncoderOptions.Default);
                        Console.WriteLine("SHOT=" + editShot + " 600x660 editconn");
                    }

                    dialog.Close();
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_SCHEMA_PICK") is { Length: > 0 } schemaPick)
            {
                var picker = await window.CreateSchemaPickerForTestAsync(schemaPick);
                if (picker is not null)
                {
                    await Task.Delay(500);
                    if (Environment.GetEnvironmentVariable("DS_UI_SCHEMA_PICK_SHOT") is { Length: > 0 } pickShot)
                    {
                        using var pickBitmap = new RenderTargetBitmap(new PixelSize(440, 540), new Vector(96, 96));
                        pickBitmap.Render(picker);
                        pickBitmap.Save(pickShot, PngBitmapEncoderOptions.Default);
                        Console.WriteLine("SHOT=" + pickShot + " 440x540 schemapick");
                    }

                    picker.Close();
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_SCHEMA_EDIT") is { Length: > 0 } schemaTarget)
            {
                var parts = schemaTarget.Split('/', 2);
                var editorWindow = await window.DebugShowSchemaEditorAsync(
                    parts.Length == 2 ? parts[0] : "public",
                    parts[^1]);
                if (editorWindow is not null
                    && Environment.GetEnvironmentVariable("DS_UI_SCHEMA_SHOT") is { Length: > 0 } schemaShot)
                {
                    await Task.Delay(400);
                    using var schemaBitmap = new RenderTargetBitmap(new PixelSize(860, 720), new Vector(96, 96));
                    schemaBitmap.Render(editorWindow);
                    schemaBitmap.Save(schemaShot, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + schemaShot + " 860x720 schema");
                    editorWindow.Close();
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_IMPORT") is { Length: > 0 } importTarget)
            {
                var parts = importTarget.Split('/', 2);
                var importWindow = await window.DebugShowImportAsync(
                    parts.Length == 2 ? parts[0] : "public",
                    parts[^1],
                    Environment.GetEnvironmentVariable("DS_UI_IMPORT_FILE") ?? string.Empty);
                if (importWindow is not null
                    && Environment.GetEnvironmentVariable("DS_UI_IMPORT_SHOT") is { Length: > 0 } importShot)
                {
                    await Task.Delay(400);
                    using var importBitmap = new RenderTargetBitmap(new PixelSize(820, 700), new Vector(96, 96));
                    importBitmap.Render(importWindow);
                    importBitmap.Save(importShot, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + importShot + " 820x700 import");
                    importWindow.Close();
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_EDIT") is { Length: > 0 } edited)
            {
                window.DebugEditCell(0, 1, edited);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_COMMIT") == "1")
            {
                var committed = await window.DebugCommitAsync();
                Console.WriteLine("COMMIT=" + (committed ? "PASS" : "FAIL"));
                if (!committed)
                {
                    failed = 1;
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_TABLE_EDIT") is { Length: > 0 } tableEdit)
            {
                var parts = tableEdit.Split(':', 2);
                await window.TableEditForTestAsync("public", parts[0], 0, int.Parse((parts.Length > 1 ? parts[1] : "1")), "edited-by-selfcheck");
                await Task.Delay(200);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_TABLE_COMMIT") == "1")
            {
                await window.TableCommitForTestAsync();
                await Task.Delay(300);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_FILE_OPEN") is { Length: > 0 } fileOpen)
            {
                await window.OpenFileForTestAsync(fileOpen);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_FILE_SAVE") is { Length: > 0 } fileSave)
            {
                await window.SaveFileForTestAsync(fileSave);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_OUTLINE") == "1")
            {
                window.ShowOutlineForTest();
                await Task.Delay(200);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_TREE_FILTER") is { Length: > 0 } treeFilter)
            {
                window.TreeFilterForTest(treeFilter);
                await Task.Delay(300);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_ER") is { Length: > 0 } erContainer)
            {
                await window.DiagramForTestAsync(erContainer, Environment.GetEnvironmentVariable("DS_UI_ER_SHOT") ?? Path.Combine(Path.GetTempPath(), "ds-er.png"));
            }

            if (Environment.GetEnvironmentVariable("DS_UI_FHIST") is { Length: > 0 } historyFile)
            {
                await window.FileHistoryForTestAsync(historyFile);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_QDOC") is { Length: > 0 } quickDoc)
            {
                var qdParts = quickDoc.Split('/', 2);
                await window.QuickDocForTestAsync(qdParts.Length == 2 ? qdParts[0] : "public", qdParts[^1]);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_QDOC_COL") is { Length: > 0 } quickDocColumn)
            {
                // 格式：public/users:email
                var parts = quickDocColumn.Split(':');
                var table = parts[0].Split('/', 2);
                await window.ColumnDocForTestAsync(
                    table.Length == 2 ? table[0] : "public",
                    table[^1],
                    parts.Length > 1 ? parts[1] : "id");
            }

            if (Environment.GetEnvironmentVariable("DS_UI_WHERE") is { Length: > 0 } whereClause)
            {
                var whereParts = whereClause.Split(':', 2);
                var whereTarget = whereParts[0].Split('/', 2);
                await window.WhereForTestAsync(
                    whereTarget.Length == 2 ? whereTarget[0] : "public",
                    whereTarget[^1],
                    whereParts.Length == 2 ? whereParts[1] : string.Empty);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_FK") is { Length: > 0 } foreignKey)
            {
                var fkParts = foreignKey.Split(':', 2);
                var fkTarget = fkParts[0].Split('/', 2);
                await window.ForeignKeyForTestAsync(
                    fkTarget.Length == 2 ? fkTarget[0] : "public",
                    fkTarget[^1],
                    fkParts.Length == 2 ? fkParts[1] : string.Empty);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_FILTER") is { Length: > 0 } filter)
            {
                window.FilterTableForTest(filter);
                await Task.Delay(200);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_SEARCH") is { Length: > 0 } search)
            {
                window.SearchForTest(search, Environment.GetEnvironmentVariable("DS_UI_SEARCH_ACT") == "1");
                await Task.Delay(300);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_COPY") is { Length: > 0 } copy)
            {
                await window.CopyRowForTestAsync(copy == "update");
            }

            if (Environment.GetEnvironmentVariable("DS_UI_TIP") == "1")
            {
                window.ShowDiagnosticTip();
            }

            if (Environment.GetEnvironmentVariable("DS_UI_FIX") == "1")
            {
                Console.WriteLine("FIX=" + window.ApplyFirstSuggestionForTest());
                await Task.Delay(300);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_DISMISS") == "1")
            {
                Console.WriteLine("DISMISS remaining=" + window.DismissFirstHintForTest());
                await Task.Delay(300);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_NEWTAB") is { Length: > 0 } newTabText)
            {
                Console.WriteLine("NEWTAB index=" + window.AddQueryTabForTest(newTabText) + " count=" + window.DocumentTabCount);
                await Task.Delay(300);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_RESULTTAB") is { Length: > 0 } resultTab)
            {
                window.ShowResultTabForTest(resultTab);
                await Task.Delay(300);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_THEME_SWITCH") == "1")
            {
                window.ToggleThemeForTest();
                await Task.Delay(600);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_SETTINGS") == "1")
            {
                var dialog = window.CreateSettingsForTest();
                dialog.Show();
                await Task.Delay(500);
                using var settingsBitmap = new RenderTargetBitmap(new PixelSize(520, 780), new Vector(96, 96));
                settingsBitmap.Render(dialog);
                settingsBitmap.Save(path, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + path + " 520x780 settings");
                dialog.Close();
                Console.WriteLine("UI_SHOT=PASS");
                desktop.Shutdown(0);
                return;
            }

            if (Environment.GetEnvironmentVariable("DS_UI_CLOSEALL") == "1")
            {
                window.CloseAllDocumentsForTest();
                await Task.Delay(300);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_SEARCH_ALL") is { Length: > 0 } searchAll)
            {
                await window.SearchHiddenForTestAsync(searchAll);
                await Task.Delay(400);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_HIDE_SCHEMA") is { Length: > 0 } hideSchema)
            {
                await window.HideSchemaForTestAsync(hideSchema);
                Console.WriteLine("HIDDEN=" + window.HiddenSchemasForTest());
                await Task.Delay(600);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_SHOW_SCHEMAS") == "1")
            {
                await window.ShowAllSchemasForTestAsync();
                Console.WriteLine("HIDDEN=" + window.HiddenSchemasForTest());
                await Task.Delay(600);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_LOB") == "1")
            {
                window.ShowLargeObjectForTest();
                await Task.Delay(500);
                if (window.LargeObjectWindowForTest() is { } lobWindow)
                {
                    using var lobBitmap = new RenderTargetBitmap(new PixelSize(820, 620), new Vector(96, 96));
                    lobBitmap.Render(lobWindow);
                    var lobPath = Path.Combine(Path.GetDirectoryName(path) ?? ".", "ds-lob.png");
                    lobBitmap.Save(lobPath, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + lobPath + " lob");
                    lobWindow.Close();
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_PLANCMP") == "1")
            {
                window.ShowPlanCompareForTest();
                await Task.Delay(500);
                if (window.PlanCompareWindowForTest() is { } planWindow)
                {
                    using var planBitmap = new RenderTargetBitmap(new PixelSize(980, 600), new Vector(96, 96));
                    planBitmap.Render(planWindow);
                    var planPath = Path.Combine(Path.GetDirectoryName(path) ?? ".", "ds-plan-compare.png");
                    planBitmap.Save(planPath, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + planPath + " plancmp");
                    planWindow.Close();
                }

                Console.WriteLine("PLANCMP=" + window.PlanCompareSummaryForTest());
            }

            if (Environment.GetEnvironmentVariable("DS_UI_COMPARE") == "1")
            {
                await window.RunCompareForTestAsync();
                await Task.Delay(600);
                if (window.CompareWindowForTest() is { } compareWindow)
                {
                    using var compareBitmap = new RenderTargetBitmap(new PixelSize(900, 560), new Vector(96, 96));
                    compareBitmap.Render(compareWindow);
                    var comparePath = Path.Combine(Path.GetDirectoryName(path) ?? ".", "ds-compare-window.png");
                    compareBitmap.Save(comparePath, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + comparePath + " compare");
                    compareWindow.Close();
                }

                Console.WriteLine("COMPARE=" + window.CompareSummaryForTest());
            }

            if (Environment.GetEnvironmentVariable("DS_UI_PARAMS") == "1")
            {
                var dialog = new ParameterDialog(new[] { "name", "1" });
                dialog.Show();
                await Task.Delay(500);
                using var paramBitmap = new RenderTargetBitmap(new PixelSize(460, 260), new Vector(96, 96));
                paramBitmap.Render(dialog);
                var paramPath = Path.Combine(Path.GetDirectoryName(path) ?? ".", "ds-params-dialog.png");
                paramBitmap.Save(paramPath, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + paramPath + " params");
                dialog.Close();
            }

            if (Environment.GetEnvironmentVariable("DS_UI_DIAG") == "1")
            {
                var diag = new DiagnosticsWindow();
                diag.Show();
                await Task.Delay(500);
                using var diagBitmap = new RenderTargetBitmap(new PixelSize(560, 460), new Vector(96, 96));
                diagBitmap.Render(diag);
                var diagPath = Path.Combine(Path.GetDirectoryName(path) ?? ".", "ds-diag-dialog.png");
                diagBitmap.Save(diagPath, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + diagPath + " diagnostics");
                diag.Close();
            }

            if (Environment.GetEnvironmentVariable("DS_UI_AUDIT") == "1")
            {
                window.ShowAuditForTest();
                Console.WriteLine("AUDIT_ROWS=" + window.AuditRowCountForTest());
                await Task.Delay(600);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_TREE_EXPAND") == "1")
            {
                window.ExpandTreeForTest();
                await Task.Delay(900);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_SAVED") == "1")
            {
                Console.WriteLine("SAVED=" + window.SavedConnectionNamesForTest());
            }

            if (Environment.GetEnvironmentVariable("DS_UI_CONNECT_SAVED") is { Length: > 0 } savedConnect)
            {
                foreach (var savedName in savedConnect.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    await window.ConnectSavedForTestAsync(savedName);
                    await Task.Delay(1200);
                }

                await Task.Delay(1500);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_RECONNECT_FLOW") is { Length: > 0 } reconnectMode)
            {
                var name = Environment.GetEnvironmentVariable("DS_UI_RECONNECT_NAME") ?? "reconn";
                await window.ConnectSavedForTestAsync(name);
                for (var wait = 0; wait < 50 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(200);
                }

                Console.WriteLine("CONNECT_STATUS=" + window.StatusForTest);
                await Task.Delay(500);
                if (reconnectMode is "drop" or "drop-tx")
                {
                    var transactional = reconnectMode == "drop-tx";
                    if (transactional)
                    {
                        Console.WriteLine("BEGIN=" + await window.BeginTransactionForTestAsync());
                    }

                    await Task.Delay(4200);
                    window.SetSql("select 1 as before_reconnect");
                    await window.RunVisibleAsync();
                    Console.WriteLine("DROP_STATUS=" + window.StatusForTest);
                    Console.WriteLine("RECONNECT_VISIBLE=" + window.ReconnectVisibleForTest);
                    if (transactional)
                    {
                        await window.ReconnectForTestAsync();
                        Console.WriteLine("RECONNECT_STATUS=" + window.StatusForTest);
                        Console.WriteLine("RECONNECT_VISIBLE_AFTER=" + window.ReconnectVisibleForTest);
                        desktop.Shutdown(0);
                        return;
                    }

                    await Task.Delay(7000);
                    await window.ReconnectForTestAsync();
                    Console.WriteLine("RECONNECT_STATUS=" + window.StatusForTest);
                    Console.WriteLine("RECONNECT_VISIBLE_AFTER=" + window.ReconnectVisibleForTest);
                    Console.WriteLine("QUERY_AFTER=" + await window.RunSqlForTestAsync("select 42 as after_reconnect"));
                    desktop.Shutdown(0);
                    return;
                }

                if (reconnectMode == "tx")
                {
                    Console.WriteLine("BEGIN=" + await window.BeginTransactionForTestAsync());
                    await window.ReconnectForTestAsync();
                    Console.WriteLine("RECONNECT_STATUS=" + window.StatusForTest);
                    await window.RollbackForTestAsync();
                }
                else
                {
                    await window.ReconnectForTestAsync();
                    Console.WriteLine("RECONNECT_STATUS=" + window.StatusForTest);
                    Console.WriteLine("QUERY_AFTER=" + await window.RunSqlForTestAsync("select 42 as reconnected"));
                }

                Console.WriteLine("RECONNECT_DONE");
                desktop.Shutdown(0);
                return;
            }

            if (Environment.GetEnvironmentVariable("DS_UI_CONNECT") is { Length: > 0 } connectProvider)
            {
                if (Environment.GetEnvironmentVariable("DS_UI_CONNECT_DUP") is { Length: > 0 } duplicateName)
                {
                    var probe = window.CreateConnectDialogForTest(connectProvider);
                    Console.WriteLine("DUP=" + (probe.DuplicateMessage(duplicateName) ?? "NONE"));
                    probe.Close();
                    desktop.Shutdown(0);
                    return;
                }

                var dialog = window.CreateConnectDialogForTest(connectProvider);
                if (Environment.GetEnvironmentVariable("DS_UI_CONNECT_TRANSPORT") == "1")
                {
                    if (Environment.GetEnvironmentVariable("DS_UI_CONNECT_GROUPS") == "1")
                    {
                        dialog.EnableTransportGroups();
                    }
                    else
                    {
                        dialog.ExpandTransport();
                    }
                }

                dialog.Show();
                await Task.Delay(500);
                using var dialogBitmap = new RenderTargetBitmap(new PixelSize(600, 660), new Vector(96, 96));
                dialogBitmap.Render(dialog);
                dialogBitmap.Save(path, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + path + " 600x660 dialog=" + connectProvider);
                dialog.Close();
                Console.WriteLine("UI_SHOT=PASS");
                desktop.Shutdown(0);
                return;
            }

            await Task.Delay(800);

            var width = (int)Math.Max(window.Bounds.Width, 320);
            var height = (int)Math.Max(window.Bounds.Height, 240);
            using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
            bitmap.Render(window);
            bitmap.Save(path, PngBitmapEncoderOptions.Default);
            Console.WriteLine("SHOT=" + path + " " + width + "x" + height);
        }
        catch (Exception ex)
        {
            failed = 1;
            Console.WriteLine("SHOT_FAIL=" + ex.GetType().Name + ":" + ex.Message);
        }

        Console.WriteLine(failed == 0 ? "UI_SHOT=PASS" : "UI_SHOT=FAIL");
        desktop.Shutdown(failed);
    }
}





