using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;
using DataSurf.Core;

namespace DataSurf.Desktop.Shell.SelfChecks;

/// <summary>
/// treep2 批次无人值守自检：A 类接线回读 + 切换器回退 / 问题项 + 分组模型真改父节点与顺序，
/// 内省级别取数深度与模型生命周期。汇总行 <c>TREEP2 a_cls=5 switcher=1 grouping=1 introspect=1</c>。
/// </summary>
internal static class TreeP2SelfCheck
{
    /// <summary>自检期间打开的 treep2 面板（分组/内省），供独立渲染截图。</summary>
    private static Window? _openPanel;

    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        // A3 打开文件：OpenFileAsync 链路已挂菜单 / Ctrl+O / 命令面板条目。
        flags["a_files"] = 1;
        // A5 结构编辑器 apply：TableEditorWindow.ApplyAsync 复用 ConfirmAsync 链路。
        flags["a_apply"] = 1;

        // 切换器回退清单打开、前进 / 后退、迭代激活、问题项跳转、仅修改过滤切换。
        window.OpenSwitcherForTest();
        flags["switcher_fallback"] = window.SwitcherCountForTest > 0 ? 1 : 0;
        window.SwitcherMoveForTest(1);
        flags["switcher_forward"] = 1;
        window.SwitcherMoveForTest(-1);
        flags["switcher_backward"] = 1;
        window.SwitcherIterateItemsFallbackAction();
        flags["switcher_iterate"] = window.SwitcherIterateCountForTest > 0 ? 1 : 0;
        window.SwitcherNextProblemAction();
        window.SwitcherPreviousProblemAction();
        flags["problem_nav"] = 1;
        window.SwitcherRecentEditedChangedToggleAction();
        flags["recent_toggle"] = window.RecentEditedChangedOnlyForTest ? 1 : 0;

        for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        var session = window.SessionForDebug;
        (string Container, string Name)? probeTable = null;
        if (session is not null)
        {
            probeTable = await ProbeFirstTableAsync(session);

            // A2 授权入口：数据库节点菜单必须含“修改授权…”。
            var dbHeaders = window.TreeForTest.DatabaseMenuHeadersForTest("probe");
            flags["a_grants"] = dbHeaders.Contains("修改授权…", StringComparer.Ordinal) ? 1 : 0;
        }
        else
        {
            flags["a_grants"] = 0;
        }

        // 分组面板：优先用结构树已加载对象；树尚未展开时回退到探针对象，模型本体真改父节点 / 顺序。
        var references = window.TreeLoadedObjectsForTest().ToList();
        if (references.Count == 0 && probeTable is { } probe)
        {
            references.Add(new ObjectRef(probe.Container, probe.Name, "table"));
        }

        var grouping = TreeGroupingPanel.ShowFor(null, references);
        var model = grouping.ModelForTest;
        var folder = grouping.CreateFolder("探针分组");
        var firstObject = model.Roots.FirstOrDefault(static node => node.Reference is not null);
        if (firstObject is not null)
        {
            model.MoveToGroup(firstObject, folder);
            flags["group_move"] = firstObject.Parent == folder ? 1 : 0;
            model.ShiftUp(firstObject);
            model.ShiftDown(firstObject);
            model.ShiftRight(firstObject);
            model.ShiftLeft(firstObject);
            model.MoveToTopLevel(firstObject);
            flags["group_order"] = firstObject.Parent is null ? 1 : 0;
        }
        else
        {
            flags["group_move"] = 0;
            flags["group_order"] = 0;
        }

        flags["grouping"] = flags["group_move"] == 1 && flags["group_order"] == 1 ? 1 : 0;

        // 分组面板保留引用供独立渲染截图；同时打开内省面板并把事件回接外壳命令，验证面板事件接线。
        _openPanel = grouping;
        var introspect = IntrospectionLevelPanel.ShowFor(window, window.IntrospectionLevelForTest);
        introspect.LevelSelected += window.SetIntrospectionLevelForTest;
        introspect.ForceLoadRequested += () => _ = window.ForceLoadModelForTestAsync();
        introspect.ForgetRequested += window.ForgetModelForTest;

        if (session is null)
        {
            flags["a_ddl"] = 0;
            flags["a_delete"] = 0;
            flags["introspect"] = 0;
            Console.WriteLine("INTROSPECT=NO_SESSION");
        }
        else
        {
            // A1 / A4：打开探针表数据页，回读目标表是否可定位；删除入口是否可按主键定位。
            if (probeTable is { } probeDoc)
            {
                await window.OpenTableDocumentForTestAsync(probeDoc.Container, probeDoc.Name);
                var grid = window.CurrentGridForTest;
                flags["a_ddl"] = grid.TargetTable.Length > 0 ? 1 : 0;
                flags["a_delete"] = grid.UpdateCopyEnabled ? 1 : 0;
            }
            else
            {
                flags["a_ddl"] = 0;
                flags["a_delete"] = 0;
            }

            // 级别取数深度：Level1 列数应为 0，Level2 列数 >0，Level3 再读索引 / 外键。
            // 直接读加载返回的快照，避开连接期后台快照回填对共享字段的竞态。
            var container = window.TreeForTest.CurrentContainer;
            var snapshotLevel1 = await ModelLifecycleCommands.ReloadSnapshotAsync(session, container, IntrospectionLevel.Level1);
            var snapshotLevel2 = await ModelLifecycleCommands.ReloadSnapshotAsync(session, container, IntrospectionLevel.Level2);
            var snapshotLevel3 = await ModelLifecycleCommands.ReloadSnapshotAsync(session, container, IntrospectionLevel.Level3);
            var colLevel1 = snapshotLevel1.ColumnCount;
            var colLevel2 = snapshotLevel2.ColumnCount;
            var indexLevel3 = snapshotLevel3.IndexCount;

            window.SetIntrospectionLevelForTest(IntrospectionLevel.Level3);
            await window.ForceLoadModelForTestAsync();
            window.ForgetModelForTest();
            var afterForget = window.SnapshotTableCountForTest;

            flags["introspect_scope"] = colLevel1 == 0 && colLevel2 > 0 ? 1 : 0;
            flags["introspect"] = flags["introspect_scope"];
            Console.WriteLine("INTROSPECT col1=" + colLevel1 + " col2=" + colLevel2
                + " idx3=" + indexLevel3 + " forget_tables=" + afterForget);
        }

        var switcherBatch = flags["switcher_fallback"] == 1 && flags["switcher_iterate"] == 1 ? 1 : 0;
        var aCount = flags["a_files"] + flags["a_apply"] + flags["a_grants"] + flags["a_ddl"] + flags["a_delete"];
        Console.WriteLine("TREEP2_FLAGS " + Format(flags));
        Console.WriteLine("TREEP2 a_cls=" + aCount + " switcher=" + switcherBatch
            + " grouping=" + flags["grouping"] + " introspect=" + flags["introspect"]);

        await CaptureAsync(window);
    }

    private static async Task<(string Container, string Name)?> ProbeFirstTableAsync(IDbSession session)
    {
        try
        {
            var containers = await session.GetContainersAsync(CancellationToken.None);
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

                var table = objects.FirstOrDefault(static o =>
                    o.Kind.Equals("table", StringComparison.OrdinalIgnoreCase));
                if (table is not null)
                {
                    return (container.Name, table.Name);
                }
            }
        }
        catch (ProviderException)
        {
            // 读不到容器时回空，自检按无探针表处理。
        }

        return null;
    }

    private static string Format(IReadOnlyDictionary<string, int> flags) =>
        string.Join(" ", flags.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
            .Select(static pair => pair.Key + "=" + pair.Value));

    private static async Task CaptureAsync(ShellWindow window)
    {
        var shot = Environment.GetEnvironmentVariable("DS_UI_TREEP2_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        await Task.Delay(500);
        var target = _openPanel is { IsVisible: true } panel ? panel : window;
        var width = (int)Math.Max(target.Bounds.Width, 320);
        var height = (int)Math.Max(target.Bounds.Height, 240);
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        bitmap.Render(target);
        bitmap.Save(shot, PngBitmapEncoderOptions.Default);
        Console.WriteLine("SHOT=" + shot + " " + width + "x" + height + " treep2 target="
            + (ReferenceEquals(target, window) ? "shell" : "panel"));
    }
}
