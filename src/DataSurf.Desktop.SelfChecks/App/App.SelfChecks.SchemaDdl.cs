using Avalonia;
using Avalonia.Media.Imaging;

namespace DataSurf.Desktop.SelfChecks.App;

internal sealed partial class SelfCheckRunner
{
    /// <summary>
    /// schema 对象 DDL 自检：新建表 / 序列 / 例程 / 触发器 / 类型 / 角色。
    /// 由 <see cref="RunSchemaChecksAsync"/> 调用，纯机械挪位，不改既有逻辑。
    /// </summary>
    private static async Task RunSchemaDdlChecksAsync(ShellWindow window)
    {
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
    }
}
