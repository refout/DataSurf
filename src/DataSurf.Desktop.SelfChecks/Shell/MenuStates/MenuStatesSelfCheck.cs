using System.Globalization;
using System.Reflection;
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

namespace DataSurf.Desktop.SelfChecks.Shell.MenuStates;

/// <summary>
/// 菜单交互态取证自检：把主菜单 / 上下文菜单 / 工具条溢出菜单共用的 <see cref="MenuItem"/>
/// 按常态、悬停、按下、禁用、勾选五种状态分别离屏渲染成 PNG，回读项高、左右内边距与状态画刷。
/// 门控 DS_UI_MENU_STATES=1；PNG 落 artifacts/menu-states-27/（可用 DS_UI_MENU_STATES_DIR 覆盖）。
/// 像素 RGB 与色带项高由 tools/measure_menu_states.py 对落盘 PNG 实测，本自检只回读控件几何与画刷实例。
/// </summary>
internal static class MenuStatesSelfCheck
{
    private const int ShotWidth = 260;
    private const int ShotHeight = 28;

    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var dir = Environment.GetEnvironmentVariable("DS_UI_MENU_STATES_DIR") ?? "artifacts/menu-states-27";
        Directory.CreateDirectory(dir);

        var records = new List<StateRecord>();
        try
        {
            records.Add(RenderItem(dir, "menu-normal", "常态条目", item => { }));
            records.Add(RenderItem(dir, "menu-hover", "悬停条目", item => ForcePseudo(item, ":selected")));
            records.Add(RenderItem(dir, "menu-pressed", "按下条目", item =>
            {
                ForcePseudo(item, ":pressed");
                var root = LayoutRoot(item);
                if (root is not null)
                {
                    ForcePseudo(root, ":pointerover");
                }
            }));
            records.Add(RenderItem(dir, "menu-disabled", "禁用条目", item => item.IsEnabled = false));
            records.Add(RenderItem(dir, "menu-checked", "可勾选项", item =>
            {
                item.ToggleType = MenuItemToggleType.CheckBox;
                item.IsChecked = true;
            }));
        }
        finally
        {
            var detail = IO.Path.Combine(dir, "menu-states.detail.txt");
            await File.WriteAllLinesAsync(detail, records.Select(r => r.Line), System.Text.Encoding.UTF8);
            foreach (var record in records)
            {
                Console.WriteLine("MENU-STATE " + record.Line);
            }

            Console.WriteLine("MENU-STATES-DONE dir=" + dir);
            desktop.Shutdown(0);
        }
    }

    private static StateRecord RenderItem(string dir, string name, string header, Action<MenuItem> configure)
    {
        var item = new MenuItem { Header = header };
        var host = new Window { Content = item };
        host.Show();
        host.Measure(new Size(ShotWidth, ShotHeight));
        host.Arrange(new Rect(0, 0, ShotWidth, ShotHeight));
        Dispatcher.UIThread.RunJobs();

        configure(item);
        Dispatcher.UIThread.RunJobs();

        var root = LayoutRoot(item);
        var headerPresenter = HeaderPresenter(item);
        var toggle = item.GetVisualDescendants()
            .OfType<ContentControl>()
            .FirstOrDefault(control => control.Name == "PART_ToggleIconPresenter");
        var checkmark = toggle?.GetVisualDescendants().OfType<Shape>().FirstOrDefault();

        var png = IO.Path.Combine(dir, name + ".png");
        try
        {
            using var bitmap = new RenderTargetBitmap(new PixelSize(ShotWidth, ShotHeight), new Vector(96, 96));
            bitmap.Render(item);
            bitmap.Save(png, PngBitmapEncoderOptions.Default);
        }
        catch (Exception ex)
        {
            Console.WriteLine("MENU-SHOT_FAIL=" + name + " " + ex.GetType().Name + ":" + ex.Message);
        }

        var bgHex = BrushHex(root?.Background);
        var fgHex = BrushHex(headerPresenter?.Foreground);
        var checkmarkHex = BrushHex(checkmark?.Fill);
        var line = string.Format(
            CultureInfo.InvariantCulture,
            "state={0} png={1} bg={2} fg={3} checkmark={4} minHeight={5} padding={6} boundsHeight={7:F1}",
            name,
            IO.Path.GetFileName(png),
            bgHex,
            fgHex,
            checkmarkHex,
            item.MinHeight.ToString(CultureInfo.InvariantCulture),
            ThicknessText(item.Padding),
            item.Bounds.Height);
        return new StateRecord(line, png);
    }

    private static Border? LayoutRoot(MenuItem item) =>
        item.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Name == "PART_LayoutRoot");

    private static ContentPresenter? HeaderPresenter(MenuItem item) =>
        item.GetVisualDescendants().OfType<ContentPresenter>().FirstOrDefault(c => c.Name == "PART_HeaderPresenter");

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
