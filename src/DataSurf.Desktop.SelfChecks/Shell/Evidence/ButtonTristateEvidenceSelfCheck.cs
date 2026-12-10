using System.Globalization;
using System.Reflection;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using IO = System.IO;

namespace DataSurf.Desktop.SelfChecks.Shell.Evidence;

/// <summary>
/// 文本按钮三态（常态 / 悬停 / 按下 / 禁用）画刷接线复核取证自检（门控 <c>DS_UI_TRISTATE=1</c>）。
/// 样本控件挂在真实 <see cref="Window"/> 上：几何与画刷实例回读到 geometry.txt；OS 层
/// <c>CopyFromScreen</c> 截屏由 <c>tools/run-button-tristate.ps1</c> 完成，像素带由
/// <c>tools/measure_button_tristate.py</c> 对帧实测。会话屏幕 DC 不可用时，本自检用
/// RenderTargetBitmap 渲兜底帧（presenter 底色与字形前景可落盘，外延阴影取不到）。
/// 本自检只回读控件几何与画刷实例，不把声明值当作像素结果。
/// 本轮只采深色主题；浅色文本按钮三态留待后续批次重复采样。
/// </summary>
internal static class ButtonTristateEvidenceSelfCheck
{
    private const double HostWidth = 760;
    private const double HostHeight = 560;

    /// <summary>装配样本控件、开窗保活，并把几何回写到产物目录。</summary>
    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Console.OutputEncoding = Encoding.UTF8;
        window.ApplyDarkThemeForTest();

        var dir = Environment.GetEnvironmentVariable("DS_UI_TRISTATE_OUT");
        if (string.IsNullOrWhiteSpace(dir))
        {
            dir = IO.Path.Combine("artifacts", "button-tristate");
        }

        Directory.CreateDirectory(dir);

        // A. 常态文本按钮：回读常态前景与底色。
        var textNormal = new Button
        {
            Content = "OK",
            HorizontalAlignment = HorizontalAlignment.Left,
        };

        // B. 悬停文本按钮：强制 :pointerover 伪类，采集悬停底色。
        var textHover = new Button
        {
            Content = "Apply",
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        ForcePseudo(textHover, ":pointerover");

        // C. 按下文本按钮：经反射置 IsPressed 真（DirectProperty，私有 setter），
        // 由按钮自身同步 :pressed 伪类；不挂 :pointerover，避免悬停选择器竞争 presenter 底色。
        var textPressed = new Button
        {
            Content = "Apply",
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        SetPressed(textPressed);

        // D. 禁用文本按钮：采集禁用前景。
        var textDisabled = new Button
        {
            Content = "Disabled",
            IsEnabled = false,
            HorizontalAlignment = HorizontalAlignment.Left,
        };

        var panel = new StackPanel
        {
            Spacing = 28,
            Children = { textNormal, textHover, textPressed, textDisabled },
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
            "capture=offscreen-rtb",
            "host.x=" + F(host.Position.X),
            "host.y=" + F(host.Position.Y),
            "host.width=" + F(host.Bounds.Width),
            "host.height=" + F(host.Bounds.Height),
            string.Format(CultureInfo.InvariantCulture, "text-normal.bounds={0}", Bounds(host, textNormal)),
            string.Format(CultureInfo.InvariantCulture, "text-normal.rel={0}", RelBounds(host, textNormal)),
            "text-normal.instance.foreground=" + BrushHex(textNormal.Foreground),
            "text-normal.instance.background=" + BrushHex(textNormal.Background),
            string.Format(CultureInfo.InvariantCulture, "text-hover.bounds={0}", Bounds(host, textHover)),
            string.Format(CultureInfo.InvariantCulture, "text-hover.rel={0}", RelBounds(host, textHover)),
            "text-hover.instance.background=" + BrushHex(PresenterBackground(textHover)),
            string.Format(CultureInfo.InvariantCulture, "text-pressed.bounds={0}", Bounds(host, textPressed)),
            string.Format(CultureInfo.InvariantCulture, "text-pressed.rel={0}", RelBounds(host, textPressed)),
            "text-pressed.instance.background=" + BrushHex(PresenterBackground(textPressed)),
            string.Format(CultureInfo.InvariantCulture, "text-disabled.bounds={0}", Bounds(host, textDisabled)),
            string.Format(CultureInfo.InvariantCulture, "text-disabled.rel={0}", RelBounds(host, textDisabled)),
            "text-disabled.instance.foreground=" + BrushHex(textDisabled.Foreground),
            "text-disabled.presenter.foreground=" + BrushHex(PresenterForeground(textDisabled)),
            "text-disabled.textblock.foreground=" + BrushHex(DescendantTextBlock(textDisabled)?.Foreground),
            "text-disabled.button.opacity=" + F(textDisabled.Opacity),
            "text-disabled.presenter.opacity=" + F(Presenter(textDisabled)?.Opacity ?? double.NaN),
            "declared.hover.bg=#232528",
            "declared.pressed.bg=#26303D",
            "declared.disabled.fg=#9A9EA6",
        };

        await File.WriteAllLinesAsync(IO.Path.Combine(dir, "geometry.txt"), lines, Encoding.UTF8);
        foreach (var line in lines)
        {
            Console.WriteLine("TRISTATE_EVIDENCE " + line);
        }

        // 兜底帧：OS 层 CopyFromScreen 在显示会话 detached 时取不到屏幕 DC，这里先用
        // RenderTargetBitmap 把真实开窗渲成 PNG；启动脚本若 OS 截屏成功会覆盖本帧并把
        // geometry 标记改成 capture=screen。离屏帧取不到外延阴影，本轮只量按钮色带。
        await RenderWindowAsync(host, IO.Path.Combine(dir, "evidence-window.png"));

        Console.WriteLine("TRISTATE_EVIDENCE_READY dir=" + dir);

        // 不调用 desktop.Shutdown：启动脚本截屏后结束进程；DS_UI_HOLD 保活本窗口。
    }

    /// <summary>把宿主窗口渲成 PNG 兜底帧；渲染失败只记日志，不阻断几何回读。</summary>
    private static async Task RenderWindowAsync(Window host, string path)
    {
        try
        {
            await Task.Delay(120);
            Dispatcher.UIThread.RunJobs();
            var width = Math.Max(320, (int)Math.Round(host.Bounds.Width));
            var height = Math.Max(240, (int)Math.Round(host.Bounds.Height));
            using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
            bitmap.Render(host);
            bitmap.Save(path, PngBitmapEncoderOptions.Default);
            Console.WriteLine("TRISTATE_EVIDENCE_RTB path=" + path + " " + width + "x" + height);
        }
        catch (Exception ex)
        {
            Console.WriteLine("TRISTATE_EVIDENCE_RTB_FAIL=" + ex.GetType().Name + ":" + ex.Message);
        }
    }

    /// <summary>模板内 PART_ContentPresenter 底色；状态底色以 presenter 为可见落点。</summary>
    private static IBrush? PresenterBackground(Button button) =>
        Presenter(button)?.Background;

    private static ContentPresenter? Presenter(Button button) =>
        button.GetVisualDescendants()
            .OfType<ContentPresenter>()
            .FirstOrDefault(presenter => presenter.Name == "PART_ContentPresenter");

    /// <summary>模板内 PART_ContentPresenter 前景；禁用字形由 presenter/TextBlock 前景决定。</summary>
    private static IBrush? PresenterForeground(Button button) => Presenter(button)?.Foreground;

    /// <summary>按钮内容里的 TextBlock（文本按钮直挂字符串时由模板生成）。</summary>
    private static TextBlock? DescendantTextBlock(Button button) =>
        button.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault();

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

    /// <summary>控件相对宿主窗口的原点与宽高，写成 x,y,w,h；离屏 RTB 帧按此定位。</summary>
    private static string RelBounds(Window host, Control? control)
    {
        if (control is null)
        {
            return "n/a";
        }

        var origin = control.TranslatePoint(new Point(0, 0), host) ?? default;
        return F(origin.X) + "," + F(origin.Y) + "," + F(control.Bounds.Width) + "," + F(control.Bounds.Height);
    }

    private static string F(double value) => value.ToString("F1", CultureInfo.InvariantCulture);

    private static string BrushHex(IBrush? brush) =>
        brush is SolidColorBrush solid ? ColorText(solid.Color) : "none";

    private static string ColorText(Color color) =>
        "#" + color.R.ToString("X2", CultureInfo.InvariantCulture) +
        color.G.ToString("X2", CultureInfo.InvariantCulture) +
        color.B.ToString("X2", CultureInfo.InvariantCulture) +
        " A=" + color.A.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// 经反射调用 <see cref="Button.IsPressed"/> 私有 setter 置真，由按钮自身同步 :pressed 伪类；
    /// 取不到 setter 时回退到直接写 PseudoClasses。
    /// </summary>
    private static void SetPressed(Button button)
    {
        var property = typeof(Button).GetProperty(
            "IsPressed", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var setter = property?.SetMethod;
        if (setter is not null)
        {
            setter.Invoke(button, new object[] { true });
        }
        else
        {
            ForcePseudo(button, ":pressed");
        }
    }

    /// <summary>经反射把伪类写到控件的 PseudoClasses 集合，强制渲染悬停/按下视觉态（同自检钩子链路）。</summary>
    private static void ForcePseudo(Control control, string pseudoClass)
    {
        var property = typeof(StyledElement).GetProperty(
            "PseudoClasses", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        var pseudoClasses = property!.GetValue(control);
        var add = typeof(IPseudoClasses).GetMethod("Add")!;
        add.Invoke(pseudoClasses, new object[] { pseudoClass });
    }
}
