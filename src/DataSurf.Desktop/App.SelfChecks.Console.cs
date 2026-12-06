using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;

namespace DataSurf.Desktop;

public partial class App
{
    private static async Task<(bool Stop, int Failed)> RunEditorConsoleChecksAsync(
        ShellWindow window,
        string path,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        var selfCheckFailed = 0;
        if (Environment.GetEnvironmentVariable("DS_UI_NAV") == "1")
        {
            Console.WriteLine("NAV " + window.DebugNavigation());
            await Task.Delay(200);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_ANALYTICS") is { Length: > 0 } analytics)
        {
            Console.WriteLine("ANALYTICS " + await window.DebugGridAnalyticsAsync("public", analytics));
            await Task.Delay(200);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_SQLTEMPLATES") == "1")
        {
            Console.WriteLine("SQLTEMPLATES " + window.DebugSqlTemplates());
            await Task.Delay(200);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_BULKTABS") == "1")
        {
            Console.WriteLine("BULKTABS " + window.DebugBulkTabs());
            await Task.Delay(200);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_EXTFMT") is { Length: > 0 } extFormat)
        {
            Console.WriteLine("EXTFMT " + await window.DebugExtendedFormatsAsync("public", extFormat));
            await Task.Delay(200);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_FIND") == "1")
        {
            Console.WriteLine("FIND " + window.DebugFindReplace());
            await Task.Delay(400);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_TABPOLICY") == "1")
        {
            Console.WriteLine("TABPOLICY " + window.DebugTabPolicies());
            await Task.Delay(300);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_WORKSPACE") == "1")
        {
            Console.WriteLine("WORKSPACE " + await window.DebugWorkspaceAsync());
            await Task.Delay(300);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_TABLE_GRID") is { Length: > 0 } tableGrid)
        {
            var parts = tableGrid.Split(':', 2);
            await window.TableGridOpsForTestAsync("public", parts[0]);
            await Task.Delay(300);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_PAGE") is { Length: > 0 } pageTarget)
        {
            var pageParts = pageTarget.Split(':', 2);
            await window.PageForTestAsync("public", pageParts[0], pageParts.Length > 1 ? int.Parse(pageParts[1]) : 1);
            await Task.Delay(300);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_GOTOPAGE") is { Length: > 0 } gotoPageTarget)
        {
            var gotoParts = gotoPageTarget.Split(':', 2);
            await window.PageToForTestAsync(
                "public",
                gotoParts[0],
                gotoParts.Length > 1 ? int.Parse(gotoParts[1]) : 1);
            await Task.Delay(300);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_COUNT") is { Length: > 0 } countTarget)
        {
            await window.CountForTestAsync("public", countTarget);
            await Task.Delay(200);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_LASTPAGE") is { Length: > 0 } lastPageTarget)
        {
            await window.LastPageForTestAsync("public", lastPageTarget);
            await Task.Delay(300);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_TABLESQL") is { Length: > 0 } tableSqlTarget)
        {
            await window.TableSqlForTestAsync("public", tableSqlTarget);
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

        if (Environment.GetEnvironmentVariable("DS_UI_CELLSQL") == "1")
        {
            window.CurrentGridForTest.SelectCell(0, 0);
            Console.WriteLine(window.CurrentGridForTest.DebugCellSql());
            Console.WriteLine(window.CurrentGridForTest.DebugCellWhere());
            Console.WriteLine("COLNAMES " + window.CurrentGridForTest.ColumnNameListText());
        }

        if (Environment.GetEnvironmentVariable("DS_UI_EXTRACTOR") is { Length: > 0 })
        {
            var (extractorColumns, extractorRows, extractorIndex) = window.CurrentGridForTest.BuildExtractor();
            var extractorWindow = GridExtractorWindow.ForTest(
                "结果", extractorColumns, extractorRows, extractorIndex);
            extractorWindow.Show();
            await Task.Delay(300);
            Console.WriteLine("EXTRACTOR " + extractorWindow.SummaryForTest);
            if (Environment.GetEnvironmentVariable("DS_UI_EXTRACTOR_SHOT") is { Length: > 0 } extractorShot)
            {
                using var extractorBitmap = new RenderTargetBitmap(new PixelSize(640, 560), new Vector(96, 96));
                extractorBitmap.Render(extractorWindow);
                extractorBitmap.Save(extractorShot, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + extractorShot + " 640x560 extractor");
            }

            extractorWindow.Close();
        }

        if (Environment.GetEnvironmentVariable("DS_UI_CELLFMT") is { Length: > 0 } cellFormatInput)
        {
            var jsonOk = CellTextWindow.TryFormat(cellFormatInput, out var jsonText);
            var xmlOk = CellTextWindow.TryFormat("<a><b>1</b></a>", out _);
            var plainOk = CellTextWindow.TryFormat("plain", out _);
            Console.WriteLine("CELLFMT json=" + (jsonOk ? 1 : 0)
                                               + " lines=" + jsonText.Split('\n').Length
                                               + " xml=" + (xmlOk ? 1 : 0)
                                               + " plain=" + (plainOk ? 1 : 0));
        }
        return (false, selfCheckFailed);
    }

    private static async Task<(bool Stop, int Failed)> RunConsoleChecksAsync(
        ShellWindow window,
        string path,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        var selfCheckFailed = 0;
        if (Environment.GetEnvironmentVariable("DS_UI_SETTINGS") == "1")
        {
            var dialog = window.CreateSettingsForTest();
            dialog.Show();
            SettingsWindow? settingsWindow = dialog as SettingsWindow;
            await Task.Delay(500);

            if (settingsWindow is not null)
            {
                if (Environment.GetEnvironmentVariable("DS_UI_SETTINGS_PAGE") is { Length: > 0 } settingsPage)
                {
                    settingsWindow.SelectPageForTest(settingsPage);
                    await Task.Delay(300);
                }

                Console.WriteLine("SETTINGS_TREE_NODES=" + settingsWindow.NodeCountForTest);
                Console.WriteLine("SETTINGS_LOCKED=" + settingsWindow.LockedCountForTest);
                Console.WriteLine("SETTINGS_LOCK_SUMMARY=" + settingsWindow.LockSummaryForTest);
                Console.WriteLine("SETTINGS_PENDING=" + (settingsWindow.HasPendingChangesForTest ? 1 : 0));

                using (var defaultBitmap = new RenderTargetBitmap(new PixelSize(920, 660), new Vector(96, 96)))
                {
                    defaultBitmap.Render(dialog);
                    defaultBitmap.Save(path, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + path + " 920x660 settings");
                }

                var searchQuery = Environment.GetEnvironmentVariable("DS_UI_SETTINGS_SEARCH");
                if (!string.IsNullOrWhiteSpace(searchQuery))
                {
                    settingsWindow.SetSearchQueryForTest(searchQuery);
                    await Task.Delay(300);
                    Console.WriteLine("SETTINGS_SEARCH_RESULTS=" + settingsWindow.SearchResultCountForTest);
                    if (Environment.GetEnvironmentVariable("DS_UI_SETTINGS_SEARCH_SHOT") is { Length: > 0 } searchShot)
                    {
                        using var searchBitmap = new RenderTargetBitmap(new PixelSize(920, 660), new Vector(96, 96));
                        searchBitmap.Render(dialog);
                        searchBitmap.Save(searchShot, PngBitmapEncoderOptions.Default);
                        Console.WriteLine("SHOT=" + searchShot + " 920x660 settings-search");
                    }
                }

                // 主题截图前清空搜索，保证落在默认外观页。
                settingsWindow.SetSearchQueryForTest(string.Empty);

                var theme = Environment.GetEnvironmentVariable("DS_UI_SETTINGS_THEME");
                if (theme is { Length: > 0 })
                {
                    settingsWindow.SetThemeModeForTest(theme);
                    await Task.Delay(300);
                    Console.WriteLine("SETTINGS_THEME=" + settingsWindow.ThemeModeForTest
                        + " DARK=" + (settingsWindow.IsDarkForTest ? 1 : 0));
                    var themeShot = theme.Equals("light", StringComparison.OrdinalIgnoreCase)
                        ? Environment.GetEnvironmentVariable("DS_UI_SETTINGS_LIGHT_SHOT")
                        : Environment.GetEnvironmentVariable("DS_UI_SETTINGS_DARK_SHOT");
                    if (themeShot is { Length: > 0 })
                    {
                        using var themeBitmap = new RenderTargetBitmap(new PixelSize(920, 660), new Vector(96, 96));
                        themeBitmap.Render(dialog);
                        themeBitmap.Save(themeShot, PngBitmapEncoderOptions.Default);
                        Console.WriteLine("SHOT=" + themeShot + " 920x660 settings-theme");
                    }
                }

                if (Environment.GetEnvironmentVariable("DS_UI_SETTINGS_APPLY") == "1")
                {
                    var applied = settingsWindow.ApplyForTest();
                    Console.WriteLine("SETTINGS_APPLIED=" + (applied ? "PASS" : "FAIL"));
                    if (!applied)
                    {
                        selfCheckFailed = 1;
                    }
                }
            }

            dialog.Close();
            Console.WriteLine("UI_SHOT=PASS");
            return (true, selfCheckFailed);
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

        if (Environment.GetEnvironmentVariable("DS_UI_CONNECT_SAVED") is { Length: > 0 } savedConnect)
        {
            foreach (var savedName in savedConnect.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                await window.ConnectSavedForTestAsync(savedName);
                await Task.Delay(1200);
            }

            await Task.Delay(1500);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_CONN_EDIT") is { Length: > 0 } connectionEdit)
        {
            for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
            {
                await Task.Delay(500);
            }

            await window.DebugEditConnectionAsync(connectionEdit);
            await Task.Delay(700);
            if (window.DebugConnectionDialog is { } connectionDialog)
            {
                if (Environment.GetEnvironmentVariable("DS_UI_CONN_TAB") is { Length: > 0 } tabText
                    && int.TryParse(tabText, out var tab)
                    && connectionDialog is ConnectDialog connectDialog)
                {
                    connectDialog.SelectTabForDebug(tab);
                    await Task.Delay(500);
                }

                if (Environment.GetEnvironmentVariable("DS_UI_CONN_DB") is { Length: > 0 } databaseName
                    && connectionDialog is ConnectDialog databaseDialog)
                {
                    databaseDialog.SelectDatabaseForDebug(databaseName);
                    await Task.Delay(1800);
                }

                if (Environment.GetEnvironmentVariable("DS_UI_CONN_EDIT_SHOT") is { Length: > 0 } connectionShot)
                {
                    using var connectionBitmap = new RenderTargetBitmap(new PixelSize(820, 610), new Vector(96, 96));
                    connectionBitmap.Render(connectionDialog);
                    connectionBitmap.Save(connectionShot, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + connectionShot + " 820x610 connection");
                }
            }
        }

        if (Environment.GetEnvironmentVariable("DS_UI_OPEN_AFTER_CONNECT") is { Length: > 0 } openAfter)
        {
            var openParts = openAfter.Split('/', 2);
            await window.OpenTableDocumentForTestAsync(
                openParts.Length == 2 ? openParts[0] : "public",
                openParts[^1]);
            await Task.Delay(1200);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_WHERE_AFTER_CONNECT") is { Length: > 0 } whereAfter)
        {
            var whereParts = whereAfter.Split(':', 2);
            var whereTarget = whereParts[0].Split('/', 2);
            await window.WhereForTestAsync(
                whereTarget.Length == 2 ? whereTarget[0] : "public",
                whereTarget[^1],
                whereParts.Length == 2 ? whereParts[1] : string.Empty);
            await Task.Delay(800);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_HEADER_FILTER") is { Length: > 0 } headerFilterShot)
        {
            var filterParts = headerFilterShot.Split(':', 3);
            var filterTarget = filterParts[0].Split('/', 2);
            var document = await window.OpenTableDocumentForTestAsync(
                filterTarget.Length == 2 ? filterTarget[0] : "public",
                filterTarget[^1]);
            await Task.Delay(900);
            if (document is not null)
            {
                var column = filterParts.Length > 1 ? int.Parse(filterParts[1]) : 0;
                var filterPath = filterParts.Length > 2 ? filterParts[2] : Path.Combine(Path.GetTempPath(), "ds-header-filter.png");
                var panel = document.DebugFilterPanel(column);
                var host = new Window
                {
                    Width = 480,
                    Height = 600,
                    Background = Palette.Background,
                    Content = panel,
                };
                host.Show();
                await Task.Delay(500);
                using var filterBitmap = new RenderTargetBitmap(new PixelSize(480, 600), new Vector(96, 96));
                filterBitmap.Render(host);
                filterBitmap.Save(filterPath, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + filterPath + " 480x600 headerfilter");
                host.Close();
                var opened = document.DebugOpenHeaderFilter(column);
                await Task.Delay(300);
                Console.WriteLine("HEADERFILTER_OPENED=" + opened);
                if (Environment.GetEnvironmentVariable("DS_UI_HEADER_FILTER_CHECK") is { Length: > 0 } checkValue)
                {
                    var checkedValue = document.DebugCheckHeaderFilterValue(checkValue);
                    await Task.Delay(500);
                    Console.WriteLine("HEADERFILTER_CHECKED=" + checkedValue + " " + document.DebugFilterState);
                }
            }
        }

        if (Environment.GetEnvironmentVariable("DS_UI_TREE_EXPAND") == "1")
        {
            window.ExpandTreeForTest();
            await Task.Delay(900);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_TREE_MENU") == "1")
        {
            await window.OpenTreeMenuForTestAsync();
            await Task.Delay(600);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_HOLD") is { Length: > 0 } hold
            && int.TryParse(hold, out var holdSeconds) && holdSeconds > 0)
        {
            Console.WriteLine("HOLD=" + holdSeconds);
            await Task.Delay(TimeSpan.FromSeconds(holdSeconds));
        }

        if (Environment.GetEnvironmentVariable("DS_UI_SAVED") == "1")
        {
            Console.WriteLine("SAVED=" + window.SavedConnectionNamesForTest());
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
                    return (true, selfCheckFailed);
                }

                await Task.Delay(7000);
                await window.ReconnectForTestAsync();
                Console.WriteLine("RECONNECT_STATUS=" + window.StatusForTest);
                Console.WriteLine("RECONNECT_VISIBLE_AFTER=" + window.ReconnectVisibleForTest);
                Console.WriteLine("QUERY_AFTER=" + await window.RunSqlForTestAsync("select 42 as after_reconnect"));
                return (true, selfCheckFailed);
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
            return (true, selfCheckFailed);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_CONNECT") is { Length: > 0 } connectProvider)
        {
            if (Environment.GetEnvironmentVariable("DS_UI_CONNECT_DUP") is { Length: > 0 } duplicateName)
            {
                var probe = window.CreateConnectDialogForTest(connectProvider);
                Console.WriteLine("DUP=" + (probe.DuplicateMessage(duplicateName) ?? "NONE"));
                probe.Close();
                return (true, selfCheckFailed);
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
            return (true, selfCheckFailed);
        }
        return (false, selfCheckFailed);
    }
}
