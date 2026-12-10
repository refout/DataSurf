using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using IO = System.IO;

namespace DataSurf.Desktop.SelfChecks.Shell.Spacing;

/// <summary>
/// #33 间距体系取证自检（<c>DS_UI_SPACING33=1</c> 门控）：离屏渲染图标-文字、组内元素、
/// 面板内边距、区块之间、大区块五档代表画面到 <c>DS_UI_SPACING33_DIR</c>
/// （缺省 <c>artifacts/spacing-33</c>），回读声明间距与 Measure/Arrange 后的实测间隙。
/// 像素间隙由 <c>tools/measure_spacing_33.py</c> 对落盘 PNG 复核；本自检不把声明值当作像素结果。
/// 刻度全部取自 <see cref="Tokens"/>，不自创数值。
/// </summary>
internal static class SpacingSelfCheck
{
    private const int RowWidth = 220;
    private const int RowHeight = 40;

    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var dir = Environment.GetEnvironmentVariable("DS_UI_SPACING33_DIR") ?? IO.Path.Combine("artifacts", "spacing-33");
        Directory.CreateDirectory(dir);

        var records = new List<string>();
        try
        {
            records.Add(RenderIconTextGap(dir));
            records.Add(RenderGroupGap(dir));
            records.Add(RenderPanelInset(dir));
            records.Add(RenderSectionGap(dir));
            records.Add(RenderBlockGap(dir));
        }
        finally
        {
            var detail = IO.Path.Combine(dir, "spacing33.detail.txt");
            await File.WriteAllLinesAsync(detail, records, System.Text.Encoding.UTF8);
            foreach (var record in records)
            {
                Console.WriteLine("SPACING33 " + record);
            }

            Console.WriteLine("SPACING33-DONE dir=" + dir);
            desktop.Shutdown(0);
        }
    }

    private static string RenderIconTextGap(string dir)
    {
        var icon = Icons.View("database", Tokens.IconSize, Palette.Muted);
        var text = new TextBlock { Text = "schema", FontSize = Tokens.FontBase, VerticalAlignment = VerticalAlignment.Center };
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.IconTextGap,
            Children = { icon, text },
        };
        var host = ShowAndArrange(row, RowWidth, RowHeight);

        var png = IO.Path.Combine(dir, "icon-text-4.png");
        SaveHostPng(host, png, RowWidth, RowHeight);

        var gap = text.Bounds.Left - icon.Bounds.Right;
        return Record("icon-text-4", png, "Spacing", Tokens.IconTextGap, gap);
    }

    private static string RenderGroupGap(string dir)
    {
        var first = new Button { Classes = { "icon" }, Content = Icons.View("refresh", Tokens.IconSize, Palette.Text) };
        var second = new Button { Classes = { "icon" }, Content = Icons.View("table", Tokens.IconSize, Palette.Text) };
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Tokens.GroupGap,
            Children = { first, second },
        };
        var host = ShowAndArrange(row, RowWidth, RowHeight);

        var png = IO.Path.Combine(dir, "group-8.png");
        SaveHostPng(host, png, RowWidth, RowHeight);

        var gap = second.Bounds.Left - first.Bounds.Right;
        return Record("group-8", png, "Spacing", Tokens.GroupGap, gap);
    }

    private static string RenderPanelInset(string dir)
    {
        var child = new Border
        {
            Width = 80,
            Height = 24,
            Background = Palette.SurfaceAlt,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        var panel = new Border { Padding = new Thickness(Tokens.PanelInset), Child = child };
        var host = ShowAndArrange(panel, 200, 100);

        var png = IO.Path.Combine(dir, "panel-12.png");
        SaveHostPng(host, png, 200, 100);

        var inset = child.Bounds.Left;
        return Record("panel-12", png, "PaddingLeft", Tokens.PanelInset, inset);
    }

    private static string RenderSectionGap(string dir)
    {
        var first = new TextBlock { Text = "标题", FontSize = Tokens.FontBase };
        var second = new TextBlock { Text = "说明文字", FontSize = Tokens.FontSmall };
        var stack = new StackPanel
        {
            Spacing = Tokens.SectionGap,
            Children = { first, second },
        };
        var host = ShowAndArrange(stack, RowWidth, 120);

        var png = IO.Path.Combine(dir, "section-16.png");
        SaveHostPng(host, png, RowWidth, 120);

        var gap = second.Bounds.Top - first.Bounds.Bottom;
        return Record("section-16", png, "Spacing", Tokens.SectionGap, gap);
    }

    private static string RenderBlockGap(string dir)
    {
        var first = new Border { Height = 32, Background = Palette.SurfaceAlt };
        var second = new Border { Height = 32, Background = Palette.SurfaceAlt };
        var stack = new StackPanel
        {
            Spacing = Tokens.BlockGap,
            Children = { first, second },
        };
        var host = ShowAndArrange(stack, RowWidth, 140);

        var png = IO.Path.Combine(dir, "block-24.png");
        SaveHostPng(host, png, RowWidth, 140);

        var gap = second.Bounds.Top - first.Bounds.Bottom;
        return Record("block-24", png, "Spacing", Tokens.BlockGap, gap);
    }

    private static Window ShowAndArrange(Control content, double width, double height)
    {
        var host = new Window { Content = content };
        host.Show();
        host.Measure(new Size(width, height));
        host.Arrange(new Rect(0, 0, width, height));
        Dispatcher.UIThread.RunJobs();
        return host;
    }

    private static void SaveHostPng(Window host, string png, int width, int height)
    {
        try
        {
            using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
            bitmap.Render(host);
            bitmap.Save(png, PngBitmapEncoderOptions.Default);
        }
        catch (Exception ex)
        {
            Console.WriteLine("SPACING33-SHOT_FAIL=" + IO.Path.GetFileName(png) + " " + ex.GetType().Name + ":" + ex.Message);
        }
    }

    private static string Record(string state, string png, string metric, double declared, double measured) =>
        string.Format(
            CultureInfo.InvariantCulture,
            "state={0} png={1} metric={2} declared={3:F1} measuredGap={4:F1}",
            state,
            IO.Path.GetFileName(png),
            metric,
            declared,
            measured);
}
