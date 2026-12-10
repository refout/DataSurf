using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using IO = System.IO;

namespace DataSurf.Desktop.SelfChecks.Shell.MenuSubmenu;

/// <summary>
/// 菜单子菜单几何 / 勾选态 / 浮层容器取证自检（门控 <c>DS_UI_MENU_SUBMENU=1</c>）。
/// 复用产品装配出的主菜单：展开顶层分组与二级子菜单，回读条目几何、画刷实例、勾选标记与
/// 浮层容器底色 / 圆角 / 投影到 <c>geometry.txt</c>。OS 层截屏由
/// <c>tools/run-menu-submenu.ps1</c> 完成，像素带由 <c>tools/measure_menu_submenu.py</c> 对帧实测。
/// 会话屏幕 DC 不可用时，本自检用 RenderTargetBitmap 渲兜底帧；离屏帧取不到弹出层外延阴影。
/// 本自检只回读控件几何与画刷实例，不把声明值当作像素结果；本轮只采深色主题。
/// 弹出层条目若尚未挂入视觉树，坐标记 n/a，不阻断其余分区回读与 geometry 落盘。
/// </summary>
internal static class MenuSubmenuEvidenceSelfCheck
{
    /// <summary>装配样本菜单、开窗保活，并把几何回写到产物目录。</summary>
    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Console.OutputEncoding = Encoding.UTF8;
        window.ApplyDarkThemeForTest();

        var dir = Environment.GetEnvironmentVariable("DS_UI_MENU_SUBMENU_OUT");
        if (string.IsNullOrWhiteSpace(dir))
        {
            dir = IO.Path.Combine("artifacts", "menu-submenu");
        }

        Directory.CreateDirectory(dir);

        var lines = new List<string>
        {
            "theme=dark",
            "capture=offscreen-rtb",
            "host.x=" + F(window.Position.X),
            "host.y=" + F(window.Position.Y),
            "host.width=" + F(window.Bounds.Width),
            "host.height=" + F(window.Bounds.Height),
        };

        try
        {
            window.ShowMainMenuForTest();
            await Task.Delay(300);
            Dispatcher.UIThread.RunJobs();

            var flyout = window.MainMenuFlyoutForTest;
            var groups = flyout?.Items?.OfType<MenuItem>().ToArray() ?? [];
            foreach (var group in groups)
            {
                group.IsSubMenuOpen = true;
            }

            await Task.Delay(200);
            Dispatcher.UIThread.RunJobs();

            CollectPresenter(window, groups, lines);
            CollectNestedPopup(window, groups, lines);
            CollectSubmenuChild(window, groups, lines);
            CollectChecked(window, groups, lines);
            CollectSeparator(window, groups, lines);
        }
        catch (Exception ex)
        {
            lines.Add("collect.error=" + ex.GetType().Name + ":" + ex.Message);
        }

        lines.Add("declared.body=#1E1F23");
        lines.Add("declared.radius=4");
        lines.Add("declared.shadow=OffsetY=4 Blur=12 A=90");
        lines.Add("declared.item.height=24");
        lines.Add("declared.item.padding=8,0,8,0");
        lines.Add("declared.item.fontSize=12");
        lines.Add("declared.item.foreground=#C5C8CE");

        await File.WriteAllLinesAsync(IO.Path.Combine(dir, "geometry.txt"), lines, Encoding.UTF8);
        foreach (var line in lines)
        {
            Console.WriteLine("MENU_SUBMENU_EVIDENCE " + line);
        }

        await RenderWindowAsync(window, IO.Path.Combine(dir, "evidence-window.png"));

        // 弹出层在本会话未挂入主窗视觉树（独立 popup 顶层 + 屏幕 DC 不可用），
        // 再按 MenuStatesSelfCheck 链路离屏单条目渲样本帧，供像素带补充比对；
        // 离屏帧不代表弹出层真实布局，几何 / 画刷结论以上面主窗回读与无头断言为准。
        RenderSample(dir, "submenu-child", "子菜单条目", _ => { });
        RenderSample(dir, "menu-checked", "可勾选项", item =>
        {
            item.ToggleType = MenuItemToggleType.CheckBox;
            item.IsChecked = true;
        });
        RenderSeparatorSample(dir);

        Console.WriteLine("MENU_SUBMENU_EVIDENCE_READY dir=" + dir);

        // 不调用 desktop.Shutdown：启动脚本截屏后结束进程；DS_UI_HOLD 保活本窗口。
    }

    private static void CollectPresenter(ShellWindow window, IReadOnlyList<MenuItem> groups, List<string> lines)
    {
        try
        {
            var topLevel = groups.FirstOrDefault();
            var presenter = topLevel?.GetVisualAncestors().OfType<MenuFlyoutPresenter>().FirstOrDefault();
            var presenterRoot = presenter?.GetVisualDescendants()
                .OfType<Border>()
                .FirstOrDefault(b => b.Name == "LayoutRoot");
            var shadow = presenterRoot is not null && presenterRoot.BoxShadow.Count > 0
                ? presenterRoot.BoxShadow[0]
                : default;

            lines.Add("presenter.background=" + BrushHex(presenter?.Background));
            lines.Add("presenter.radius=" + F(presenter?.CornerRadius.TopLeft ?? double.NaN));
            lines.Add("presenter.shadowCount=" + (presenterRoot?.BoxShadow.Count ?? 0));
            lines.Add("presenter.shadowOffsetY=" + F(shadow.OffsetY));
            lines.Add("presenter.shadowBlur=" + F(shadow.Blur));
            lines.Add("presenter.shadowAlpha=" + shadow.Color.A);
        }
        catch (Exception ex)
        {
            lines.Add("presenter.error=" + ex.GetType().Name + ":" + ex.Message);
        }
    }

    private static void CollectNestedPopup(ShellWindow window, IReadOnlyList<MenuItem> groups, List<string> lines)
    {
        try
        {
            Border? popupBorder = null;
            foreach (var group in groups)
            {
                var child = group.Items.OfType<MenuItem>().FirstOrDefault();
                popupBorder = child?.GetVisualAncestors()
                    .OfType<Border>()
                    .FirstOrDefault(b => b.Name != "PART_LayoutRoot");
                if (popupBorder is not null)
                {
                    break;
                }

                var popup = group.GetVisualDescendants().OfType<Popup>().FirstOrDefault();
                popupBorder = popup?.Child as Border;
                if (popupBorder is not null)
                {
                    break;
                }
            }

            var shadow = popupBorder is not null && popupBorder.BoxShadow.Count > 0
                ? popupBorder.BoxShadow[0]
                : default;

            lines.Add("nested.found=" + (popupBorder is not null ? "true" : "false"));
            lines.Add("nested.shadowCount=" + (popupBorder?.BoxShadow.Count ?? 0));
            lines.Add("nested.shadowOffsetY=" + F(shadow.OffsetY));
            lines.Add("nested.shadowBlur=" + F(shadow.Blur));
            lines.Add("nested.shadowAlpha=" + shadow.Color.A);
        }
        catch (Exception ex)
        {
            lines.Add("nested.error=" + ex.GetType().Name + ":" + ex.Message);
        }
    }

    private static void CollectSubmenuChild(ShellWindow window, IReadOnlyList<MenuItem> groups, List<string> lines)
    {
        try
        {
            var child = groups.SelectMany(group => group.Items.OfType<MenuItem>()).FirstOrDefault();
            if (child is null)
            {
                lines.Add("submenu.child.bounds=n/a");
                return;
            }

            var childRoot = LayoutRoot(child);
            lines.Add("submenu.child.bounds=" + Bounds(window, child));
            lines.Add("submenu.child.rel=" + RelBounds(window, child));
            lines.Add("submenu.child.minHeight=" + F(child.MinHeight));
            lines.Add("submenu.child.padding=" + ThicknessText(child.Padding));
            lines.Add("submenu.child.fontSize=" + F(child.FontSize));
            lines.Add("submenu.child.foreground=" + BrushHex(child.Foreground));
            lines.Add("submenu.child.layoutRoot.background=" + BrushHex(childRoot?.Background));
        }
        catch (Exception ex)
        {
            lines.Add("submenu.child.error=" + ex.GetType().Name + ":" + ex.Message);
        }
    }

    private static void CollectChecked(ShellWindow window, IReadOnlyList<MenuItem> groups, List<string> lines)
    {
        try
        {
            var checkedItem = Flatten(groups).FirstOrDefault(item =>
                item.ToggleType == MenuItemToggleType.CheckBox && item.IsChecked == true);
            if (checkedItem is null)
            {
                var toggle = Flatten(groups).FirstOrDefault(item => item.ToggleType == MenuItemToggleType.CheckBox);
                if (toggle is not null)
                {
                    toggle.IsChecked = true;
                    checkedItem = toggle;
                    Dispatcher.UIThread.RunJobs();
                }
            }

            if (checkedItem is null)
            {
                lines.Add("checked.bounds=n/a");
                return;
            }

            var togglePresenter = checkedItem.GetVisualDescendants()
                .OfType<ContentControl>()
                .FirstOrDefault(control => control.Name == "PART_ToggleIconPresenter");
            var checkmark = togglePresenter?.GetVisualDescendants().OfType<Shape>().FirstOrDefault();
            lines.Add("checked.bounds=" + Bounds(window, checkedItem));
            lines.Add("checked.rel=" + RelBounds(window, checkedItem));
            lines.Add("checked.foreground=" + BrushHex(checkedItem.Foreground));
            lines.Add("checked.toggleVisible=" + (togglePresenter?.IsVisible == true ? "true" : "false"));
            lines.Add("checked.checkmarkFill=" + BrushHex(checkmark?.Fill));
        }
        catch (Exception ex)
        {
            lines.Add("checked.error=" + ex.GetType().Name + ":" + ex.Message);
        }
    }

    private static void CollectSeparator(ShellWindow window, IReadOnlyList<MenuItem> groups, List<string> lines)
    {
        try
        {
            var separator = groups.SelectMany(group => group.Items).OfType<Separator>().FirstOrDefault();
            if (separator is null)
            {
                lines.Add("separator.bounds=n/a");
                return;
            }

            lines.Add("separator.bounds=" + Bounds(window, separator));
            lines.Add("separator.rel=" + RelBounds(window, separator));
        }
        catch (Exception ex)
        {
            lines.Add("separator.error=" + ex.GetType().Name + ":" + ex.Message);
        }
    }

    private static IEnumerable<MenuItem> Flatten(IEnumerable<MenuItem> items)
    {
        foreach (var item in items)
        {
            yield return item;
            foreach (var child in Flatten(item.Items.OfType<MenuItem>()))
            {
                yield return child;
            }
        }
    }

    private static Border? LayoutRoot(MenuItem item) =>
        item.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Name == "PART_LayoutRoot");

    /// <summary>控件屏幕坐标原点与宽高，写成 x,y,w,h；未挂入视觉树时记 n/a。</summary>
    private static string Bounds(Control host, Control? control)
    {
        if (control is null || !control.IsAttachedToVisualTree())
        {
            return "n/a";
        }

        var origin = control.PointToScreen(new Point(0, 0));
        return F(origin.X) + "," + F(origin.Y) + "," + F(control.Bounds.Width) + "," + F(control.Bounds.Height);
    }

    /// <summary>控件相对宿主窗口的原点与宽高，写成 x,y,w,h；未挂入视觉树时记 n/a。</summary>
    private static string RelBounds(Control host, Control? control)
    {
        if (control is null || !control.IsAttachedToVisualTree())
        {
            return "n/a";
        }

        var origin = control.TranslatePoint(new Point(0, 0), host) ?? default;
        return F(origin.X) + "," + F(origin.Y) + "," + F(control.Bounds.Width) + "," + F(control.Bounds.Height);
    }

    private static string ThicknessText(Thickness thickness) =>
        thickness.Left.ToString(CultureInfo.InvariantCulture) + "," +
        thickness.Top.ToString(CultureInfo.InvariantCulture) + "," +
        thickness.Right.ToString(CultureInfo.InvariantCulture) + "," +
        thickness.Bottom.ToString(CultureInfo.InvariantCulture);

    private static string F(double value) => value.ToString("F1", CultureInfo.InvariantCulture);

    private static string BrushHex(IBrush? brush) =>
        brush is SolidColorBrush solid ? ColorText(solid.Color) : "none";

    private static string ColorText(Color color) =>
        "#" + color.R.ToString("X2", CultureInfo.InvariantCulture) +
        color.G.ToString("X2", CultureInfo.InvariantCulture) +
        color.B.ToString("X2", CultureInfo.InvariantCulture) +
        " A=" + color.A.ToString(CultureInfo.InvariantCulture);

    /// <summary>离屏单条目样本帧：仅作像素带补充，不替代弹出层真实开窗回读。</summary>
    private static void RenderSample(string dir, string name, string header, Action<MenuItem> configure)
    {
        try
        {
            var item = new MenuItem { Header = header };
            var sample = new Window { Content = item };
            sample.Show();
            sample.Measure(new Size(260, 28));
            sample.Arrange(new Rect(0, 0, 260, 28));
            configure(item);
            Dispatcher.UIThread.RunJobs();

            var toggle = item.GetVisualDescendants()
                .OfType<ContentControl>()
                .FirstOrDefault(control => control.Name == "PART_ToggleIconPresenter");
            var checkmark = toggle?.GetVisualDescendants().OfType<Shape>().FirstOrDefault();

            var png = IO.Path.Combine(dir, name + ".png");
            using var bitmap = new RenderTargetBitmap(new PixelSize(260, 28), new Vector(96, 96));
            bitmap.Render(item);
            bitmap.Save(png, PngBitmapEncoderOptions.Default);
            Console.WriteLine("MENU_SUBMENU_EVIDENCE sample=" + name + " checkmark=" + BrushHex(checkmark?.Fill) +
                " png=" + IO.Path.GetFileName(png));
        }
        catch (Exception ex)
        {
            Console.WriteLine("MENU_SUBMENU_EVIDENCE_SAMPLE_FAIL=" + name + " " + ex.GetType().Name + ":" + ex.Message);
        }
    }

    /// <summary>分隔线离屏样本帧；无 DataGrip 声明口径，仅记录默认主题外观。</summary>
    private static void RenderSeparatorSample(string dir)
    {
        try
        {
            var separator = new Separator();
            var sample = new Window { Content = separator };
            sample.Show();
            sample.Measure(new Size(260, 12));
            sample.Arrange(new Rect(0, 0, 260, 12));
            Dispatcher.UIThread.RunJobs();

            var png = IO.Path.Combine(dir, "menu-separator.png");
            using var bitmap = new RenderTargetBitmap(new PixelSize(260, 12), new Vector(96, 96));
            bitmap.Render(separator);
            bitmap.Save(png, PngBitmapEncoderOptions.Default);
            Console.WriteLine("MENU_SUBMENU_EVIDENCE sample=separator png=" + IO.Path.GetFileName(png));
        }
        catch (Exception ex)
        {
            Console.WriteLine("MENU_SUBMENU_EVIDENCE_SAMPLE_FAIL=separator " + ex.GetType().Name + ":" + ex.Message);
        }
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
            Console.WriteLine("MENU_SUBMENU_EVIDENCE_RTB path=" + path + " " + width + "x" + height);
        }
        catch (Exception ex)
        {
            Console.WriteLine("MENU_SUBMENU_EVIDENCE_RTB_FAIL=" + ex.GetType().Name + ":" + ex.Message);
        }
    }
}
