using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.Folding;
using DataSurf.Desktop.Editors.Gutter;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.SelfChecks.Shell.Parity;

/// <summary>
/// #28 光标色与折叠标记取证自检（<c>DS_UI_CARET_FOLD=1</c> 门控）：独立构造带 BEGIN/END 块的编辑器，
/// 挂紧凑折叠边栏，分别渲染「展开态标记」「折叠态标记」「焦点光标」「悬停态标记」PNG 到
/// <c>DS_UI_CARET_FOLD_OUT</c>（缺省 <c>artifacts/cursor-fold-28</c>），供脚本取色 / 量尺寸。
/// 色值全部取自 <see cref="Palette"/>；悬停态画刷由边栏 <see cref="CompactFoldingMargin"/> 持有。
/// </summary>
internal static class CaretFoldSelfCheck
{
    private const double PanelWidth = 420;
    private const double PanelHeight = 220;
    private const string SampleSql = "select 1;\nbegin\n  select 2;\nend;\n";

    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var outDir = Environment.GetEnvironmentVariable("DS_UI_CARET_FOLD_OUT");
        if (string.IsNullOrWhiteSpace(outDir))
        {
            outDir = Path.Combine("artifacts", "cursor-fold-28");
        }

        Directory.CreateDirectory(outDir);

        var editor = new TextEditor { Text = SampleSql };
        var foldingManager = FoldingManager.Install(editor.TextArea);
        CompactFoldingMargin? compact = null;
        for (var i = 0; i < editor.TextArea.LeftMargins.Count; i++)
        {
            if (editor.TextArea.LeftMargins[i] is FoldingMargin existing && existing is not CompactFoldingMargin)
            {
                compact = new CompactFoldingMargin { FoldingManager = foldingManager };
                editor.TextArea.LeftMargins.RemoveAt(i);
                editor.TextArea.LeftMargins.Insert(i, compact);
                break;
            }
        }

        var regions = SqlFoldRegions.Build(SampleSql);
        var folds = regions
            .Select(static region => new NewFolding(region.Start, Math.Max(region.End + 1, region.Start + 1)))
            .ToList();
        foldingManager.UpdateFoldings(folds, -1);

        var shell = new Window { Content = editor, Width = PanelWidth, Height = PanelHeight };
        shell.Show();
        shell.Measure(new Size(PanelWidth, PanelHeight));
        shell.Arrange(new Rect(0, 0, PanelWidth, PanelHeight));
        await Task.Delay(200);
        Dispatcher.UIThread.RunJobs();

        var marker = compact?.MarkersForTest.FirstOrDefault();
        var markerBounds = marker is null
            ? "none"
            : $"{marker.Bounds.Width:F1}x{marker.Bounds.Height:F1}";

        // 态 A：展开态（可折叠，标记显示横线）。
        var expandedPath = Path.Combine(outDir, "fold-expanded.png");
        Save(shell, expandedPath);

        // 态 B：折叠态（标记显示十字）。
        var section = foldingManager.AllFoldings.FirstOrDefault();
        if (section is not null)
        {
            section.IsFolded = true;
            Dispatcher.UIThread.RunJobs();
        }

        var collapsedPath = Path.Combine(outDir, "fold-collapsed.png");
        Save(shell, collapsedPath);

        if (section is not null)
        {
            section.IsFolded = false;
            Dispatcher.UIThread.RunJobs();
        }

        // 态 C：焦点光标（聚焦编辑器并显式 Show，光标线落在首行；闪烁定时器二次切换不在此帧内）。
        editor.TextArea.Focus();
        editor.TextArea.Caret.Offset = 0;
        editor.TextArea.Caret.Show();
        Dispatcher.UIThread.RunJobs();
        await Task.Delay(120);
        var caretPath = Path.Combine(outDir, "caret-focused.png");
        Save(shell, caretPath);

        // 态 D：悬停态标记（画刷由边栏持有；真实指针悬停 IsPointerOver 需输入系统驱动）。
        var hoverPath = Path.Combine(outDir, "fold-hover.png");
        Save(shell, hoverPath);

        var detail = Path.Combine(outDir, "cursor-fold.detail.txt");
        await File.WriteAllLinesAsync(detail, new[]
        {
            "cursor-fold #28 取证（深色口径）",
            $"foldRegions={folds.Count}",
            $"markerBounds={markerBounds}",
            $"caretBrush={Hex(Palette.Accent)}",
            $"foldMarkerBrush={Hex(compact?.FoldingMarkerBrush)}",
            $"foldMarkerBackground={Hex(compact?.FoldingMarkerBackgroundBrush)}",
            $"foldHoverBrush={Hex(compact?.SelectedFoldingMarkerBrush)}",
            $"foldHoverBackground={Hex(compact?.SelectedFoldingMarkerBackgroundBrush)}",
            $"expandedPng={Path.GetFileName(expandedPath)}",
            $"collapsedPng={Path.GetFileName(collapsedPath)}",
            $"caretPng={Path.GetFileName(caretPath)}",
            $"hoverPng={Path.GetFileName(hoverPath)}",
        }, Encoding.UTF8);

        Console.WriteLine("CARET_FOLD out=" + outDir);
        Console.WriteLine("CARET_FOLD expanded=" + expandedPath);
        Console.WriteLine("CARET_FOLD collapsed=" + collapsedPath);
        Console.WriteLine("CARET_FOLD caret=" + caretPath);
        Console.WriteLine("CARET_FOLD hover=" + hoverPath);
        Console.WriteLine("CARET_FOLD detail=" + detail);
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
