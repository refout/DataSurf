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
using DataSurf.Desktop.Workspace.Switcher;
using IO = System.IO;

namespace DataSurf.Desktop.SelfChecks.Shell.Evidence;

/// <summary>
/// 浅色主题视觉批次取证自检（门控 <c>DS_UI_LIGHT_BATCH=1</c>）：在浅色 Palette 下一次性
/// 采集按钮三态（常态 / 悬停 / 按下 / 禁用）、浮层容器（body / 边框 / 圆角 / 投影）、
/// 结构树三态（焦点选中 / 失焦选中 / 悬停）三组样本，回读实例画刷与几何到 geometry.txt。
/// 会话屏幕 DC 不可用时用 RenderTargetBitmap 渲兜底帧（控件本体可落盘，外延阴影取不到）；
/// OS 层 <c>CopyFromScreen</c> 截屏由 <c>tools/run-light-batch.ps1</c> 完成，像素带由
/// <c>tools/measure_light_batch.py</c> 对帧实测。本自检只回读控件几何与画刷实例，
/// 不把声明值当作像素结果。
/// </summary>
internal static class LightThemeEvidenceSelfCheck
{
    private const double HostWidth = 760;
    private const double HostHeight = 720;

    /// <summary>装配样本控件、开窗保活，并把几何回写到产物目录。</summary>
    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Console.OutputEncoding = Encoding.UTF8;
        window.ApplyLightThemeForTest();

        var dir = Environment.GetEnvironmentVariable("DS_UI_LIGHT_BATCH_OUT");
        if (string.IsNullOrWhiteSpace(dir))
        {
            dir = IO.Path.Combine("artifacts", "light-theme-batch");
        }

        Directory.CreateDirectory(dir);

        // A. 按钮三态样本：常态 / 悬停 / 按下 / 禁用。
        var btnNormal = new Button { Content = "OK", HorizontalAlignment = HorizontalAlignment.Left };
        var btnHover = new Button { Content = "Apply", HorizontalAlignment = HorizontalAlignment.Left };
        ForcePseudo(btnHover, ":pointerover");
        var btnPressed = new Button { Content = "Apply", HorizontalAlignment = HorizontalAlignment.Left };
        SetPressed(btnPressed);
        var btnDisabled = new Button { Content = "Disabled", IsEnabled = false, HorizontalAlignment = HorizontalAlignment.Left };

        var buttonPanel = new StackPanel
        {
            Spacing = 16,
            Children = { btnNormal, btnHover, btnPressed, btnDisabled },
        };

        // B. 浮层容器样本：body SurfaceAlt、边框 Border 1px、圆角 4、固定黑 A=90 投影。
        var overlay = new SwitcherOverlay { IsVisible = true, Margin = new Thickness(24) };

        // C. 结构树三态样本：三行，经自检钩子驱动焦点选中 / 失焦选中 / 悬停。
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

        var host = new Window
        {
            Content = new Border
            {
                Padding = new Thickness(24),
                Child = new StackPanel
                {
                    Spacing = 24,
                    Children = { buttonPanel, overlay, tree.View },
                },
            },
            Width = HostWidth,
            Height = HostHeight,
            Background = Palette.Background,
            Topmost = true,
            Position = new PixelPoint(80, 80),
        };

        host.Show();
        host.Activate();
        // 显式 Measure/Arrange 把宿主定型到目标尺寸；否则首次渲染仍按 Measure 期望尺寸落位。
        host.Measure(new Size(HostWidth, HostHeight));
        host.Arrange(new Rect(0, 0, HostWidth, HostHeight));
        await Task.Delay(350);
        Dispatcher.UIThread.RunJobs();

        // 树态 A：选中且树持有焦点。
        tree.SetSelectedForTest(row1);
        tree.RowStateSetFocusedForTest(true);
        Dispatcher.UIThread.RunJobs();
        var focusedBrush = BrushHex(tree.RowStateBrushForTest(row1));
        await RenderWindowAsync(host, IO.Path.Combine(dir, "tree-focused.png"));

        // 树态 B：选中但焦点在别处（失焦选中）。
        tree.RowStateSetFocusedForTest(false);
        Dispatcher.UIThread.RunJobs();
        var unfocusedBrush = BrushHex(tree.RowStateBrushForTest(row1));
        await RenderWindowAsync(host, IO.Path.Combine(dir, "tree-unfocused.png"));

        // 树态 C：未选中，悬停第三行。
        tree.SetSelectedForTest(null);
        tree.RowStateSetHoverForTest(row3);
        Dispatcher.UIThread.RunJobs();
        var hoverBrush = BrushHex(tree.RowStateBrushForTest(row3));
        await RenderWindowAsync(host, IO.Path.Combine(dir, "tree-hover.png"));

        var shadow = overlay.BoxShadow.Count > 0 ? overlay.BoxShadow[0] : default;

        var lines = new List<string>
        {
            "theme=light",
            "capture=offscreen-rtb",
            "host.x=" + F(host.Position.X),
            "host.y=" + F(host.Position.Y),
            "host.width=" + F(host.Bounds.Width),
            "host.height=" + F(host.Bounds.Height),

            // 按钮三态实例回读。
            string.Format(CultureInfo.InvariantCulture, "btn-normal.bounds={0}", Bounds(host, btnNormal)),
            string.Format(CultureInfo.InvariantCulture, "btn-normal.rel={0}", RelBounds(host, btnNormal)),
            "btn-normal.instance.foreground=" + BrushHex(btnNormal.Foreground),
            "btn-normal.instance.background=" + BrushHex(btnNormal.Background),
            string.Format(CultureInfo.InvariantCulture, "btn-hover.bounds={0}", Bounds(host, btnHover)),
            string.Format(CultureInfo.InvariantCulture, "btn-hover.rel={0}", RelBounds(host, btnHover)),
            "btn-hover.instance.background=" + BrushHex(PresenterBackground(btnHover)),
            "btn-hover.instance.foreground=" + BrushHex(btnHover.Foreground),
            string.Format(CultureInfo.InvariantCulture, "btn-pressed.bounds={0}", Bounds(host, btnPressed)),
            string.Format(CultureInfo.InvariantCulture, "btn-pressed.rel={0}", RelBounds(host, btnPressed)),
            "btn-pressed.instance.background=" + BrushHex(PresenterBackground(btnPressed)),
            "btn-pressed.instance.foreground=" + BrushHex(btnPressed.Foreground),
            string.Format(CultureInfo.InvariantCulture, "btn-disabled.bounds={0}", Bounds(host, btnDisabled)),
            string.Format(CultureInfo.InvariantCulture, "btn-disabled.rel={0}", RelBounds(host, btnDisabled)),
            "btn-disabled.instance.foreground=" + BrushHex(btnDisabled.Foreground),
            "btn-disabled.presenter.foreground=" + BrushHex(PresenterForeground(btnDisabled)),
            "btn-disabled.textblock.foreground=" + BrushHex(DescendantTextBlock(btnDisabled)?.Foreground),

            // 浮层实例回读。
            string.Format(CultureInfo.InvariantCulture, "overlay.bounds={0}", Bounds(host, overlay)),
            string.Format(CultureInfo.InvariantCulture, "overlay.rel={0}", RelBounds(host, overlay)),
            "overlay.body=" + BrushHex(overlay.Background),
            "overlay.border=" + BrushHex(overlay.BorderBrush),
            "overlay.borderThickness=" + ThicknessText(overlay.BorderThickness),
            "overlay.radius=" + F(overlay.CornerRadius.TopLeft),
            "overlay.shadow.offsetX=" + F(shadow.OffsetX),
            "overlay.shadow.offsetY=" + F(shadow.OffsetY),
            "overlay.shadow.blur=" + F(shadow.Blur),
            "overlay.shadow.color=" + ColorText(shadow.Color),

            // 树三态实例回读（focused / unfocused 落在 row1，hover 落在 row3）。
            string.Format(CultureInfo.InvariantCulture, "tree.row1.bounds={0}", Bounds(host, row1.RowContainer)),
            string.Format(CultureInfo.InvariantCulture, "tree.row1.rel={0}", RelBounds(host, row1.RowContainer)),
            string.Format(CultureInfo.InvariantCulture, "tree.row3.bounds={0}", Bounds(host, row3.RowContainer)),
            string.Format(CultureInfo.InvariantCulture, "tree.row3.rel={0}", RelBounds(host, row3.RowContainer)),
            "tree.focused.brush=" + focusedBrush,
            "tree.unfocused.brush=" + unfocusedBrush,
            "tree.hover.brush=" + hoverBrush,

            // 浅色声明口径（来自 Palette.cs Light Scheme 与 Tokens.cs）。
            "declared.btn.normal.fg=#2B2F36",
            "declared.btn.hover.bg=#F2F6FC",
            "declared.btn.hover.fg=#16191D",
            "declared.btn.pressed.bg=#EAF3FF",
            "declared.btn.pressed.fg=#16191D",
            "declared.btn.disabled.fg=#5F6672",
            "declared.overlay.body=#F6F7F9",
            "declared.overlay.border=#DDE1E6",
            "declared.overlay.radius=4",
            "declared.overlay.offsetY=4",
            "declared.overlay.blur=12",
            "declared.overlay.alpha=90",
            "declared.tree.focused=#A6D2FF",
            "declared.tree.unfocused=#EAF3FF",
            "declared.tree.hover=#F2F6FC",
        };

        await File.WriteAllLinesAsync(IO.Path.Combine(dir, "geometry.txt"), lines, Encoding.UTF8);
        foreach (var line in lines)
        {
            Console.WriteLine("LIGHT_BATCH_EVIDENCE " + line);
        }

        // 兜底帧：OS 层 CopyFromScreen 在显示会话 detached 时取不到屏幕 DC，这里先用
        // RenderTargetBitmap 把真实开窗渲成 PNG；启动脚本若 OS 截屏成功会覆盖本帧并把
        // geometry 标记改成 capture=screen。离屏帧取不到外延阴影，本轮只量控件色带。
        await RenderWindowAsync(host, IO.Path.Combine(dir, "evidence-window.png"));

        Console.WriteLine("LIGHT_BATCH_EVIDENCE_READY dir=" + dir);

        // 不调用 desktop.Shutdown：启动脚本截屏后结束进程；DS_UI_HOLD 保活本窗口。
    }

    /// <summary>把宿主窗口渲成 PNG 兜底帧；渲染失败只记日志，不阻断几何回读。</summary>
    private static async Task RenderWindowAsync(Window host, string path)
    {
        try
        {
            await Task.Delay(120);
            Dispatcher.UIThread.RunJobs();
            // 位图固定按宿主定型尺寸取整窗；分态帧若读尚未定型的 Bounds 会退回内容尺寸。
            var width = Math.Max(320, (int)HostWidth);
            var height = Math.Max(240, (int)HostHeight);
            using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
            bitmap.Render(host);
            bitmap.Save(path, PngBitmapEncoderOptions.Default);
            Console.WriteLine("LIGHT_BATCH_EVIDENCE_RTB path=" + path + " " + width + "x" + height);
        }
        catch (Exception ex)
        {
            Console.WriteLine("LIGHT_BATCH_EVIDENCE_RTB_FAIL=" + ex.GetType().Name + ":" + ex.Message);
        }
    }

    /// <summary>模板内 PART_ContentPresenter 底色；状态底色以 presenter 为可见落点。</summary>
    private static IBrush? PresenterBackground(Button button) => Presenter(button)?.Background;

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

    private static string ThicknessText(Thickness thickness) =>
        F(thickness.Left) + "," + F(thickness.Top) + "," + F(thickness.Right) + "," + F(thickness.Bottom);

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
