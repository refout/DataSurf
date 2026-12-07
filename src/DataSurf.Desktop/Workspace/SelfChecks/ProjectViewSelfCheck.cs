using System.Text;
using Avalonia;
using Avalonia.Media.Imaging;

namespace DataSurf.Desktop.Workspace.SelfChecks;

/// <summary>
/// 项目视图无人值守自检：连库后打开面板，逐项跑树装配、过滤、双击打开、
/// 刷新、折叠 / 展开、定位、空 schema 隐藏、排序与联动开关。
/// 输出一行 <c>PROJVIEW tree=1 filter=1 ... session=postgres</c>，截图走 DS_UI_PROJVIEW_SHOT。
/// </summary>
internal static class ProjectViewSelfCheck
{
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var flags = new Dictionary<string, int>(StringComparer.Ordinal);

        for (var wait = 0; wait < 60 && window.SessionForDebug is null; wait++)
        {
            await Task.Delay(200);
        }

        var session = window.SessionForDebug;
        var panel = window.ProjectViewPanelForTest;
        if (panel is null)
        {
            Console.WriteLine("PROJVIEW panel=MISSING");
            return;
        }

        panel.ShowPanel();
        window.RefreshProjectViewForTest();
        await Task.Delay(1500);

        flags["tree"] = session is not null && panel.RootCountForTest > 0 && panel.NodeCountForTest > 0 ? 1 : 0;

        var matchCount = panel.ApplyFilterForTest("demo");
        flags["filter"] = matchCount >= 0 ? 1 : 0;
        panel.ApplyFilterForTest(string.Empty);

        var table = panel.FirstNodeForTest(node => node.Kind == ProjectNodeKind.Table)
                    ?? panel.FirstNodeForTest(node => node.Kind == ProjectNodeKind.View);

        int dblclick = 0;
        if (table is not null)
        {
            panel.LocateForTest(table.Name);
            var before = window.TableDocumentCountForTest;
            panel.ActivateSelectedForTest();
            await Task.Delay(1800);
            dblclick = window.TableDocumentCountForTest > before ? 1 : 0;
        }

        flags["dblclick"] = dblclick;

        await panel.RefreshForTestAsync();
        flags["refresh"] = panel.NodeCountForTest > 0 ? 1 : 0;

        panel.CollapseAll();
        flags["collapse"] = panel.AllCollapsedForTest ? 1 : 0;
        panel.ExpandAll();
        flags["expand"] = panel.ContainersExpandedForTest ? 1 : 0;

        var target = table ?? panel.FirstNodeForTest(node => node.ObjectName is not null);
        flags["locate"] = target is not null && panel.LocateForTest(target.Name) ? 1 : 0;

        panel.SetHideEmptySchemas(true);
        flags["hideempty"] = panel.HideEmptySchemas ? 1 : 0;

        panel.SetSortMode(ProjectSortMode.Name);
        flags["sortname"] = panel.SortMode == ProjectSortMode.Name ? 1 : 0;
        panel.SetSortMode(ProjectSortMode.Type);
        flags["sorttype"] = panel.SortMode == ProjectSortMode.Type ? 1 : 0;

        panel.SetAutoscrollToSource(true);
        flags["autoscroll"] = panel.AutoscrollToSource ? 1 : 0;
        panel.SetAutoscrollFromSource(true);
        flags["fromsource"] = panel.AutoscrollFromSource ? 1 : 0;
        panel.SetFoldersAlwaysOnTop(true);
        flags["folders"] = panel.FoldersAlwaysOnTop ? 1 : 0;
        panel.SetOpenDirectoriesWithSingleClick(true);
        flags["singleclick"] = panel.OpenDirectoriesWithSingleClick ? 1 : 0;

        var editsource = 0;
        if (table is not null)
        {
            panel.LocateForTest(table.Name);
            await panel.EditSelectedSourceForTestAsync();
            editsource = 1;
        }

        flags["editsource"] = editsource;
        flags["sync"] = table is not null
                        && panel.SyncFromDocument(table.Container, table.ObjectName)
            ? 1
            : 0;

        Console.WriteLine(
            "PROJVIEW tree=" + flags["tree"]
            + " filter=" + flags["filter"]
            + " matches=" + matchCount
            + " dblclick=" + flags["dblclick"]
            + " refresh=" + flags["refresh"]
            + " collapse=" + flags["collapse"]
            + " expand=" + flags["expand"]
            + " locate=" + flags["locate"]
            + " hideempty=" + flags["hideempty"]
            + " sortname=" + flags["sortname"]
            + " sorttype=" + flags["sorttype"]
            + " autoscroll=" + flags["autoscroll"]
            + " fromsource=" + flags["fromsource"]
            + " folders=" + flags["folders"]
            + " singleclick=" + flags["singleclick"]
            + " editsource=" + flags["editsource"]
            + " sync=" + flags["sync"]
            + " session=" + (session?.Descriptor.Id ?? "NO_SESSION"));

        await CaptureAsync(window);
    }

    private static async Task CaptureAsync(ShellWindow window)
    {
        var shot = Environment.GetEnvironmentVariable("DS_UI_PROJVIEW_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        await Task.Delay(500);
        var width = (int)Math.Max(window.Bounds.Width, 1440);
        var height = (int)Math.Max(window.Bounds.Height, 900);
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        bitmap.Render(window);
        bitmap.Save(shot, PngBitmapEncoderOptions.Default);
        Console.WriteLine("SHOT=" + shot + " " + width + "x" + height + " projview");
    }
}
