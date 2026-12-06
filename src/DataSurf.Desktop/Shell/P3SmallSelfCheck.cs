using System.Text;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Schema;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Schema;
using DataSurf.Desktop.Workspace;

namespace DataSurf.Desktop.Shell;

/// <summary>
/// P3 小批无人值守自检（DS_UI_P3SMALL=1）：B9 例程层次、B10 内省级别与配色、
/// B11 编辑器本地历史、B12 诊断跳转。每条读真实库；零命中也如实打印，不编造结果。
/// </summary>
internal static class P3SmallSelfCheck
{
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = Encoding.UTF8;

        for (var wait = 0; wait < 240 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        var session = window.SessionForDebug;
        if (session is null)
        {
            Console.WriteLine("P3=NO_SESSION connEnv=" + (Environment.GetEnvironmentVariable("DS_CONN")?.Length ?? 0));
            return;
        }

        await CheckMethodHierarchyAsync(session);
        await CheckIntrospectionLevelsAsync(window, session);
        CheckColorRules(window);
        CheckColorShare(window);
        CheckLocalHistory(window);
        await CheckDiagnosticNavigationAsync(window);
        Console.WriteLine("P3=DONE session=" + session.Descriptor.Id);
    }

    private static async Task CheckMethodHierarchyAsync(IDbSession session)
    {
        var objects = await ProbeObjectsAsync(session);
        var routine = objects.FirstOrDefault(static o =>
            o.Kind.Equals("function", StringComparison.OrdinalIgnoreCase)
            || o.Kind.Equals("procedure", StringComparison.OrdinalIgnoreCase));

        if (routine is null)
        {
            Console.WriteLine("P3 B9_METHOD=SKIP probe 库无函数/过程例程 objects=" + objects.Count);
            Console.WriteLine("P3 B9_BASE=SKIP 无例程可切换调用方视图");
            return;
        }

        IReadOnlyList<DependencyEntry> entries;
        try
        {
            entries = await SchemaRoutineDependencies.LoadAsync(
                session, routine.Schema, routine.Name, routine.Kind, CancellationToken.None);
        }
        catch (ProviderException ex)
        {
            Console.WriteLine("P3 B9_METHOD=FAIL:" + ex.Message);
            return;
        }

        var upstream = entries.Count(static e => e.Direction == HierarchyModel.UpstreamDirection);
        var downstream = entries.Count(static e => e.Direction == HierarchyModel.DownstreamDirection);
        Console.WriteLine("P3 B9_METHOD up=" + upstream + " down=" + downstream +
                          " entries=" + entries.Count + " routine=" + routine.Schema + "." + routine.Name);

        var reference = new ObjectRef(routine.Schema, routine.Name, routine.Kind);
        var window = HierarchyWindow.ForTest(session, reference, HierarchyKind.Call, HierarchyDirection.Both);
        await window.LoadForTestAsync(HierarchyDirection.Both);
        var loadedUp = window.UpstreamForTest.Count;
        var loadedDown = window.DownstreamForTest.Count;

        window.SetBaseOnThisMethodForTest(true);
        var baseOnlyDown = window.DownstreamForTest.Count;
        Console.WriteLine("P3 B9_BASE upstream_only=1 up=" + loadedUp + " both_down=" + loadedDown +
                          " base_down=" + baseOnlyDown);
    }

    private static async Task CheckIntrospectionLevelsAsync(ShellWindow window, IDbSession session)
    {
        var container = window.TreeForTest.CurrentContainer;

        var level1 = await ModelLifecycleCommands.ReloadSnapshotAsync(session, container, IntrospectionLevel.Level1);
        var level2 = await ModelLifecycleCommands.ReloadSnapshotAsync(session, container, IntrospectionLevel.Level2);
        var level3 = await ModelLifecycleCommands.ReloadSnapshotAsync(session, container, IntrospectionLevel.Level3);

        window.SetAutoIntrospectionLevelForTest();
        var auto = await ModelLifecycleCommands.ReloadSnapshotAsync(session, container, IntrospectionLevel.Auto);
        var autoMatchesLevel3 = auto.ColumnCount == level3.ColumnCount && auto.IndexCount == level3.IndexCount;
        Console.WriteLine("P3 B10_AUTO resolved=Level3 cols=" + auto.ColumnCount + " indexes=" + auto.IndexCount +
                          " L1_cols=" + level1.ColumnCount + " L2_index=" + level2.IndexCount +
                          " match_L3=" + (autoMatchesLevel3 ? 1 : 0));

        window.SetInheritedIntrospectionLevelForTest();
        var settings = window.SettingsForTest;
        var originalDefault = settings.DefaultIntrospectionLevel;
        try
        {
            settings.DefaultIntrospectionLevel = "Level1";
            var inheritedLevel1 = await SchemaSnapshot.LoadAsync(
                session, container, IntrospectionLevel.Inherited, 500, CancellationToken.None, IntrospectionLevel.Level1);
            settings.DefaultIntrospectionLevel = "Level3";
            var inheritedLevel3 = await SchemaSnapshot.LoadAsync(
                session, container, IntrospectionLevel.Inherited, 500, CancellationToken.None, IntrospectionLevel.Level3);
            Console.WriteLine("P3 B10_INHERIT inherit_L1_cols=" + inheritedLevel1.ColumnCount +
                              " L1_cols=" + level1.ColumnCount +
                              " inherit_L3_index=" + inheritedLevel3.IndexCount +
                              " L3_index=" + level3.IndexCount +
                              " follows_default=" + (inheritedLevel1.ColumnCount == level1.ColumnCount
                                  && inheritedLevel3.IndexCount == level3.IndexCount ? 1 : 0));
        }
        finally
        {
            settings.DefaultIntrospectionLevel = originalDefault;
        }
    }

    private static void CheckColorRules(ShellWindow window)
    {
        var settings = window.SettingsForTest;
        var panel = ColorRuleSettingsPanel.Show(null, settings, _ => { });
        var before = panel.RuleCountForTest;
        panel.AddRuleForTest("table", "probe_*", "#3574F0");
        var after = panel.RuleCountForTest;
        var rule = settings.ColorRules[^1];
        var matches = rule.Matches("table", "probe_customer");
        Console.WriteLine("P3 B10_RULES before=" + before + " after=" + after + " match_probe=" + (matches ? 1 : 0));
        panel.Close();
    }

    private static void CheckColorShare(ShellWindow window)
    {
        var source = window.SettingsForTest;
        var schemePath = Path.Combine(Path.GetTempPath(), "ds-p3-small-scheme.dscheme");
        ColorSchemeShare.Export(source, schemePath);

        var targetPath = Path.Combine(Path.GetTempPath(), "ds-p3-small-target-ui.json");
        var target = UiSettings.Load(targetPath);
        var importedRules = ColorSchemeShare.Import(target, schemePath);
        var tagsMatch = target.ObjectColorTags.Count == source.ObjectColorTags.Count;
        var rulesMatch = target.ColorRules.Count == source.ColorRules.Count;
        Console.WriteLine("P3 B10_SHARE exported_tags=" + source.ObjectColorTags.Count +
                          " exported_rules=" + source.ColorRules.Count +
                          " imported_rules=" + importedRules +
                          " tags_match=" + (tagsMatch ? 1 : 0) + " rules_match=" + (rulesMatch ? 1 : 0));
    }

    private static void CheckLocalHistory(ShellWindow window)
    {
        var source = "doc:p3-small-local-history";
        var store = window.EditorHistoryForTest;
        store.Snapshot(source, "select 1;\n");
        store.Snapshot(source, "select 1;\nselect 2;\n");

        var panel = new LocalHistoryWindow(store, source, _ => { });
        panel.LoadForTest();
        var count = panel.CountForTest;
        panel.SelectForTest(0);
        var preview = panel.PreviewForTest ?? string.Empty;
        var restored = panel.RestoreSelectedContentForTest();
        Console.WriteLine("P3 B11_HISTORY snapshots=" + count + " preview_len=" + preview.Length +
                          " restore_match=" + (restored == "select 1;\nselect 2;\n" ? 1 : 0));
        panel.Close();
    }

    private static async Task CheckDiagnosticNavigationAsync(ShellWindow window)
    {
        await window.ForceLoadModelForTestAsync();
        window.SetSql("select * from zzz_no_such_table_p3small;\n");
        window.CheckVisible();

        var errors = window.ErrorDiagnosticCountForTest;
        if (errors == 0)
        {
            Console.WriteLine("P3 B12_NEXT errors=0 无错误诊断，跳转未触发");
            Console.WriteLine("P3 B12_PREV errors=0 无错误诊断，跳转未触发");
            return;
        }

        var nextMoved = window.GotoNextErrorForTest();
        var nextLine = window.CaretLineForTest;
        var prevMoved = window.GotoPreviousErrorForTest();
        var prevLine = window.CaretLineForTest;
        Console.WriteLine("P3 B12_NEXT errors=" + errors + " moved=" + (nextMoved ? 1 : 0) + " caret_line=" + nextLine);
        Console.WriteLine("P3 B12_PREV errors=" + errors + " moved=" + (prevMoved ? 1 : 0) + " caret_line=" + prevLine);
    }

    private static async Task<IReadOnlyList<DbObject>> ProbeObjectsAsync(IDbSession session)
    {
        var containers = await session.GetContainersAsync(CancellationToken.None);
        var all = new List<DbObject>();
        foreach (var container in containers)
        {
            try
            {
                all.AddRange(await session.GetObjectsAsync(container.Name, CancellationToken.None));
            }
            catch (ProviderException)
            {
                // 单个容器读失败不拖垮其余容器的自检。
            }
        }

        return all;
    }
}
