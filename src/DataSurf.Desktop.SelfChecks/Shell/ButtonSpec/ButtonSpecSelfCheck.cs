using System.Globalization;
using System.Reflection;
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

namespace DataSurf.Desktop.SelfChecks.Shell.ButtonSpec;

/// <summary>
/// 按钮规格取证自检：把标准文本按钮、纯图标按钮、工具条按钮按常态 / 悬停 / 按下 / 禁用态
/// 分别离屏渲染成 PNG，回读实测高宽、最小高宽、内边距与状态画刷。
/// 门控 DS_UI_BUTTON_SPEC=1；PNG 落 artifacts/button-spec-29/（可用 DS_UI_BUTTON_SPEC_DIR 覆盖）。
/// 像素 RGB 与色带尺寸由 tools/measure_button_spec.py 对落盘 PNG 实测，本自检只回读控件几何与画刷实例。
/// </summary>
internal static class ButtonSpecSelfCheck
{
    private const int TextShotWidth = 220;
    private const int TextShotHeight = 44;
    private const int IconShotSize = 44;
    private const int ToolbarShotHeight = 32;

    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var dir = Environment.GetEnvironmentVariable("DS_UI_BUTTON_SPEC_DIR") ?? "artifacts/button-spec-29";
        Directory.CreateDirectory(dir);

        var records = new List<StateRecord>();
        try
        {
            // 真实主窗整窗截图：工具条图标按钮在已初始化的主题根里渲染，作为离屏退化样本的对照。
            await Task.Delay(150);
            var mainShot = IO.Path.Combine(dir, "main-shell.png");
            SaveHostPng(window, mainShot, (int)Math.Max(320, window.Bounds.Width), (int)Math.Max(240, window.Bounds.Height));

            // 标准文本按钮：常态 / 悬停 / 按下 / 禁用。
            records.Add(RenderTextButton(dir, "text-normal", "Apply", button => { }));
            records.Add(RenderTextButton(dir, "text-hover", "Apply", button => ForcePseudo(button, ":pointerover")));
            records.Add(RenderTextButton(dir, "text-pressed", "Apply", button =>
            {
                ForcePseudo(button, ":pressed");
                ForcePseudo(button, ":pointerover");
            }));
            records.Add(RenderTextButton(dir, "text-disabled", "Apply", button => button.IsEnabled = false));

            // 纯图标按钮：常态 / 悬停 / 按下 / 禁用。
            records.Add(RenderIconButton(dir, "icon-normal", button => { }));
            records.Add(RenderIconButton(dir, "icon-hover", button => ForcePseudo(button, ":pointerover")));
            records.Add(RenderIconButton(dir, "icon-pressed", button =>
            {
                ForcePseudo(button, ":pressed");
                ForcePseudo(button, ":pointerover");
            }));
            records.Add(RenderIconButton(dir, "icon-disabled", button => button.IsEnabled = false));

            // 工具条按钮：嵌在 32px 工具条行内，常态 / 悬停。
            records.Add(RenderToolbarButton(dir, "toolbar-normal", button => { }));
            records.Add(RenderToolbarButton(dir, "toolbar-hover", button => ForcePseudo(button, ":pointerover")));
        }
        finally
        {
            var detail = IO.Path.Combine(dir, "button-spec.detail.txt");
            await File.WriteAllLinesAsync(detail, records.Select(r => r.Line), System.Text.Encoding.UTF8);
            foreach (var record in records)
            {
                Console.WriteLine("BUTTON-SPEC " + record.Line);
            }

            Console.WriteLine("BUTTON-SPEC-DONE dir=" + dir);
            desktop.Shutdown(0);
        }
    }

    private static StateRecord RenderTextButton(string dir, string name, string content, Action<Button> configure)
    {
        var button = new Button { Content = content, VerticalAlignment = VerticalAlignment.Center };
        var host = new Window { Content = button };
        host.Show();
        host.Measure(new Size(TextShotWidth, TextShotHeight));
        host.Arrange(new Rect(0, 0, TextShotWidth, TextShotHeight));
        Dispatcher.UIThread.RunJobs();

        configure(button);
        Dispatcher.UIThread.RunJobs();

        var png = IO.Path.Combine(dir, name + ".png");
        SaveHostPng(host, png, TextShotWidth, TextShotHeight);
        return Record(name, button, png);
    }

    private static StateRecord RenderIconButton(string dir, string name, Action<Button> configure)
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("check", Tokens.Icon, Palette.Text),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        var host = new Window { Content = button };
        host.Show();
        host.Measure(new Size(IconShotSize, IconShotSize));
        host.Arrange(new Rect(0, 0, IconShotSize, IconShotSize));
        Dispatcher.UIThread.RunJobs();

        configure(button);
        Dispatcher.UIThread.RunJobs();

        var png = IO.Path.Combine(dir, name + ".png");
        SaveHostPng(host, png, IconShotSize, IconShotSize);
        return Record(name, button, png);
    }

    private static StateRecord RenderToolbarButton(string dir, string name, Action<Button> configure)
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("flash", Tokens.Icon, Palette.Muted),
        };
        var bar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Height = Tokens.ToolbarRowHeight,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { button },
        };
        var host = new Window { Content = bar };
        host.Show();
        host.Measure(new Size(TextShotWidth, ToolbarShotHeight));
        host.Arrange(new Rect(0, 0, TextShotWidth, ToolbarShotHeight));
        Dispatcher.UIThread.RunJobs();

        configure(button);
        Dispatcher.UIThread.RunJobs();

        var png = IO.Path.Combine(dir, name + ".png");
        SaveHostPng(host, png, TextShotWidth, ToolbarShotHeight);
        return Record(name, button, png);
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
            Console.WriteLine("BUTTON-SHOT_FAIL=" + IO.Path.GetFileName(png) + " " + ex.GetType().Name + ":" + ex.Message);
        }
    }

    private static StateRecord Record(string name, Button button, string png)
    {
        var presenter = button.GetVisualDescendants()
            .OfType<ContentPresenter>()
            .FirstOrDefault(presenter => presenter.Name == "PART_ContentPresenter");
        var bgHex = BrushHex(presenter?.Background ?? button.Background);
        var fgHex = BrushHex(button.Foreground);
        var line = string.Format(
            CultureInfo.InvariantCulture,
            "state={0} png={1} bg={2} fg={3} minHeight={4} minWidth={5} padding={6} bounds={7:F1}x{8:F1}",
            name,
            IO.Path.GetFileName(png),
            bgHex,
            fgHex,
            button.MinHeight.ToString(CultureInfo.InvariantCulture),
            button.MinWidth.ToString(CultureInfo.InvariantCulture),
            ThicknessText(button.Padding),
            button.Bounds.Width,
            button.Bounds.Height);
        return new StateRecord(line, png);
    }

    private static string BrushHex(IBrush? brush)
    {
        if (brush is null)
        {
            return "none";
        }

        if (brush is SolidColorBrush solid)
        {
            var c = solid.Color;
            return "#" + c.R.ToString("X2", CultureInfo.InvariantCulture) +
                c.G.ToString("X2", CultureInfo.InvariantCulture) +
                c.B.ToString("X2", CultureInfo.InvariantCulture) +
                " A=" + c.A.ToString(CultureInfo.InvariantCulture);
        }

        return brush.GetType().Name;
    }

    private static string ThicknessText(Thickness thickness) =>
        thickness.Left.ToString(CultureInfo.InvariantCulture) + "," +
        thickness.Top.ToString(CultureInfo.InvariantCulture) + "," +
        thickness.Right.ToString(CultureInfo.InvariantCulture) + "," +
        thickness.Bottom.ToString(CultureInfo.InvariantCulture);

    /// <summary>经反射把伪类写到控件的 PseudoClasses 集合，强制渲染悬停/按下视觉态（同自检钩子链路）。</summary>
    private static void ForcePseudo(Control control, string pseudoClass)
    {
        var property = typeof(StyledElement).GetProperty(
            "PseudoClasses", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        var pseudoClasses = property!.GetValue(control);
        var add = typeof(IPseudoClasses).GetMethod("Add")!;
        add.Invoke(pseudoClasses, new object[] { pseudoClass });
    }

    private sealed record StateRecord(string Line, string Png);
}
