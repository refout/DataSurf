using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace DataSurf.Desktop.SelfChecks.Shell.Tree;

/// <summary>
/// 结构树三态取证自检（<c>DS_UI_TREE_STATES=1</c> 门控）：独立构造三行结构树，
/// 分别渲染「选中·焦点在树」「选中·焦点在别处」「未选中·悬停」三张 PNG 到
/// <c>DS_UI_TREE_STATES_OUT</c>（缺省 <c>artifacts/tree-states-26</c>），供脚本取色 / 量高。
/// 失焦与悬停不经真实指针注入，由 <see cref="SchemaTree"/> 自检钩子驱动，与产品事件订阅同一套行态口径。
/// </summary>
internal static class TreeStatesSelfCheck
{
    private const double PanelWidth = 300;
    private const double PanelHeight = 200;

    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var outDir = Environment.GetEnvironmentVariable("DS_UI_TREE_STATES_OUT");
        if (string.IsNullOrWhiteSpace(outDir))
        {
            outDir = Path.Combine("artifacts", "tree-states-26");
        }

        Directory.CreateDirectory(outDir);

        var tree = new SchemaTree(
            _ => { },
            (_, _) => { },
            _ => Task.CompletedTask,
            _ => { });
        var row1 = tree.DebugNodeForTest("users");
        var row2 = tree.DebugNodeForTest("orders");
        var row3 = tree.DebugNodeForTest("logs");
        tree.AddRowForTest(row1);
        tree.AddRowForTest(row2);
        tree.AddRowForTest(row3);

        var shell = new Window { Content = tree.View, Width = PanelWidth, Height = PanelHeight };
        shell.Show();
        shell.Measure(new Size(PanelWidth, PanelHeight));
        shell.Arrange(new Rect(0, 0, PanelWidth, PanelHeight));
        await Task.Delay(200);
        Dispatcher.UIThread.RunJobs();

        // 态 A：选中且树持有焦点。
        tree.SetSelectedForTest(row1);
        tree.RowStateSetFocusedForTest(true);
        Dispatcher.UIThread.RunJobs();
        var focusedHex = Hex(tree.RowStateBrushForTest(row1));
        var focusedPath = Path.Combine(outDir, "tree-state-focused-selected.png");
        Save(shell, focusedPath);

        // 态 B：选中但焦点在别处（失焦选中）。
        tree.RowStateSetFocusedForTest(false);
        Dispatcher.UIThread.RunJobs();
        var unfocusedHex = Hex(tree.RowStateBrushForTest(row1));
        var unfocusedPath = Path.Combine(outDir, "tree-state-unfocused-selected.png");
        Save(shell, unfocusedPath);

        // 态 C：未选中，悬停第三行。
        tree.SetSelectedForTest(null);
        tree.RowStateSetHoverForTest(row3);
        Dispatcher.UIThread.RunJobs();
        var hoverHex = Hex(tree.RowStateBrushForTest(row3));
        var hoverPath = Path.Combine(outDir, "tree-state-hover.png");
        Save(shell, hoverPath);

        var detail = Path.Combine(outDir, "tree-states.detail.txt");
        await File.WriteAllLinesAsync(detail, new[]
        {
            "tree-states #26 三态取证（深色口径）",
            $"rowMinHeight={row1.RowHeight.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)}",
            $"focusedSelected brush={focusedHex} png={Path.GetFileName(focusedPath)}",
            $"unfocusedSelected brush={unfocusedHex} png={Path.GetFileName(unfocusedPath)}",
            $"hover brush={hoverHex} png={Path.GetFileName(hoverPath)}",
        }, Encoding.UTF8);

        Console.WriteLine("TREE_STATES out=" + outDir);
        Console.WriteLine("TREE_STATES focused=" + focusedPath);
        Console.WriteLine("TREE_STATES unfocused=" + unfocusedPath);
        Console.WriteLine("TREE_STATES hover=" + hoverPath);
        Console.WriteLine("TREE_STATES detail=" + detail);
        desktop.Shutdown(0);
    }

    private static void Save(Window window, string path)
    {
        var size = window.Bounds.Size;
        using var bitmap = new RenderTargetBitmap(new PixelSize((int)size.Width, (int)size.Height), new Vector(96, 96));
        bitmap.Render(window);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
    }

    private static string Hex(IBrush? brush) =>
        brush is SolidColorBrush solid
            ? $"#{solid.Color.R:X2}{solid.Color.G:X2}{solid.Color.B:X2}"
            : "none";
}
