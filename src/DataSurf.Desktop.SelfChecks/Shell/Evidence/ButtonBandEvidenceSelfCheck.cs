using System.Globalization;
using System.Reflection;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Desktop.Workspace.Switcher;
using FluentIcons.Avalonia.Fluent;
using IO = System.IO;

namespace DataSurf.Desktop.SelfChecks.Shell.Evidence;

/// <summary>
/// 按钮 / 纯图标按钮 / 浮层阴影像素带取证自检（门控 <c>DS_UI_BUTTON_BAND=1</c>）。
/// 离屏 RenderTargetBitmap 不画按钮主体、外延阴影被 Bounds 裁剪，本自检只负责把真实
/// 窗口开出来并保活：样本控件挂在一个真实 <see cref="Window"/> 上，几何回读到
/// <c>geometry.txt</c>；OS 层截屏由 <c>tools/run-evidence-bands.ps1</c> 完成，
/// 像素带由 <c>tools/measure_evidence_bands.py</c> 对截屏实测。本自检只回读控件几何与
/// 画刷实例，不把声明尺寸当作像素结果。
/// </summary>
internal static class ButtonBandEvidenceSelfCheck
{
    private const double HostWidth = 760;
    private const double HostHeight = 600;

    /// <summary>装配样本控件、开窗保活，并把几何回写到产物目录。</summary>
    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Console.OutputEncoding = Encoding.UTF8;
        window.ApplyDarkThemeForTest();
        var dir = Environment.GetEnvironmentVariable("DS_UI_BUTTON_BAND_OUT");
        if (string.IsNullOrWhiteSpace(dir))
        {
            dir = IO.Path.Combine("artifacts", "evidence-buttons");
        }

        Directory.CreateDirectory(dir);

        // A. 标准文本按钮：样式链给 MinHeight=28、Padding=12,0；短标签暴露主题实际最小宽。
        var textButton = new Button
        {
            Content = "OK",
            HorizontalAlignment = HorizontalAlignment.Left,
        };

        // B. 纯图标按钮：常态样本取字形 16×16；悬停样本强制 RowHover 底色，露出 28×28 外框。
        var iconNormal = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("search", Tokens.Icon, Palette.Muted),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        var iconHover = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("search", Tokens.Icon, Palette.Muted),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        ForcePseudo(iconHover, ":pointerover");

        // C. 切换器浮层：body SurfaceAlt #1E1F23，圆角 4，阴影 OffsetY=4/Blur=12/A=90。
        var overlay = new SwitcherOverlay
        {
            IsVisible = true,
            Margin = new Thickness(24),
        };

        var iconRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 24,
            Children = { iconNormal, iconHover },
        };
        var panel = new StackPanel
        {
            Spacing = 28,
            Children = { textButton, iconRow, overlay },
        };

        var host = new Window
        {
            Content = new Border { Padding = new Thickness(24), Child = panel },
            Width = HostWidth,
            Height = HostHeight,
            Background = Palette.Background,
            Topmost = true,
            Position = new PixelPoint(80, 80),
        };

        host.Show();
        host.Activate();
        await Task.Delay(350);
        Dispatcher.UIThread.RunJobs();

        var iconNormalGlyph = iconNormal.GetVisualDescendants().OfType<FluentIcon>().FirstOrDefault();
        var shadow = overlay.BoxShadow.Count > 0 ? overlay.BoxShadow[0] : default;

        var lines = new List<string>
        {
            "host.x=" + F(host.Position.X),
            "host.y=" + F(host.Position.Y),
            "host.width=" + F(host.Bounds.Width),
            "host.height=" + F(host.Bounds.Height),
            string.Format(CultureInfo.InvariantCulture, "text.bounds={0}", Bounds(host, textButton)),
            "text.instance.minHeight=" + F(textButton.MinHeight),
            "text.instance.minWidth=" + F(textButton.MinWidth),
            "text.instance.padding=" + ThicknessText(textButton.Padding),
            "text.declared.height=28",
            "text.declared.minWidth=72",
            "text.declared.paddingHorizontal=12",
            string.Format(CultureInfo.InvariantCulture, "icon-normal.bounds={0}", Bounds(host, iconNormal)),
            string.Format(CultureInfo.InvariantCulture, "icon-normal.glyph.bounds={0}", Bounds(host, iconNormalGlyph)),
            string.Format(CultureInfo.InvariantCulture, "icon-hover.bounds={0}", Bounds(host, iconHover)),
            "icon.declared.square=28",
            "icon.declared.glyph=16",
            string.Format(CultureInfo.InvariantCulture, "overlay.bounds={0}", Bounds(host, overlay)),
            "overlay.body=" + BrushHex(overlay.Background),
            "overlay.radius=" + F(overlay.CornerRadius.TopLeft),
            "overlay.shadow.offsetX=" + F(shadow.OffsetX),
            "overlay.shadow.offsetY=" + F(shadow.OffsetY),
            "overlay.shadow.blur=" + F(shadow.Blur),
            "overlay.shadow.color=" + ColorText(shadow.Color),
            "overlay.declared.body=#1E1F23",
            "overlay.declared.radius=4",
            "overlay.declared.offsetY=4",
            "overlay.declared.blur=12",
            "overlay.declared.alpha=90",
        };

        var geometryPath = IO.Path.Combine(dir, "geometry.txt");
        await File.WriteAllLinesAsync(geometryPath, lines, Encoding.UTF8);
        foreach (var line in lines)
        {
            Console.WriteLine("BAND_EVIDENCE " + line);
        }

        Console.WriteLine("BAND_EVIDENCE_READY dir=" + dir);

        // 不调用 desktop.Shutdown：启动脚本截屏后结束进程；DS_UI_HOLD 保活本窗口。
    }

    /// <summary>控件屏幕坐标原点与宽高，写成 x,y,w,h；截屏按外层窗口原点换算像素。</summary>
    private static string Bounds(Window host, Control? control)
    {
        if (control is null)
        {
            return "n/a";
        }

        var origin = control.PointToScreen(new Point(0, 0));
        return F(origin.X) + "," + F(origin.Y) + "," + F(control.Bounds.Width) + "," + F(control.Bounds.Height);
    }

    private static string F(double value) => value.ToString("F1", CultureInfo.InvariantCulture);

    private static string ThicknessText(Thickness thickness) =>
        F(thickness.Left) + "," + F(thickness.Top) + "," + F(thickness.Right) + "," + F(thickness.Bottom);

    private static string BrushHex(IBrush? brush) =>
        brush is SolidColorBrush solid ? ColorText(solid.Color) : "none";

    private static string ColorText(Color color) =>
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
