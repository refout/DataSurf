using System.Text;
using Avalonia;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;
using DataSurf.Core.Schema;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Schema.Ddl;

/// <summary>
/// B-ALTER / B-COLOR / B-INJECT 三块合并自检：
/// 注释写回三拍、约束/唯一/主键/外键增删回读、禁用与启用重建；
/// 标记色与列语言标记的落盘往返；子查询包装与表达式翻转纯变换。
/// 门控环境变量 <c>DS_UI_ALTER=1</c>，截图走 <c>DS_UI_SHOT</c>（1440×900）。
/// </summary>
internal static class AlterationSelfCheck
{
    private const string ScratchParent = "ds_alter_probe";
    private const string ScratchChild = "ds_alter_child";

    /// <summary>自检入口：环境变量未开启时直接返回，不影响正常启动。</summary>
    /// <param name="window">主窗口。</param>
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        for (var wait = 0; wait < 240 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        var session = window.SessionForDebug;
        if (session is not null)
        {
            await RunDatabaseBeatsAsync(session, flags);
        }
        else
        {
            Console.WriteLine("ALTER session=NO_SESSION");
        }

        RunPersistenceRoundTrip(flags);

        flags["subquery"] = ExpressionTransforms.ToSubquery("a.id") == "(select a.id)" ? 1 : 0;
        flags["flip"] = ExpressionTransforms.Flip("age > 18") == "18 < age" ? 1 : 0;

        Console.WriteLine("ALTER " + Format(flags) + " session=" + (session?.Descriptor.Id ?? "NONE"));
        await CaptureAsync(window);
    }

    private static async Task RunDatabaseBeatsAsync(IDbSession session, Dictionary<string, int> flags)
    {
        var table = await FindTableAsync(session);
        if (table is null)
        {
            Console.WriteLine("ALTER database=SKIP:探针库没有表");
            return;
        }

        var reference = new ObjectRef(table.Schema, table.Name, table.Kind);

        // 注释三拍：原值 → 写回自检值 → 还原原值，每拍回读。
        try
        {
            var original = await AlterationService.ReadTableCommentAsync(session, reference.Container, reference.Name, CancellationToken.None);
            Console.WriteLine("COMMENT before=" + (original ?? "<null>"));
            var applied = await AlterationRunner.ApplyCommentAsync(session, reference, "ds-selfcheck", CancellationToken.None);
            flags["alter_comment"] = applied.Succeeded ? 1 : 0;
            Console.WriteLine("COMMENT after=" + (applied.CommentAfter ?? "<null>"));
            var reverted = await AlterationRunner.ApplyCommentAsync(session, reference, original ?? string.Empty, CancellationToken.None);
            flags["alter_comment_revert"] = reverted.Succeeded ? 1 : 0;
            var restored = await AlterationService.ReadTableCommentAsync(session, reference.Container, reference.Name, CancellationToken.None);
            Console.WriteLine("COMMENT restored=" + (restored ?? "<null>"));
        }
        catch (ProviderException ex)
        {
            Console.WriteLine("COMMENT_FAIL=" + ex.Message);
        }

        // 约束类三拍只在 PG/ANSI 目录上跑；MySQL/MSSQL 目录口径不同，标记 SKIP 不碰探针表。
        var supportsCatalog = session.Dialect.Id is "postgres" or "ansi";
        if (!supportsCatalog)
        {
            Console.WriteLine("ALTER constraints=SKIP:方言 " + session.Dialect.Id + " 未接入约束目录回读");
            return;
        }

        await PrepareScratchAsync(session, reference.Container);
        try
        {
            var parentRef = new ObjectRef(reference.Container, ScratchParent, "table");
            var childRef = new ObjectRef(reference.Container, ScratchChild, "table");

            await RunBeatAsync(() => CheckConstraintBeatAsync(session, parentRef, flags), "check", flags);
            await RunBeatAsync(() => UniqueConstraintBeatAsync(session, parentRef, flags), "unique", flags);
            await RunBeatAsync(() => PrimaryKeyBeatAsync(session, parentRef, flags), "pk", flags);
            await RunBeatAsync(() => ForeignKeyBeatAsync(session, parentRef, childRef, flags), "fk", flags);
            await RunBeatAsync(() => ToggleConstraintBeatAsync(session, parentRef, flags), "toggle", flags);
        }
        finally
        {
            await CleanupScratchAsync(session, reference.Container);
        }
    }

    private static async Task RunBeatAsync(Func<Task> beat, string label, Dictionary<string, int> flags)
    {
        try
        {
            await beat();
        }
        catch (ProviderException ex)
        {
            Console.WriteLine(label.ToUpperInvariant() + "_FAIL=" + ex.Message);
        }
    }

    private static async Task CheckConstraintBeatAsync(IDbSession session, ObjectRef table, Dictionary<string, int> flags)
    {
        var add = await AlterationRunner.AddConstraintAsync(
            session, table, AlterConstraintKind.Check, "ds_probe_check",
            new[] { "id" }, "id >= 0", null, null, CancellationToken.None);
        flags["alter_constraint"] = add.Succeeded ? 1 : 0;
        Console.WriteLine("CHECK add=" + add.Detail);

        var drop = await AlterationRunner.DropConstraintAsync(
            session, table, "ds_probe_check", AlterConstraintKind.Check, CancellationToken.None);
        Console.WriteLine("CHECK drop=" + drop.Detail);
    }

    private static async Task UniqueConstraintBeatAsync(IDbSession session, ObjectRef table, Dictionary<string, int> flags)
    {
        var add = await AlterationRunner.AddConstraintAsync(
            session, table, AlterConstraintKind.Unique, "ds_probe_uniq",
            new[] { "name" }, null, null, null, CancellationToken.None);
        flags["alter_unique"] = add.Succeeded ? 1 : 0;
        Console.WriteLine("UNIQUE add=" + add.Detail);

        var drop = await AlterationRunner.DropConstraintAsync(
            session, table, "ds_probe_uniq", AlterConstraintKind.Unique, CancellationToken.None);
        Console.WriteLine("UNIQUE drop=" + drop.Detail);
    }

    private static async Task PrimaryKeyBeatAsync(IDbSession session, ObjectRef table, Dictionary<string, int> flags)
    {
        var add = await AlterationRunner.AddConstraintAsync(
            session, table, AlterConstraintKind.PrimaryKey, "ds_probe_pk",
            new[] { "id" }, null, null, null, CancellationToken.None);
        flags["alter_pk"] = add.Succeeded ? 1 : 0;
        Console.WriteLine("PK add=" + add.Detail);

        var drop = await AlterationRunner.DropConstraintAsync(
            session, table, "ds_probe_pk", AlterConstraintKind.PrimaryKey, CancellationToken.None);
        Console.WriteLine("PK drop=" + drop.Detail);
    }

    private static async Task ForeignKeyBeatAsync(IDbSession session, ObjectRef parent, ObjectRef child, Dictionary<string, int> flags)
    {
        // 父表先补一条唯一约束供外键引用；外键节拍结束后一并摘除，不留副产物。
        var parentKey = await AlterationRunner.AddConstraintAsync(
            session, parent, AlterConstraintKind.Unique, "ds_probe_parent_uk",
            new[] { "id" }, null, null, null, CancellationToken.None);
        Console.WriteLine("FK parent-uk=" + parentKey.Detail);

        var add = await AlterationRunner.AddConstraintAsync(
            session, child, AlterConstraintKind.ForeignKey, "ds_probe_fk",
            new[] { "parent_id" }, null,
            SchemaActions.QuoteQualified(session.Dialect, parent.Container, parent.Name),
            new[] { "id" }, CancellationToken.None);
        flags["alter_fk"] = add.Succeeded ? 1 : 0;
        Console.WriteLine("FK add=" + add.Detail);

        var drop = await AlterationRunner.DropConstraintAsync(
            session, child, "ds_probe_fk", AlterConstraintKind.ForeignKey, CancellationToken.None);
        Console.WriteLine("FK drop=" + drop.Detail);

        await AlterationRunner.DropConstraintAsync(
            session, parent, "ds_probe_parent_uk", AlterConstraintKind.Unique, CancellationToken.None);
    }

    private static async Task ToggleConstraintBeatAsync(IDbSession session, ObjectRef table, Dictionary<string, int> flags)
    {
        // 禁用 = 摘除并暂存定义；启用 = 按暂存参数重建。
        var add = await AlterationRunner.AddConstraintAsync(
            session, table, AlterConstraintKind.Check, "ds_probe_toggle",
            new[] { "id" }, "id >= 0", null, null, CancellationToken.None);
        if (!add.Succeeded)
        {
            Console.WriteLine("TOGGLE add=FAIL");
            return;
        }

        var disable = await AlterationRunner.DropConstraintAsync(
            session, table, "ds_probe_toggle", AlterConstraintKind.Check, CancellationToken.None);
        flags["alter_disable"] = disable.Succeeded ? 1 : 0;
        Console.WriteLine("TOGGLE disable=" + disable.Detail);

        var enable = await AlterationRunner.AddConstraintAsync(
            session, table, AlterConstraintKind.Check, "ds_probe_toggle",
            new[] { "id" }, "id >= 0", null, null, CancellationToken.None);
        flags["alter_enable"] = enable.Succeeded ? 1 : 0;
        Console.WriteLine("TOGGLE enable=" + enable.Detail);

        await AlterationRunner.DropConstraintAsync(
            session, table, "ds_probe_toggle", AlterConstraintKind.Check, CancellationToken.None);
    }

    private static async Task PrepareScratchAsync(IDbSession session, string container)
    {
        var parent = SchemaActions.QuoteQualified(session.Dialect, container, ScratchParent);
        var child = SchemaActions.QuoteQualified(session.Dialect, container, ScratchChild);
        await ExecuteIgnoreAsync(session, "drop table if exists " + child + ";");
        await ExecuteIgnoreAsync(session, "drop table if exists " + parent + ";");
        await ExecuteIgnoreAsync(session, "drop table if exists " + ScratchChild + ";");
        await ExecuteIgnoreAsync(session, "drop table if exists " + ScratchParent + ";");
        await session.ExecuteAsync(
            "create table " + parent + " (id integer, name text)", CancellationToken.None);
        await session.ExecuteAsync(
            "create table " + child + " (id integer, parent_id integer)", CancellationToken.None);
    }

    private static async Task CleanupScratchAsync(IDbSession session, string container)
    {
        if (Environment.GetEnvironmentVariable("DS_UI_SKIP_RECOVERY") == "1")
        {
            Console.WriteLine("ALTER recovery=SKIP:DS_UI_SKIP_RECOVERY=1");
            return;
        }

        var parent = SchemaActions.QuoteQualified(session.Dialect, container, ScratchParent);
        var child = SchemaActions.QuoteQualified(session.Dialect, container, ScratchChild);
        await ExecuteIgnoreAsync(session, "drop table if exists " + child + ";");
        await ExecuteIgnoreAsync(session, "drop table if exists " + parent + ";");
        Console.WriteLine("ALTER recovery=OK:临时表已摘除");
    }

    private static async Task ExecuteIgnoreAsync(IDbSession session, string sql)
    {
        try
        {
            await session.ExecuteAsync(sql, CancellationToken.None);
        }
        catch (ProviderException)
        {
            // 清理阶段的报错不阻断后续流程。
        }
    }

    private static async Task<DbObject?> FindTableAsync(IDbSession session)
    {
        IReadOnlyList<ContainerInfo> containers;
        try
        {
            containers = await session.GetContainersAsync(CancellationToken.None);
        }
        catch (ProviderException)
        {
            return null;
        }

        foreach (var container in containers)
        {
            IReadOnlyList<DbObject> objects;
            try
            {
                objects = await session.GetObjectsAsync(container.Name, CancellationToken.None);
            }
            catch (ProviderException)
            {
                continue;
            }

            var table = objects.FirstOrDefault(static o => o.Kind.Equals("table", StringComparison.OrdinalIgnoreCase));
            if (table is not null)
            {
                return table;
            }
        }

        return null;
    }

    private static void RunPersistenceRoundTrip(Dictionary<string, int> flags)
    {
        var folder = Path.Combine(Path.GetTempPath(), "datasurf-alter-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "ui.json");
            var settings = UiSettings.Load(path);
            settings.ObjectColorTags["public/demo_customer"] = "#3574F0";
            settings.ColorPropagateToSchema = true;
            settings.ColumnLanguageTags["demo_customer/email"] = "json";
            settings.Save();

            var reload = UiSettings.Load(path);
            flags["color"] = reload.ObjectColorTags.TryGetValue("public/demo_customer", out var color)
                             && color.Equals("#3574F0", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            flags["colorprop"] = reload.ColorPropagateToSchema ? 1 : 0;
            flags["inject"] = reload.ColumnLanguageTags.TryGetValue("demo_customer/email", out var language)
                              && language.Equals("json", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

            reload.ColumnLanguageTags.Remove("demo_customer/email");
            reload.Save();
            var restored = UiSettings.Load(path);
            flags["uninject"] = restored.ColumnLanguageTags.Count == 0 ? 1 : 0;
            Console.WriteLine("PERSIST color=" + flags["color"] + " colorprop=" + flags["colorprop"]
                              + " inject=" + flags["inject"] + " uninject=" + flags["uninject"]);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static string Format(IReadOnlyDictionary<string, int> flags)
    {
        string[] order =
        [
            "alter_comment", "alter_comment_revert", "alter_constraint", "alter_unique", "alter_pk",
            "alter_fk", "alter_disable", "alter_enable", "color", "colorprop", "inject", "uninject",
            "subquery", "flip",
        ];
        return string.Join(" ", order.Select(key => key + "=" + flags.GetValueOrDefault(key)));
    }

    private static async Task CaptureAsync(ShellWindow window)
    {
        var shot = Environment.GetEnvironmentVariable("DS_UI_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        await Task.Delay(500);
        using var bitmap = new RenderTargetBitmap(new PixelSize(1440, 900), new Vector(96, 96));
        bitmap.Render(window);
        bitmap.Save(shot, PngBitmapEncoderOptions.Default);
        Console.WriteLine("SHOT=" + shot + " 1440x900 alter");
    }
}
