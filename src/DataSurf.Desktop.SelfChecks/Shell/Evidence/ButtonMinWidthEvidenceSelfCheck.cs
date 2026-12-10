using System.Globalization;
using System.Reflection;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using DataSurf.Desktop.Workspace.Switcher;
using IO = System.IO;

namespace DataSurf.Desktop.SelfChecks.Shell.Evidence;

/// <summary>
/// 按钮最小宽 72 接线复核与遗留色带取证自检（门控 <c>DS_UI_MINWIDTH=1</c>）。
/// 离屏 RenderTargetBitmap 不画按钮主体，本自检只把真实窗口开出来保活：样本控件挂在真实
/// <see cref="Window"/> 上，几何与画刷回读到 geometry.txt；OS 层截屏由
/// <c>tools/run-button-minwidth.ps1</c> 完成，像素带由 <c>tools/measure_button_minwidth.py</c>
/// 对截屏实测。本自检只回读控件几何与画刷实例，不把声明值当作像素结果。
/// 主题由 <c>DS_UI_MINWIDTH_THEME</c> 选择：dark 采文本按钮常态 / 按下 / 禁用三态，
/// light 采浮层阴影；两进程分开，避免切换主题污染深色采样。
/// </summary>
internal static class ButtonMinWidthEvidenceSelfCheck
{
    private const double HostWidth = 760;
    private const double HostHeight = 560;

    /// <summary>装配样本控件、开窗保活，并把几何回写到产物目录。</summary>
    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var light = string.Equals(
            Environment.GetEnvironmentVariable("DS_UI_MINWIDTH_THEME"),
            "light",
            StringComparison.OrdinalIgnoreCase);

        var dir = Environment.GetEnvironmentVariable("DS_UI_MINWIDTH_OUT");
        if (string.IsNullOrWhiteSpace(dir))
        {
            dir = IO.Path.Combine("artifacts", "button-28-minwidth");
        }

        Directory.CreateDirectory(dir);

        if (light)
        {
            await RunLightOverlayAsync(window, dir);
        }
        else
        {
            await RunDarkButtonsAsync(window, dir);
        }

        Console.WriteLine("MINWIDTH_EVIDENCE_READY dir=" + dir);

        // 不调用 desktop.Shutdown：启动脚本截屏后结束进程；DS_UI_HOLD 保活本窗口。
    }

    private static async Task RunDarkButtonsAsync(ShellWindow window, string dir)
    {
        window.ApplyDarkThemeForTest();

        // A. 常态文本按钮：短标签暴露最小宽地板是否落地。
        var textNormal = new Button
        {
            Content = "OK",
            HorizontalAlignment = HorizontalAlignment.Left,
        };

        // B. 按下文本按钮：强制 :pressed 伪类，采集按下底色。
        var textPressed = new Button
        {
            Content = "Apply",
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        ForcePseudo(textPressed, ":pressed");

        // C. 禁用文本按钮：采集禁用前景。
        var textDisabled = new Button
        {
            Content = "Disabled",
            IsEnabled = false,
            HorizontalAlignment = HorizontalAlignment.Left,
        };

        var panel = new StackPanel
        {
            Spacing = 28,
            Children = { textNormal, textPressed, textDisabled },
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

        var lines = new List<string>
        {
            "theme=dark",
            "host.x=" + F(host.Position.X),
            "host.y=" + F(host.Position.Y),
            "host.width=" + F(host.Bounds.Width),
            "host.height=" + F(host.Bounds.Height),
            string.Format(CultureInfo.InvariantCulture, "text-normal.bounds={0}", Bounds(host, textNormal)),
            "text-normal.instance.minWidth=" + F(textNormal.MinWidth),
            "text-normal.instance.minHeight=" + F(textNormal.MinHeight),
            "text-normal.instance.padding=" + ThicknessText(textNormal.Padding),
            "text-normal.instance.foreground=" + BrushHex(textNormal.Foreground),
            "text-normal.instance.background=" + BrushHex(textNormal.Background),
            string.Format(CultureInfo.InvariantCulture, "text-pressed.bounds={0}", Bounds(host, textPressed)),
            "text-pressed.instance.background=" + BrushHex(textPressed.Background),
            string.Format(CultureInfo.InvariantCulture, "text-disabled.bounds={0}", Bounds(host, textDisabled)),
            "text-disabled.instance.foreground=" + BrushHex(textDisabled.Foreground),
            "declared.minWidth=72",
            "declared.normal.bg=#232528",
            "declared.pressed.bg=#26303D",
            "declared.disabled.fg=#9A9EA6",
        };

        await WriteGeometryAsync(IO.Path.Combine(dir, "geometry.txt"), lines);
        foreach (var line in lines)
        {
            Console.WriteLine("MINWIDTH_EVIDENCE " + line);
        }
    }

    private static async Task RunLightOverlayAsync(ShellWindow window, string dir)
    {
        window.ApplyLightThemeForTest();

        // 浅色浮层：body SurfaceAlt #F6F7F9，圆角 4，阴影 OffsetY=4/Blur=12/A=90。
        var overlay = new SwitcherOverlay
        {
            IsVisible = true,
            Margin = new Thickness(24),
        };

        var panel = new StackPanel
        {
            Children = { overlay },
        };

        var host = new Window
        {
            Content = new Border { Padding = new Thickness(24), Child = panel },
            Width = HostWidth,
            Height = HostHeight,
            Background = Palette.Background,
            Topmost = true,
            Position = new PixelPoint(80, 360),
        };

        host.Show();
        host.Activate();
        await Task.Delay(350);
        Dispatcher.UIThread.RunJobs();

        var shadow = overlay.BoxShadow.Count > 0 ? overlay.BoxShadow[0] : default;

        var lines = new List<string>
        {
            "theme=light",
            "host.x=" + F(host.Position.X),
            "host.y=" + F(host.Position.Y),
            "host.width=" + F(host.Bounds.Width),
            "host.height=" + F(host.Bounds.Height),
            string.Format(CultureInfo.InvariantCulture, "overlay.bounds={0}", Bounds(host, overlay)),
            "overlay.body=" + BrushHex(overlay.Background),
            "overlay.radius=" + F(overlay.CornerRadius.TopLeft),
            "overlay.shadow.offsetX=" + F(shadow.OffsetX),
            "overlay.shadow.offsetY=" + F(shadow.OffsetY),
            "overlay.shadow.blur=" + F(shadow.Blur),
            "overlay.shadow.color=" + ColorText(shadow.Color),
            "declared.body=#F6F7F9",
            "declared.radius=4",
            "declared.offsetY=4",
            "declared.blur=12",
            "declared.alpha=90",
        };

        await WriteGeometryAsync(IO.Path.Combine(dir, "geometry-light.txt"), lines);
        foreach (var line in lines)
        {
            Console.WriteLine("MINWIDTH_EVIDENCE " + line);
        }
    }

    private static async Task WriteGeometryAsync(string path, IEnumerable<string> lines)
    {
        await File.WriteAllLinesAsync(path, lines, Encoding.UTF8);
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

    /// <summary>经反射把伪类写到控件的 PseudoClasses 集合，强制渲染按下视觉态（同自检钩子链路）。</summary>
    private static void ForcePseudo(Control control, string pseudoClass)
    {
        var property = typeof(StyledElement).GetProperty(
            "PseudoClasses", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        var pseudoClasses = property!.GetValue(control);
        var add = typeof(IPseudoClasses).GetMethod("Add")!;
        add.Invoke(pseudoClasses, new object[] { pseudoClass });
    }
}
