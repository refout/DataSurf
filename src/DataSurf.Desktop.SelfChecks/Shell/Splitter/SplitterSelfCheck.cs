using System.Globalization;
using System.Reflection;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using DataSurf.Desktop.Workspace.Switcher;
using IO = System.IO;

namespace DataSurf.Desktop.SelfChecks.Shell.Splitter;

/// <summary>
/// #32 分割条 hover 与浮层圆角阴影取证自检（<c>DS_UI_SPLITTER32=1</c> 门控）：
/// 离屏渲染常态 / 悬停分割条与搜索、切换器浮层到 <c>DS_UI_SPLITTER32_DIR</c>
/// （缺省 <c>artifacts/splitter-32</c>），回读画刷实例、热区几何与圆角 / 阴影参数。
/// 像素 RGB 与色带宽度由 <c>tools/measure_splitter_32.py</c> 对落盘 PNG 实测，
/// 本自检不把声明尺寸当作像素结果。色值全部取自 <see cref="Palette"/>。
/// </summary>
internal static class SplitterSelfCheck
{
    private const int SplitterWidth = 400;
    private const int SplitterHeight = 16;
    private const int OverlayWidth = 560;
    private const int OverlayHeight = 180;

    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var dir = Environment.GetEnvironmentVariable("DS_UI_SPLITTER32_DIR");
        if (string.IsNullOrWhiteSpace(dir))
        {
            dir = IO.Path.Combine("artifacts", "splitter-32");
        }

        Directory.CreateDirectory(dir);

        var records = new List<string>();
        try
        {
            records.Add(RenderSplitter(dir, "splitter-normal", "常态分割条", null));
            records.Add(RenderSplitter(dir, "splitter-hover", "悬停分割条", ":pointerover"));
            records.Add(RenderOverlay(dir, "overlay-search", new SearchPalette()));
            records.Add(RenderOverlay(dir, "overlay-switcher", new SwitcherOverlay()));
        }
        finally
        {
            var detail = IO.Path.Combine(dir, "splitter32.detail.txt");
            await File.WriteAllLinesAsync(detail, records, Encoding.UTF8);
            foreach (var record in records)
            {
                Console.WriteLine("SPLIT32 " + record);
            }

            Console.WriteLine("SPLIT32-DONE dir=" + dir);
            desktop.Shutdown(0);
        }
    }

    private static string RenderSplitter(string dir, string name, string label, string? pseudo)
    {
        var splitter = SplitterStyles.ApplyResultSplitter(new GridSplitter
        {
            ResizeDirection = GridResizeDirection.Rows,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        });
        var host = new Window { Content = splitter };
        host.Show();
        host.Measure(new Size(SplitterWidth, SplitterHeight));
        host.Arrange(new Rect(0, 0, SplitterWidth, SplitterHeight));
        if (pseudo is not null)
        {
            ForcePseudo(splitter, pseudo);
        }

        Dispatcher.UIThread.RunJobs();

        var png = IO.Path.Combine(dir, name + ".png");
        using (var bitmap = new RenderTargetBitmap(new PixelSize(SplitterWidth, SplitterHeight), new Vector(96, 96)))
        {
            bitmap.Render(splitter);
            bitmap.Save(png, PngBitmapEncoderOptions.Default);
        }

        return string.Format(
            CultureInfo.InvariantCulture,
            "state={0} label={1} png={2} bg={3} height={4:F1} boundsH={5:F1} minH={6:F1}",
            name,
            label,
            IO.Path.GetFileName(png),
            BrushHex(splitter.Background),
            splitter.Height,
            splitter.Bounds.Height,
            splitter.MinHeight);
    }

    private static string RenderOverlay(string dir, string name, Border overlay)
    {
        // 浮层默认隐藏，离屏取证只在本自检会话内临时置可见，不回写产品状态。
        overlay.IsVisible = true;
        var host = new Window { Content = overlay };
        host.Show();
        host.Measure(new Size(OverlayWidth, OverlayHeight));
        host.Arrange(new Rect(0, 0, OverlayWidth, OverlayHeight));
        Dispatcher.UIThread.RunJobs();

        var png = IO.Path.Combine(dir, name + ".png");
        using (var bitmap = new RenderTargetBitmap(new PixelSize(OverlayWidth, OverlayHeight), new Vector(96, 96)))
        {
            bitmap.Render(overlay);
            bitmap.Save(png, PngBitmapEncoderOptions.Default);
        }

        var shadow = overlay.BoxShadow.Count > 0 ? overlay.BoxShadow[0] : default;
        return string.Format(
            CultureInfo.InvariantCulture,
            "overlay={0} type={1} png={2} radius={3:F1} shadowCount={4} offsetY={5:F1} blur={6:F1} shadowColor={7}",
            name,
            overlay.GetType().Name,
            IO.Path.GetFileName(png),
            overlay.CornerRadius.TopLeft,
            overlay.BoxShadow.Count,
            shadow.OffsetY,
            shadow.Blur,
            ColorHex(shadow.Color));
    }

    private static string BrushHex(IBrush? brush)
    {
        if (brush is null)
        {
            return "none";
        }

        if (brush is SolidColorBrush solid)
        {
            return ColorHex(solid.Color);
        }

        return brush.GetType().Name;
    }

    private static string ColorHex(Color color) =>
        "#" + color.R.ToString("X2", CultureInfo.InvariantCulture) +
        color.G.ToString("X2", CultureInfo.InvariantCulture) +
        color.B.ToString("X2", CultureInfo.InvariantCulture) +
        " A=" + color.A.ToString(CultureInfo.InvariantCulture);

    /// <summary>经反射把伪类写到控件的 PseudoClasses 集合，强制渲染悬停视觉态（同自检钩子链路）。</summary>
    private static void ForcePseudo(Control control, string pseudoClass)
    {
        var property = typeof(StyledElement).GetProperty(
            "PseudoClasses", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        var pseudoClasses = property!.GetValue(control);
        var add = typeof(IPseudoClasses).GetMethod("Add")!;
        add.Invoke(pseudoClasses, new object[] { pseudoClass });
    }
}
