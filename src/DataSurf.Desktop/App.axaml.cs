using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;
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

            if (Environment.GetEnvironmentVariable("DS_UI_SCRIPT_RUN") == "1")
            {
                for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(100);
                }

                await window.DebugExecuteScriptAsync();
                await Task.Delay(300);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_RESULTMENU") == "1")
            {
                await Task.Delay(300);
                window.DebugOpenResultMenu();
                await Task.Delay(500);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_RESULTACTIONS") == "1")
            {
                await Task.Delay(400);
                Console.WriteLine("RESULT_ACTIONS=" + window.DebugResultGridActions());
                await Task.Delay(300);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_TABS") == "1")
            {
                await Task.Delay(200);
                Console.WriteLine("TABS=" + window.DebugCloseTabs());
                await Task.Delay(300);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_TABNAV") == "1")
            {
                await Task.Delay(200);
                Console.WriteLine("TABNAV=" + window.DebugTabNavigation());
                await Task.Delay(300);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_EDITOR") == "1")
            {
                await Task.Delay(200);
                Console.WriteLine("EDITOR_OPS=" + window.DebugEditorOps());
                await Task.Delay(300);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_GOTOROW") is { Length: > 0 } gotoRow
                && int.TryParse(gotoRow, out var rowNumber))
            {
                await Task.Delay(200);
                Console.WriteLine("GOTO_ROW=" + window.DebugGoToRow(rowNumber));
            }

            if (Environment.GetEnvironmentVariable("DS_UI_HIDEEMPTY") == "1")
            {
                await Task.Delay(300);
                var hidden = window.DebugHideEmptyColumns();
                Console.WriteLine("HIDE_EMPTY=" + hidden);
                await Task.Delay(300);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_AGGREGATE") == "1")
            {
                await Task.Delay(400);
                window.DebugToggleAggregation();
                await Task.Delay(400);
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
                if (Environment.GetEnvironmentVariable("DS_UI_DETAIL_TAB") is { Length: > 0 } detailTab)
                {
                    await Task.Delay(500);
                    window.ShowDetailTabForDebug(detailTab);
                    await Task.Delay(2000);
                }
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

            await GridActionSelfCheck.RunAsync(window);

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

            if (Environment.GetEnvironmentVariable("DS_UI_SCHEMAACT") == "1")
                await SchemaActionSelfCheck.RunAsync(window);
            if (Environment.GetEnvironmentVariable("DS_UI_OBJSEARCH") == "1")
                await ObjectSearchSelfCheck.RunAsync(window);
            if (Environment.GetEnvironmentVariable("DS_UI_SCHEMAREST") == "1")
                await SchemaRestSelfCheck.RunAsync(window);
            if (Environment.GetEnvironmentVariable("DS_UI_CONSOLEREST") == "1")
                await ConsoleRestSelfCheck.RunAsync(window);
            if (Environment.GetEnvironmentVariable("DS_UI_TREEREST") == "1")
                await TreeRestSelfCheck.RunAsync(window);
            if (Environment.GetEnvironmentVariable("DS_UI_NAVREST") == "1")
                await NavRestSelfCheck.RunAsync(window);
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

            if (Environment.GetEnvironmentVariable("DS_UI_NEW_TABLE") is { Length: > 0 } newTableShot)
            {
                for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(500);
                }

                var schema = Environment.GetEnvironmentVariable("DS_UI_NEW_TABLE_SCHEMA") ?? "public";
                var tableDialog = await window.DebugShowCreateTableAsync(schema);
                if (tableDialog is TableEditorWindow tableEditor)
                {
                    if (Environment.GetEnvironmentVariable("DS_UI_SEED") is { Length: > 0 })
                    {
                        tableEditor.SeedSampleForDebug();
                    }

                    await Task.Delay(600);
                    using var tableBitmap = new RenderTargetBitmap(new PixelSize(920, 690), new Vector(96, 96));
                    tableBitmap.Render(tableDialog);
                    tableBitmap.Save(newTableShot, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + newTableShot + " 920x690 newtable");
                    tableDialog.Close();
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_SEQUENCE") is { Length: > 0 } sequenceMode)
            {
                for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(500);
                }

                var create = sequenceMode.Equals("new", StringComparison.OrdinalIgnoreCase);
                var schema = Environment.GetEnvironmentVariable("DS_UI_SEQUENCE_SCHEMA") ?? "public";
                var sequenceName = Environment.GetEnvironmentVariable("DS_UI_SEQUENCE_NAME") ?? "ds_sequence";
                var sequenceDialog = await window.DebugShowSequenceEditorAsync(create, schema, sequenceName);
                if (sequenceDialog is SequenceEditorWindow sequenceEditor)
                {
                    if (Environment.GetEnvironmentVariable("DS_UI_SEED") is { Length: > 0 })
                    {
                        sequenceEditor.SeedSampleForDebug();
                    }

                    await Task.Delay(700);
                    if (Environment.GetEnvironmentVariable("DS_UI_SEQUENCE_SAVE") == "1")
                    {
                        await sequenceEditor.SubmitForDebugAsync();
                        await Task.Delay(900);
                    }

                    if (Environment.GetEnvironmentVariable("DS_UI_SEQUENCE_SHOT") is { Length: > 0 } sequenceShot)
                    {
                        using var sequenceBitmap = new RenderTargetBitmap(new PixelSize(760, 620), new Vector(96, 96));
                        sequenceBitmap.Render(sequenceDialog);
                        sequenceBitmap.Save(sequenceShot, PngBitmapEncoderOptions.Default);
                        Console.WriteLine("SHOT=" + sequenceShot + " 760x620 sequence");
                    }

                    sequenceDialog.Close();
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_ROUTINE") is { Length: > 0 } routineMode)
            {
                for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(500);
                }

                var create = routineMode.Equals("new", StringComparison.OrdinalIgnoreCase);
                var procedure = routineMode.Contains("procedure", StringComparison.OrdinalIgnoreCase);
                var schema = Environment.GetEnvironmentVariable("DS_UI_ROUTINE_SCHEMA") ?? "public";
                var routineName = Environment.GetEnvironmentVariable("DS_UI_ROUTINE_NAME") ?? "ds_probe_fn";
                var routineDialog = await window.DebugShowRoutineEditorAsync(create, procedure, schema, routineName);
                if (routineDialog is RoutineEditorWindow routineEditor)
                {
                    await Task.Delay(700);
                    if (Environment.GetEnvironmentVariable("DS_UI_ROUTINE_SAVE") == "1")
                    {
                        await routineEditor.SubmitForDebugAsync();
                        await Task.Delay(900);
                    }

                    if (Environment.GetEnvironmentVariable("DS_UI_ROUTINE_SHOT") is { Length: > 0 } routineShot)
                    {
                        using var routineBitmap = new RenderTargetBitmap(new PixelSize(920, 700), new Vector(96, 96));
                        routineBitmap.Render(routineDialog);
                        routineBitmap.Save(routineShot, PngBitmapEncoderOptions.Default);
                        Console.WriteLine("SHOT=" + routineShot + " 920x700 routine");
                    }

                    routineDialog.Close();
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_TRIGGER") is { Length: > 0 } triggerMode)
            {
                for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(500);
                }

                var create = triggerMode.Equals("new", StringComparison.OrdinalIgnoreCase);
                var schema = Environment.GetEnvironmentVariable("DS_UI_TRIGGER_SCHEMA") ?? "public";
                var triggerName = Environment.GetEnvironmentVariable("DS_UI_TRIGGER_NAME") ?? "ds_probe_trg";
                var triggerDialog = await window.DebugShowTriggerEditorAsync(create, schema, triggerName);
                if (triggerDialog is TriggerEditorWindow triggerEditor)
                {
                    if (create && Environment.GetEnvironmentVariable("DS_UI_TRIGGER_SEED") is { Length: > 0 })
                    {
                        var table = Environment.GetEnvironmentVariable("DS_UI_TRIGGER_TABLE") ?? "users";
                        var function = Environment.GetEnvironmentVariable("DS_UI_TRIGGER_FUNCTION") ?? "ds_trg_fn";
                        triggerEditor.SeedNewForDebug(triggerName, table, function);
                    }

                    await Task.Delay(700);
                    if (Environment.GetEnvironmentVariable("DS_UI_TRIGGER_SAVE") == "1")
                    {
                        await triggerEditor.SubmitForDebugAsync();
                        await Task.Delay(900);
                    }

                    if (Environment.GetEnvironmentVariable("DS_UI_TRIGGER_SHOT") is { Length: > 0 } triggerShot)
                    {
                        using var triggerBitmap = new RenderTargetBitmap(new PixelSize(840, 700), new Vector(96, 96));
                        triggerBitmap.Render(triggerDialog);
                        triggerBitmap.Save(triggerShot, PngBitmapEncoderOptions.Default);
                        Console.WriteLine("SHOT=" + triggerShot + " 840x700 trigger");
                    }

                    triggerDialog.Close();
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_TYPE") is { Length: > 0 } typeMode)
            {
                for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(500);
                }

                await Task.Delay(1500);
                var create = typeMode.Equals("new", StringComparison.OrdinalIgnoreCase);
                var schema = Environment.GetEnvironmentVariable("DS_UI_TYPE_SCHEMA") ?? "public";
                var typeName = Environment.GetEnvironmentVariable("DS_UI_TYPE_NAME") ?? "ds_mood";
                var typeKind = Environment.GetEnvironmentVariable("DS_UI_TYPE_KIND") ?? "type";
                var typeDialog = await window.DebugShowTypeEditorAsync(create, schema, typeName, typeKind);
                if (typeDialog is TypeEditorWindow typeEditor)
                {
                    if (create && Environment.GetEnvironmentVariable("DS_UI_TYPE_SEED") is { Length: > 0 })
                    {
                        if (typeKind.Equals("domain", StringComparison.OrdinalIgnoreCase))
                        {
                            typeEditor.SeedDomainForDebug();
                        }
                        else
                        {
                            typeEditor.SeedSampleForDebug();
                        }
                    }

                    await Task.Delay(700);
                    if (Environment.GetEnvironmentVariable("DS_UI_TYPE_SAVE") == "1")
                    {
                        await typeEditor.SubmitForDebugAsync();
                        await Task.Delay(900);
                    }

                    if (Environment.GetEnvironmentVariable("DS_UI_TYPE_SHOT") is { Length: > 0 } typeShot)
                    {
                        using var typeBitmap = new RenderTargetBitmap(new PixelSize(740, 680), new Vector(96, 96));
                        typeBitmap.Render(typeDialog);
                        typeBitmap.Save(typeShot, PngBitmapEncoderOptions.Default);
                        Console.WriteLine("SHOT=" + typeShot + " 740x680 type");
                    }

                    typeDialog.Close();
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_ROLE_EDIT") is { Length: > 0 } roleEditMode)
            {
                for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(500);
                }

                var create = roleEditMode.Equals("new", StringComparison.OrdinalIgnoreCase);
                var roleName = Environment.GetEnvironmentVariable("DS_UI_ROLE_NAME") ?? "ds_role_probe";
                var roleEditorDialog = await window.DebugShowRoleEditorAsync(create, roleName);
                if (roleEditorDialog is RoleEditorWindow roleEditor)
                {
                    if (create && Environment.GetEnvironmentVariable("DS_UI_ROLE_SEED") is { Length: > 0 })
                    {
                        roleEditor.SeedSampleForDebug();
                    }

                    await Task.Delay(700);
                    if (Environment.GetEnvironmentVariable("DS_UI_ROLE_SAVE") == "1")
                    {
                        await roleEditor.SubmitForDebugAsync();
                        await Task.Delay(900);
                    }

                    if (Environment.GetEnvironmentVariable("DS_UI_ROLE_EDIT_SHOT") is { Length: > 0 } roleEditShot)
                    {
                        using var roleEditBitmap = new RenderTargetBitmap(new PixelSize(720, 680), new Vector(96, 96));
                        roleEditBitmap.Render(roleEditorDialog);
                        roleEditBitmap.Save(roleEditShot, PngBitmapEncoderOptions.Default);
                        Console.WriteLine("SHOT=" + roleEditShot + " 720x680 role-editor");
                    }

                    roleEditorDialog.Close();
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_ROLE") is { Length: > 0 })
            {
                for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(500);
                }

                var roleDialog = await window.DebugShowRoleManagerAsync();
                if (roleDialog is not null)
                {
                    await Task.Delay(700);
                    if (Environment.GetEnvironmentVariable("DS_UI_ROLE_SHOT") is { Length: > 0 } roleShot)
                    {
                        using var roleBitmap = new RenderTargetBitmap(new PixelSize(760, 620), new Vector(96, 96));
                        roleBitmap.Render(roleDialog);
                        roleBitmap.Save(roleShot, PngBitmapEncoderOptions.Default);
                        Console.WriteLine("SHOT=" + roleShot + " 760x620 role");
                    }

                    roleDialog.Close();
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_RESULT_COLLAPSE") == "1")
            {
                for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(500);
                }

                await Task.Delay(2000);
                window.DebugToggleResultCollapsed();
                await Task.Delay(500);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_KEYCASE") is { Length: > 0 } keyCase)
            {
                window.DebugKeywordCase(keyCase.Equals("upper", StringComparison.OrdinalIgnoreCase));
                await Task.Delay(500);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_EXPLAIN") == "1")
            {
                for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(200);
                }

                await window.DebugExplainAnalyzeAsync();
                await Task.Delay(800);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_COPYNAME") == "1")
            {
                for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(200);
                }

                await window.DebugCopyQualifiedNameAsync();
                await Task.Delay(300);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_SCHEMA_OBJECT") is { Length: > 0 } schemaMode)
            {
                for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(500);
                }

                var create = schemaMode.Equals("new", StringComparison.OrdinalIgnoreCase);
                var schemaName = Environment.GetEnvironmentVariable("DS_UI_SCHEMA_OBJECT_NAME") ?? "ds_schema";
                var schemaDialog = await window.DebugShowSchemaDialogAsync(create, schemaName);
                if (schemaDialog is SchemaEditorWindow schemaEditor)
                {
                    if (create)
                    {
                        schemaEditor.SetNameForDebug(schemaName);
                    }

                    await Task.Delay(700);
                    if (Environment.GetEnvironmentVariable("DS_UI_SCHEMA_OBJECT_SAVE") == "1")
                    {
                        await schemaEditor.SubmitForDebugAsync();
                        await Task.Delay(900);
                    }

                    if (Environment.GetEnvironmentVariable("DS_UI_SCHEMA_OBJECT_SHOT") is { Length: > 0 } schemaShot)
                    {
                        using var schemaBitmap = new RenderTargetBitmap(new PixelSize(680, 540), new Vector(96, 96));
                        schemaBitmap.Render(schemaDialog);
                        schemaBitmap.Save(schemaShot, PngBitmapEncoderOptions.Default);
                        Console.WriteLine("SHOT=" + schemaShot + " 680x540 schema");
                    }

                    schemaDialog.Close();
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_DB_EDIT") is { Length: > 0 } databaseEdit)
            {
                for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(500);
                }

                var create = databaseEdit.Equals("new", StringComparison.OrdinalIgnoreCase);
                var databaseDialog = await window.DebugShowDatabaseEditorAsync(create, create ? string.Empty : databaseEdit);
                if (databaseDialog is not null)
                {
                    if (Environment.GetEnvironmentVariable("DS_UI_SEED") is { Length: > 0 }
                        && databaseDialog is DatabaseEditorWindow databaseEditor)
                    {
                        databaseEditor.SeedSampleForDebug();
                    }

                    await Task.Delay(600);
                    if (Environment.GetEnvironmentVariable("DS_UI_DB_EDIT_SHOT") is { Length: > 0 } databaseShot)
                    {
                        using var databaseBitmap = new RenderTargetBitmap(new PixelSize(760, 610), new Vector(96, 96));
                        databaseBitmap.Render(databaseDialog);
                        databaseBitmap.Save(databaseShot, PngBitmapEncoderOptions.Default);
                        Console.WriteLine("SHOT=" + databaseShot + " 760x610 database");
                    }

                    databaseDialog.Close();
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_VIEW_EDIT") is { Length: > 0 } viewEdit)
            {
                for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
                {
                    await Task.Delay(500);
                }

                var create = viewEdit.Equals("new", StringComparison.OrdinalIgnoreCase);
                var parts = viewEdit.Split('/', 2);
                var viewDialog = await window.DebugShowViewEditorAsync(
                    create,
                    create ? "public" : parts.Length == 2 ? parts[0] : "public",
                    create ? string.Empty : parts[^1]);
                if (viewDialog is not null)
                {
                    if (Environment.GetEnvironmentVariable("DS_UI_SEED") is { Length: > 0 }
                        && viewDialog is ViewEditorWindow viewEditor)
                    {
                        viewEditor.SeedSampleForDebug();
                    }

                    await Task.Delay(600);
                    if (Environment.GetEnvironmentVariable("DS_UI_VIEW_SHOT") is { Length: > 0 } viewShot)
                    {
                        using var viewBitmap = new RenderTargetBitmap(
                            new PixelSize(
                                Math.Max(1, (int)Math.Round(viewDialog.Bounds.Width)),
                                Math.Max(1, (int)Math.Round(viewDialog.Bounds.Height))),
                            new Vector(96, 96));
                        viewBitmap.Render(viewDialog);
                        viewBitmap.Save(viewShot, PngBitmapEncoderOptions.Default);
                        Console.WriteLine("SHOT=" + viewShot + " " + viewBitmap.PixelSize.Width + "x"
                                          + viewBitmap.PixelSize.Height + " view");
                    }

                    viewDialog.Close();
                }
            }

            if (Environment.GetEnvironmentVariable("DS_UI_INSERT_ROW") is { Length: > 0 } insertShot)
            {
                ColumnInfo[] columns =
                [
                    new("id", "bigint", false, 0, IsPrimaryKey: true, IsIdentity: true),
                    new("name", "text", false, 1),
                    new("status", "text", true, 2, DefaultValue: "'active'"),
                    new("created_at", "timestamptz", true, 3, DefaultValue: "now()"),
                ];
                var insertDialog = InsertRowWindow.ForTest("public", "users", columns);
                insertDialog.Show();
                await Task.Delay(600);
                using var insertBitmap = new RenderTargetBitmap(new PixelSize(680, 600), new Vector(96, 96));
                insertBitmap.Render(insertDialog);
                insertBitmap.Save(insertShot, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + insertShot + " 660x600 insertrow");
                insertDialog.Close();
            }

            if (Environment.GetEnvironmentVariable("DS_UI_EDIT_CONN") is { Length: > 0 } editConnection)
            {
                var schemaList = Environment.GetEnvironmentVariable("DS_UI_EDIT_CONN_SCHEMAS") is { Length: > 0 } schemaText
                    ? schemaText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    : null;
                var dialog = window.CreateEditDialogForTest(editConnection, schemaList);
                if (dialog is not null)
                {
                    dialog.Show();
                    if (Environment.GetEnvironmentVariable("DS_UI_EDIT_CONN_PAGE") is { Length: > 0 } pageIndex
                        && int.TryParse(pageIndex, out var page))
                    {
                        dialog.ShowPageForTest(page);
                    }

                    await Task.Delay(600);
                    if (Environment.GetEnvironmentVariable("DS_UI_EDIT_CONN_SHOT") is { Length: > 0 } editShot)
                    {
                        using var editBitmap = new RenderTargetBitmap(new PixelSize(820, 610), new Vector(96, 96));
                        editBitmap.Render(dialog);
                        editBitmap.Save(editShot, PngBitmapEncoderOptions.Default);
                        Console.WriteLine("SHOT=" + editShot + " 820x610 editconn");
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

            if (Environment.GetEnvironmentVariable("DS_UI_KEYWORDS") == "1")
            {
                Console.WriteLine("KEYWORDS " + window.DebugKeywords());
                await Task.Delay(200);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_FUNCS") == "1")
            {
                Console.WriteLine("FUNCS " + window.DebugFunctions());
                await Task.Delay(200);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_CATALOG") == "1")
            {
                Console.WriteLine("CATALOG " + await window.DebugCatalogAsync());
                if (window.SessionForDebug is { } catalogSession)
                {
                    var catalogWindow = CatalogWindow.ForTest(catalogSession, _ => { });
                    catalogWindow.Show();
                    await Task.Delay(2500);
                    Console.WriteLine("CATALOG_UI=" + catalogWindow.SummaryForTest + " SHOWN=" + catalogWindow.ShownForTest);
                    if (Environment.GetEnvironmentVariable("DS_UI_CATALOG_SHOT") is { Length: > 0 } catalogShot)
                    {
                        using var catalogBitmap = new RenderTargetBitmap(new PixelSize(1040, 680), new Vector(96, 96));
                        catalogBitmap.Render(catalogWindow);
                        catalogBitmap.Save(catalogShot, PngBitmapEncoderOptions.Default);
                        Console.WriteLine("SHOT=" + catalogShot + " 1040x680 catalog");
                    }

                    catalogWindow.Close();
                }

                await Task.Delay(200);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_TEXT") == "1")
            {
                Console.WriteLine("TEXT " + window.DebugTextTransforms());
                await Task.Delay(200);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_GRIDMORE") is { Length: > 0 } gridMore)
            {
                Console.WriteLine("GRIDMORE " + await window.DebugGridMoreAsync("public", gridMore));
                await Task.Delay(200);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_GRIDBULK") is { Length: > 0 } gridBulk)
            {
                Console.WriteLine("GRIDBULK " + await window.DebugGridBulkAsync("public", gridBulk));
                await Task.Delay(200);
            }

            if (Environment.GetEnvironmentVariable("DS_UI_EDITOROPEN") is { Length: > 0 } editorText)
            {
                Console.WriteLine(window.DebugShowInEditor("note", editorText));
            }

            if (Environment.GetEnvironmentVariable("DS_UI_USAGE") is { Length: > 0 } usageTarget)
            {
                var usageParts = usageTarget.Split(':', 2);
                Console.WriteLine(await window.DebugUsagesAsync(
                    usageParts.Length > 1 ? usageParts[0] : "public",
                    usageParts.Length > 1 ? usageParts[1] : usageParts[0]));
            }

            if (Environment.GetEnvironmentVariable("DS_UI_INSERTTPL") is { Length: > 0 } insertTarget)
            {
                var insertParts = insertTarget.Split(':', 2);
                Console.WriteLine(await window.DebugInsertTemplateAsync(
                    insertParts.Length > 1 ? insertParts[0] : "public",
                    insertParts.Length > 1 ? insertParts[1] : insertParts[0]));
            }

            if (Environment.GetEnvironmentVariable("DS_UI_DDL") is { Length: > 0 } ddlTarget)
            {
                var ddlParts = ddlTarget.Split(':', 2);
                Console.WriteLine(await window.DebugDdlAsync(
                    ddlParts.Length > 1 ? ddlParts[0] : "public",
                    ddlParts.Length > 1 ? ddlParts[1] : ddlParts[0]));
            }

            if (Environment.GetEnvironmentVariable("DS_UI_TX") is { Length: > 0 })
            {
                Console.WriteLine(await window.DebugTransactionAsync());
            }

            if (Environment.GetEnvironmentVariable("DS_UI_HISTORY") is { Length: > 0 })
            {
                Console.WriteLine(window.DebugHistory());
            }

            if (Environment.GetEnvironmentVariable("DS_UI_REFERENCING") is { Length: > 0 } referencingTarget)
            {
                var referencingParts = referencingTarget.Split(':', 2);
                Console.WriteLine(await window.DebugReferencingAsync(
                    referencingParts.Length > 1 ? referencingParts[0] : "public",
                    referencingParts.Length > 1 ? referencingParts[1] : referencingParts[0]));
            }

            if (Environment.GetEnvironmentVariable("DS_UI_GRIDVIEW") is { Length: > 0 } gridView)
            {
                var parts = gridView.Split(':', 2);
                Console.WriteLine("GRIDVIEW " + await window.DebugGridViewAsync(
                    parts.Length > 1 ? parts[0] : "public",
                    parts.Length > 1 ? parts[1] : parts[0]));
                if (Environment.GetEnvironmentVariable("DS_UI_RENAMECOL") is { Length: > 0 } renameAlias)
                {
                    Console.WriteLine(window.DebugRenameColumn(renameAlias));
                }

                if (Environment.GetEnvironmentVariable("DS_UI_HIDECOLS") is { Length: > 0 })
                {
                    Console.WriteLine(window.DebugHideOtherColumns());
                }

                if (Environment.GetEnvironmentVariable("DS_UI_GROUPS") is { Length: > 0 })
                {
                    Console.WriteLine(window.DebugGroupSummary());
                }

                if (Environment.GetEnvironmentVariable("DS_UI_MULTISORT") is { Length: > 0 })
                {
                    Console.WriteLine(window.DebugMultiSort());
                }

                if (Environment.GetEnvironmentVariable("DS_UI_TREE") is { Length: > 0 })
                {
                    Console.WriteLine(window.DebugTreeTable());
                }

                if (Environment.GetEnvironmentVariable("DS_UI_ACTIONS") is { Length: > 0 })
                {
                    Console.WriteLine(window.DebugGridActions());
                }

                if (Environment.GetEnvironmentVariable("DS_UI_RENAMETAB") is { Length: > 0 } tabName)
                {
                    window.AddQueryTabForTest(string.Empty);
                    Console.WriteLine(window.DebugRenameTab(tabName));
                }

                if (Environment.GetEnvironmentVariable("DS_UI_TREE_SHOT") is { Length: > 0 } treeShot)
                {
                    var treeWindow = GridTreeWindow.ForTest("id", window.CurrentGridForTest.BuildTreeNodes(0));
                    treeWindow.Show();
                    await Task.Delay(400);
                    using var treeBitmap = new RenderTargetBitmap(new PixelSize(680, 560), new Vector(96, 96));
                    treeBitmap.Render(treeWindow);
                    treeBitmap.Save(treeShot, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + treeShot + " 680x560 tree");
                    treeWindow.Close();
                }

                if (Environment.GetEnvironmentVariable("DS_UI_REFERENCING_SHOT") is { Length: > 0 } referencingShot)
                {
                    var referencingWindow = ReferencingWindow.ForTest(new[]
                    {
                        new ReferencingWindow.Option(
                            "public.orders (user_id) · orders_user_id_fkey",
                            "select * from \"public\".\"orders\" where \"user_id\" = 1 limit 200;"),
                        new ReferencingWindow.Option(
                            "public.order_items (order_id) · order_items_order_id_fkey",
                            "select * from \"public\".\"order_items\" where \"order_id\" = 3 limit 200;"),
                    });
                    referencingWindow.Show();
                    await Task.Delay(400);
                    using var referencingBitmap = new RenderTargetBitmap(new PixelSize(520, 460), new Vector(96, 96));
                    referencingBitmap.Render(referencingWindow);
                    referencingBitmap.Save(referencingShot, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + referencingShot + " 520x460 referencing");
                    referencingWindow.Close();
                }


                if (Environment.GetEnvironmentVariable("DS_UI_GROUP_SHOT") is { Length: > 0 } groupShot)
                {
                    var groupWindow = GridGroupWindow.ForTest("id", window.CurrentGridForTest.GroupSummaryForTest());
                    groupWindow.Show();
                    await Task.Delay(400);
                    using var groupBitmap = new RenderTargetBitmap(new PixelSize(460, 520), new Vector(96, 96));
                    groupBitmap.Render(groupWindow);
                    groupBitmap.Save(groupShot, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + groupShot + " 460x520 groups");
                    groupWindow.Close();
                }

                if (Environment.GetEnvironmentVariable("DS_UI_RECORD_SHOT") is { Length: > 0 } recordShot)
                {
                    var recordWindow = GridRecordWindow.ForTest(window.CurrentGridForTest);
                    recordWindow.Show();
                    await Task.Delay(400);
                    using var recordBitmap = new RenderTargetBitmap(new PixelSize(620, 560), new Vector(96, 96));
                    recordBitmap.Render(recordWindow);
                    recordBitmap.Save(recordShot, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + recordShot + " 620x560 record");
                    recordWindow.Close();
                }

                if (Environment.GetEnvironmentVariable("DS_UI_COLUMNS_SHOT") is { Length: > 0 } columnsShot)
                {
                    var columnsWindow = GridColumnsWindow.ForTest(window.CurrentGridForTest);
                    columnsWindow.Show();
                    await Task.Delay(400);
                    using var columnsBitmap = new RenderTargetBitmap(new PixelSize(420, 560), new Vector(96, 96));
                    columnsBitmap.Render(columnsWindow);
                    columnsBitmap.Save(columnsShot, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + columnsShot + " 420x560 columns");
                    columnsWindow.Close();
                }

                if (Environment.GetEnvironmentVariable("DS_UI_CHART_SHOT") is { Length: > 0 } chartShot)
                {
                    var chartWindow = GridChartWindow.ForTest(window.CurrentGridForTest);
                    if (Environment.GetEnvironmentVariable("DS_UI_CHART_ORDER") is { Length: > 0 } chartOrder
                        && int.TryParse(chartOrder, out var orderIndex))
                    {
                        chartWindow.OrderForTest = orderIndex;
                    }

                    chartWindow.Show();
                    await Task.Delay(500);
                    Console.WriteLine("CHART " + chartWindow.SummaryForTest);
                    using var chartBitmap = new RenderTargetBitmap(new PixelSize(820, 620), new Vector(96, 96));
                    chartBitmap.Render(chartWindow);
                    chartBitmap.Save(chartShot, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + chartShot + " 820x620 chart");
                    chartWindow.Close();
                }

                if (Environment.GetEnvironmentVariable("DS_UI_CELLCMP_SHOT") is { Length: > 0 } cellCompareShot)
                {
                    var cellCompare = CellCompareWindow.ForTest(
                        "note",
                        Environment.GetEnvironmentVariable("DS_UI_CELLCMP_LEFT") ?? "select 1",
                        Environment.GetEnvironmentVariable("DS_UI_CELLCMP_RIGHT") ?? "select 2");
                    cellCompare.Show();
                    await Task.Delay(300);
                    Console.WriteLine("CELLCMP " + cellCompare.SummaryForTest);
                    using var cellCompareBitmap = new RenderTargetBitmap(new PixelSize(980, 560), new Vector(96, 96));
                    cellCompareBitmap.Render(cellCompare);
                    cellCompareBitmap.Save(cellCompareShot, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + cellCompareShot + " 980x560 cellcmp");
                    cellCompare.Close();
                }

                if (Environment.GetEnvironmentVariable("DS_UI_TRANSPOSE_SHOT") is { Length: > 0 } transposeShot)
                {
                    var transposeWindow = GridTransposeWindow.ForTest(window.CurrentGridForTest);
                    transposeWindow.Show();
                    await Task.Delay(400);
                    Console.WriteLine("TRANSPOSE lines=" + transposeWindow.TextForTest.Split('\n').Length
                                                       + " chars=" + transposeWindow.TextForTest.Length);
                    using var transposeBitmap = new RenderTargetBitmap(new PixelSize(880, 560), new Vector(96, 96));
                    transposeBitmap.Render(transposeWindow);
                    transposeBitmap.Save(transposeShot, PngBitmapEncoderOptions.Default);
                    Console.WriteLine("SHOT=" + transposeShot + " 880x560 transpose");
                    transposeWindow.Close();
                }

                if (Environment.GetEnvironmentVariable("DS_UI_DMLPREVIEW") is { Length: > 0 } dmlPreview)
                {
                    var dml = dmlPreview.Split(':', 3);
                    Console.WriteLine("DML " + window.DebugDmlPreview(
                        int.Parse(dml[0]),
                        int.Parse(dml[1]),
                        dml.Length > 2 ? dml[2] : "1"));
                }

                await Task.Delay(200);
            }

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

            if (Environment.GetEnvironmentVariable("DS_UI_SETTINGS") == "1")
            {
                var dialog = window.CreateSettingsForTest();
                dialog.Show();
                if (Environment.GetEnvironmentVariable("DS_UI_SETTINGS_PAGE") is { Length: > 0 } settingsPage
                    && dialog is SettingsWindow settingsWindow)
                {
                    settingsWindow.SelectPageForTest(settingsPage);
                }

                await Task.Delay(500);
                using var settingsBitmap = new RenderTargetBitmap(new PixelSize(860, 640), new Vector(96, 96));
                settingsBitmap.Render(dialog);
                settingsBitmap.Save(path, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + path + " 860x640 settings");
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
        if (Environment.GetEnvironmentVariable("DS_UI_HOLD") == "1")
        {
            return;
        }

        desktop.Shutdown(failed);
    }
}





