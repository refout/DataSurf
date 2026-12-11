using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using IO = System.IO;

namespace DataSurf.Desktop.SelfChecks.Shell.MenuCheckInk;

/// <summary>
/// U2 菜单勾选态墨框取证自检（门控 <c>DS_UI_MENU_CHECK=1</c>）。
/// 把可勾选 <see cref="MenuItem"/> 在离屏窗口里按勾选 / 未勾选两态渲染成 RenderTargetBitmap 帧，
/// 回读切换栏、对勾 Shape、标题呈现器的 DIP 几何与画刷实例到 <c>geometry.txt</c>；
/// 对勾墨框外接矩形、切换栏宽与基线关系由 <c>tools/measure_menu_check_ink.py</c> 对落盘 PNG 实测。
/// 弹出层容器（背景 / 边框 / 圆角 / 阴影 / 左右留白）属独立 Popup 顶层，未挂入宿主视觉树，
/// 离屏 RTB 不画弹出体，本自检不采；该项卡点见 <c>docs/menu-check-ink.md</c>。
/// 本自检只回读几何与画刷实例，不把声明值当作像素结果；本轮只采深色主题。
/// </summary>
internal static class MenuCheckInkSelfCheck
{
    private const int ShotWidth = 260;
    private const int ShotHeight = 28;

    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var dir = Environment.GetEnvironmentVariable("DS_UI_MENU_CHECK_OUT");
        if (string.IsNullOrWhiteSpace(dir))
        {
            dir = IO.Path.Combine("artifacts", "menu-check-ink");
        }

        Directory.CreateDirectory(dir);

        var records = new List<string>();
        records.Add(RenderState(dir, "checked", isChecked: true));
        records.Add(RenderState(dir, "unchecked", isChecked: false));

        var lines = new List<string>
        {
            "theme=dark",
            "capture=offscreen-rtb",
            "scale=1.0",
            "declared.item.height=24",
            "declared.item.padding=8,0,8,0",
            "declared.item.fontSize=12",
            "declared.item.foreground=#C5C8CE",
        };
        lines.AddRange(records);

        var geometry = IO.Path.Combine(dir, "geometry.txt");
        await File.WriteAllLinesAsync(geometry, lines, Encoding.UTF8);

        foreach (var line in records)
        {
            Console.WriteLine("MENU_CHECK_INK " + line);
        }

        Console.WriteLine("MENU_CHECK_INK_READY dir=" + dir);
        desktop.Shutdown(0);
    }

    private static string RenderState(string dir, string state, bool isChecked)
    {
        var item = new MenuItem { Header = "Open" };
        var host = new Window { Content = item };
        host.Show();
        host.Measure(new Size(ShotWidth, ShotHeight));
        host.Arrange(new Rect(0, 0, ShotWidth, ShotHeight));

        item.ToggleType = MenuItemToggleType.CheckBox;
        item.IsChecked = isChecked;
        Dispatcher.UIThread.RunJobs();

        var toggle = item.GetVisualDescendants()
            .OfType<ContentControl>()
            .FirstOrDefault(control => control.Name == "PART_ToggleIconPresenter");
        var checkmark = toggle?.GetVisualDescendants().OfType<Shape>().FirstOrDefault();
        var header = item.GetVisualDescendants()
            .OfType<ContentPresenter>()
            .FirstOrDefault(control => control.Name == "PART_HeaderPresenter");

        var png = IO.Path.Combine(dir, state + "-item.png");
        try
        {
            using var bitmap = new RenderTargetBitmap(new PixelSize(ShotWidth, ShotHeight), new Vector(96, 96));
            bitmap.Render(item);
            bitmap.Save(png, PngBitmapEncoderOptions.Default);
        }
        catch (Exception ex)
        {
            Console.WriteLine("MENU_CHECK_INK_SHOT_FAIL=" + state + " " + ex.GetType().Name + ":" + ex.Message);
        }

        return string.Format(
            CultureInfo.InvariantCulture,
            "{0}.png={1} item.bounds={2} toggle.bounds={3} checkmark.bounds={4} header.bounds={5} checkmark.fill={6} item.foreground={7}",
            state,
            IO.Path.GetFileName(png),
            BoundsText(item),
            BoundsText(toggle),
            BoundsText(checkmark),
            BoundsText(header),
            BrushHex(checkmark?.Fill),
            BrushHex(item.Foreground));
    }

    private static string BoundsText(Control? control)
    {
        if (control is null)
        {
            return "n/a";
        }

        var b = control.Bounds;
        return F(b.X) + "," + F(b.Y) + "," + F(b.Width) + "," + F(b.Height);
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

    private static string F(double value) => value.ToString("F1", CultureInfo.InvariantCulture);
}
