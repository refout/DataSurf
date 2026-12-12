using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.SelfChecks.App;

internal sealed partial class SelfCheckRunner
{
    private static async Task<(bool Stop, int Failed)> RunSchemaChecksAsync(
        ShellWindow window,
        string path,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        var selfCheckFailed = 0;
        await GridActionSelfCheck.RunAsync(window);
        if (Environment.GetEnvironmentVariable("DS_UI_GRIDP2") == "1")
        {
            await GridP2SelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_GRID4") == "1")
        {
            await Grid4SelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_D27") == "1")
        {
            await DataSurf.Desktop.SelfChecks.Grid.D27SelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_GRID5") == "1")
        {
            await Grid5SelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_DATAEDIT") == "1")
        {
            await DataSurf.Desktop.SelfChecks.Grid.DataEditAdvSelfCheck.RunAsync(window);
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

        if (Environment.GetEnvironmentVariable("DS_UI_SCHEMAACT") == "1")
            await SchemaActionSelfCheck.RunAsync(window);
        if (Environment.GetEnvironmentVariable("DS_UI_OBJSEARCH") == "1")
            await ObjectSearchSelfCheck.RunAsync(window);
        if (Environment.GetEnvironmentVariable("DS_UI_SCHEMAREST") == "1")
            await SchemaRestSelfCheck.RunAsync(window);
        if (Environment.GetEnvironmentVariable("DS_UI_ALTER") == "1")
            await AlterationSelfCheck.RunAsync(window);
        if (Environment.GetEnvironmentVariable("DS_UI_CONSOLEREST") == "1")
            await ConsoleRestSelfCheck.RunAsync(window);
        if (Environment.GetEnvironmentVariable("DS_UI_CONSOLE2") == "1")
            await ConsoleB7SelfCheck.RunAsync(window);
        if (Environment.GetEnvironmentVariable("DS_UI_CONSOLEADV") == "1")
            await ConsoleAdvSelfCheck.RunAsync(window);
        if (Environment.GetEnvironmentVariable("DS_UI_CONSOLEFIN") == "1")
            await ConsoleFinishSelfCheck.RunAsync(window);
        if (Environment.GetEnvironmentVariable("DS_UI_EDITADV") == "1")
            await EditAdvSelfCheck.RunAsync(window);
        if (Environment.GetEnvironmentVariable("DS_UI_TREEREST") == "1")
            await TreeRestSelfCheck.RunAsync(window);
        if (Environment.GetEnvironmentVariable("DS_UI_TREEOPS") == "1")
            await TreeOpsSelfCheck.RunAsync(window);
        if (Environment.GetEnvironmentVariable("DS_UI_NAVREST") == "1")
            await NavRestSelfCheck.RunAsync(window);
        if (Environment.GetEnvironmentVariable("DS_UI_BOOKMARKS") == "1")
            await BookmarksSelfCheck.RunAsync(window);
        if (Environment.GetEnvironmentVariable("DS_UI_NAVP2") == "1")
        {
            await NavP2SelfCheck.RunAsync(window);
            if (Environment.GetEnvironmentVariable("DS_UI_NAVP2_SHOT") is { Length: > 0 } navP2Shot)
            {
                var navP2View = window.BuildBookmarksListViewForTest();
                navP2View.Show();
                await Task.Delay(400);
                using var navP2Bitmap = new RenderTargetBitmap(new PixelSize(620, 460), new Vector(96, 96));
                navP2Bitmap.Render(navP2View);
                navP2Bitmap.Save(navP2Shot, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + navP2Shot + " 620x460 navp2-bookmarks");
                navP2View.Close();
            }
        }
        if (Environment.GetEnvironmentVariable("DS_UI_TREEP2") == "1")
            await TreeP2SelfCheck.RunAsync(window);

        if (Environment.GetEnvironmentVariable("DS_UI_D21") == "1")
            await TreeFilterCompletionSelfCheck.RunAsync(window);

        if (Environment.GetEnvironmentVariable("DS_UI_P3SMALL") == "1")
            await P3SmallSelfCheck.RunAsync(window);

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

        if (Environment.GetEnvironmentVariable("DS_UI_KEYMAPHELP") == "1")
        {
            await KeymapHelpSelfCheck.RunAsync(window);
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
                selfCheckFailed = 1;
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
            if (usageTarget.Contains(':', StringComparison.Ordinal))
            {
                var usageParts = usageTarget.Split(':', 2);
                Console.WriteLine(await window.DebugUsagesAsync(usageParts[0], usageParts[1]));
            }
            else
            {
                await UsageSelfCheck.RunAsync2(window);
            }
        }

        if (Environment.GetEnvironmentVariable("DS_UI_USAGE2") == "1")
        {
            await UsageSelfCheck.RunAsync2(window);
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

        if (Environment.GetEnvironmentVariable("DS_UI_DDLOPS") == "1")
        {
            await SchemaDdlOpsSelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_PROJVIEW") == "1")
        {
            await ProjectViewSelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_HIER") == "1")
        {
            await SchemaHierarchySelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_DSWIZ") == "1")
        {
            await DataSurf.Desktop.SelfChecks.Connections.DataSourceWizardSelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_CONN3") == "1")
        {
            await DataSurf.Desktop.SelfChecks.Connections.Conn3SelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_DSRC2") == "1")
        {
            await DataSurf.Desktop.SelfChecks.Connections.Dsrc2SelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_DLG2") == "1")
        {
            await DataSurf.Desktop.SelfChecks.Connections.Dlg2SelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_TREEFILTER") == "1")
        {
            await DataSurf.Desktop.SelfChecks.Connections.TreeFilterSelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_DSRCSEC") == "1")
        {
            await DataSurf.Desktop.SelfChecks.Connections.DsrcSecSelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_SSH_E2E") == "1")
        {
            await DataSurf.Desktop.SelfChecks.Connections.SshE2eSelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_WS4") == "1")
        {
            await WorkspaceWs4SelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_STRUCT2") == "1")
        {
            await Struct2SelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_TOOLWIN") == "1")
        {
            await ToolWindowSelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_I18N") == "1")
        {
            await DataSurf.Desktop.SelfChecks.Localization.I18nSelfCheck.RunAsync(
                window,
                Environment.GetEnvironmentVariable("DS_UI_I18N_SHOT"));
        }

        if (Environment.GetEnvironmentVariable("DS_UI_I18N_CJK") == "1")
        {
            var cjk = DataSurf.Desktop.SelfChecks.Localization.I18nSelfCheck.CollectCjkTexts(window);
            Console.WriteLine($"i18n cjk={cjk.Count}");
            foreach (var item in cjk.Take(20))
            {
                Console.WriteLine("i18n cjk: " + item);
            }
        }

        if (Environment.GetEnvironmentVariable("DS_UI_I18N3") == "1")
        {
            DataSurf.Core.Localization.LocalizationService.Instance.Apply(
                DataSurf.Core.Localization.Languages.Pseudo);
            await Task.Delay(300);

            var dialogChecked = 0;
            var dialogClipped = new List<string>();

            var settingsDialog = window.OpenSettingsWindowForTest();
            settingsDialog.Show();
            await Task.Delay(400);
            var (settingsChecked, settingsClipped) =
                DataSurf.Desktop.SelfChecks.Localization.I18nSelfCheck.InspectWindow(settingsDialog);
            dialogChecked += settingsChecked;
            dialogClipped.AddRange(settingsClipped);
            settingsDialog.Close();

            var connectDialog = window.CreateConnectDialogForTest("postgres");
            connectDialog.Show();
            await Task.Delay(400);
            var (connectChecked, connectClipped) =
                DataSurf.Desktop.SelfChecks.Localization.I18nSelfCheck.InspectWindow(connectDialog);
            dialogChecked += connectChecked;
            dialogClipped.AddRange(connectClipped);
            connectDialog.Close();

            var confirmDialog = DataSurf.Desktop.Shell.Windows.ConfirmWindow.Create(
                "Confirm", "Confirm headline", "SELECT * FROM users WHERE id = 1", null);
            confirmDialog.Show();
            await Task.Delay(300);
            var (confirmChecked, confirmClipped) =
                DataSurf.Desktop.SelfChecks.Localization.I18nSelfCheck.InspectWindow(confirmDialog);
            dialogChecked += confirmChecked;
            dialogClipped.AddRange(confirmClipped);
            if (Environment.GetEnvironmentVariable("DS_UI_I18N3_CONFIRM_SHOT") is { Length: > 0 } confirmShot)
            {
                using var confirmBitmap = new RenderTargetBitmap(new PixelSize(560, 300), new Vector(96, 96));
                confirmBitmap.Render(confirmDialog);
                confirmBitmap.Save(confirmShot, PngBitmapEncoderOptions.Default);
                Console.WriteLine("SHOT=" + confirmShot + " 560x300 i18n3-confirm");
            }

            confirmDialog.Close();

            Console.WriteLine($"i18n3 pseudo=1 clipped={dialogClipped.Count} checked={dialogChecked}");
            foreach (var item in dialogClipped)
            {
                Console.WriteLine("i18n3 clipped: " + item);
            }
        }

        if (Environment.GetEnvironmentVariable("DS_UI_SETTINGS_SHOT") is { Length: > 0 } settingsShot)
        {
            var settingsWindow = window.OpenSettingsWindowForTest();
            settingsWindow.Show();
            await Task.Delay(600);
            using var settingsBitmap = new RenderTargetBitmap(new PixelSize(920, 660), new Vector(96, 96));
            settingsBitmap.Render(settingsWindow);
            settingsBitmap.Save(settingsShot, PngBitmapEncoderOptions.Default);
            Console.WriteLine("SHOT=" + settingsShot + " 920x660 settings");
            settingsWindow.Close();
        }

        if (Environment.GetEnvironmentVariable("DS_UI_CONN_SHOT") is { Length: > 0 } connShot)
        {
            var dialog = window.CreateConnectDialogForTest("postgres");
            dialog.Show();
            await Task.Delay(600);
            using var connBitmap = new RenderTargetBitmap(new PixelSize(880, 640), new Vector(96, 96));
            connBitmap.Render(dialog);
            connBitmap.Save(connShot, PngBitmapEncoderOptions.Default);
            Console.WriteLine("SHOT=" + connShot + " 880x640 connect-dialog");
            dialog.Close();
        }

        if (Environment.GetEnvironmentVariable("DS_UI_TREE5B") == "1")
        {
            await Tree5bSelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_STRUCT") == "1")
        {
            await StructToolsSelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_SMOKE") == "1")
        {
            var smokeFailed = await UiSmokeRunner.RunAsync(window);
            if (smokeFailed > 0)
            {
                selfCheckFailed = 1;
            }
        }

        if (Environment.GetEnvironmentVariable("DS_UI_SMOKE2") == "1")
        {
            var smoke2Failed = await UiSmoke2Runner.RunAsync(window);
            if (smoke2Failed > 0)
            {
                selfCheckFailed = 1;
            }
        }

        if (Environment.GetEnvironmentVariable("DS_UI_SETTINGS1") == "1")
        {
            await Settings1SelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_THEMEEDIT") == "1")
        {
            await ThemeEditSelfCheck.RunAsync(window);
        }

        if (Environment.GetEnvironmentVariable("DS_UI_MEMORY") == "1")
        {
            var memoryFailed = await UiMemoryRunner.RunAsync(window);
            if (memoryFailed > 0)
            {
                selfCheckFailed = 1;
            }
        }

        if (Environment.GetEnvironmentVariable("DS_UI_GRIDPERF") == "1")
        {
            var perfFailed = await GridPerfRunner.RunAsync(window);
            if (perfFailed > 0)
            {
                selfCheckFailed = 1;
            }
        }

        if (Environment.GetEnvironmentVariable("DS_UI_PERF") == "1")
        {
            var baselineFailed = await PerfBaselineRunner.RunAsync(window);
            if (baselineFailed > 0)
            {
                selfCheckFailed = 1;
            }
        }

        return (false, selfCheckFailed);
    }
}
