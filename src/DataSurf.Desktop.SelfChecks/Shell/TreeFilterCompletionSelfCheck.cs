using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using DataSurf.Desktop.Schema.Tree.Completion;

namespace DataSurf.Desktop.SelfChecks.Shell;

/// <summary>
/// D21 结构树本地过滤框键入补全无人值守取证（门控 DS_UI_D21=1）：
/// 种子已加载树节点与历史条目，键入前缀弹出候选；截图走 DS_UI_D21_SHOT（回退 DS_UI_SHOT）。
/// </summary>
internal static class TreeFilterCompletionSelfCheck
{
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        var references = new[]
        {
            new ObjectRef("public", "users", "table"),
            new ObjectRef("public", "orders", "table"),
            new ObjectRef("public", "user_sessions", "view"),
            new ObjectRef("public", "audit_log", "table"),
        };
        foreach (var reference in references)
        {
            var node = window.TreeForTest.DebugNodeForTest(reference.Name);
            node.ObjectRef = reference;
            window.TreeForTest.AddRowForTest(node);
        }

        var box = window.TreeFilterBoxForTest;
        if (box is null)
        {
            Console.WriteLine("D21_FILTER_BOX=missing");
            return;
        }

        box.History?.Add("user_archive", 10);
        box.TypeCharForTest("u");

        var shot = Environment.GetEnvironmentVariable("DS_UI_D21_SHOT")
            ?? Environment.GetEnvironmentVariable("DS_UI_SHOT");
        if (!string.IsNullOrWhiteSpace(shot))
        {
            await Task.Delay(300);
            await CaptureAsync(window, box, shot);
        }

        Console.WriteLine("D21_COMPLETION open=" + box.CompletionIsOpenForTest
            + " count=" + box.CompletionCandidateCountForTest);
    }

    private static async Task CaptureAsync(ShellWindow window, FilterCompletionBox box, string path)
    {
        var width = (int)Math.Max(window.Bounds.Width, 320);
        var height = (int)Math.Max(window.Bounds.Height, 240);

        // 补全浮层是独立顶层，主窗位图不带它；把候选列表挂到独立临时窗，真实布局后离屏渲染候选展开态。
        var list = box.DetachCompletionListForTest();
        var snapshot = new Window
        {
            Width = 320,
            Height = 220,
            Title = "D21",
            Background = Palette.Surface,
            Content = list,
        };
        snapshot.Show(window);
        await Task.Delay(300);

        var panelPath = Path.Combine(Path.GetDirectoryName(path)!, Path.GetFileNameWithoutExtension(path) + "-panel.png");
        var panelWidth = (int)Math.Max(snapshot.Bounds.Width, 200);
        var panelHeight = (int)Math.Max(snapshot.Bounds.Height, 80);
        using var panelBitmap = new RenderTargetBitmap(new PixelSize(panelWidth, panelHeight), new Vector(96, 96));
        panelBitmap.Render(snapshot);
        panelBitmap.Save(panelPath, PngBitmapEncoderOptions.Default);
        Console.WriteLine("SHOT=" + panelPath + " " + panelWidth + "x" + panelHeight);
        snapshot.Close();

        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        bitmap.Render(window);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
        Console.WriteLine("SHOT=" + path + " " + width + "x" + height);
    }
}
