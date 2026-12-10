using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using FluentIcons.Avalonia.Fluent;

namespace DataSurf.Desktop.SelfChecks.Shell.Parity;

/// <summary>
/// #30 图标 14→16px 取证自检（<c>DS_UI_ICON30=1</c> 门控）：离屏渲染工具条 / 菜单 / 树节点 /
/// 图标文字按钮的典型图标到 <c>DS_UI_ICON30_DIR</c>（缺省 <c>artifacts/icon-size-30</c>），
/// 回读控件方框几何与居中偏移；笔画像素包围盒由 <c>tools/measure_icon_size_30.py</c> 对落盘 PNG 实测，
/// 本自检不把声明尺寸当作像素结果。色值全部取自 <see cref="Palette"/>，本自检只量尺寸。
/// </summary>
internal static class IconSizeSelfCheck
{
    private const int Canvas = 32;

    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var dir = Environment.GetEnvironmentVariable("DS_UI_ICON30_DIR");
        if (string.IsNullOrWhiteSpace(dir))
        {
            dir = Path.Combine("artifacts", "icon-size-30");
        }

        Directory.CreateDirectory(dir);

        var samples = new (string Name, FluentIcon Icon)[]
        {
            ("toolbar-refresh", (FluentIcon)Icons.View("refresh", Tokens.IconSize, Palette.Muted)),
            ("toolbar-database", (FluentIcon)Icons.View("database", Tokens.IconSize, Palette.Text)),
            ("toolbar-play", (FluentIcon)Icons.Solid("play", Tokens.IconSize, Palette.Run)),
            ("menu-table", (FluentIcon)Icons.View("table", Tokens.IconSize, Palette.Muted)),
            ("node-folder", (FluentIcon)Icons.View("folder", Tokens.IconSize, Palette.Muted)),
            ("panel-close", (FluentIcon)Icons.View("close", Tokens.IconSize, Palette.Muted)),
        };

        var records = new List<string>();
        foreach (var (name, icon) in samples)
        {
            var png = Path.Combine(dir, name + ".png");
            records.Add(RenderIcon(name, icon, png));
        }

        var iconTextLine = RenderIconTextRow(dir);
        records.Add(iconTextLine);

        var detail = Path.Combine(dir, "icon30.detail.txt");
        var lines = new List<string>
        {
            $"tokenIconSize={Tokens.IconSize.ToString(CultureInfo.InvariantCulture)}",
            $"tokenIconAlias={Tokens.Icon.ToString(CultureInfo.InvariantCulture)}",
            $"canvas={Canvas}",
        };
        lines.AddRange(records);
        await File.WriteAllLinesAsync(detail, lines, Encoding.UTF8);

        foreach (var line in records)
        {
            Console.WriteLine("ICON30 " + line);
        }

        Console.WriteLine("ICON30 detail=" + detail);
        desktop.Shutdown(0);
    }

    private static string RenderIcon(string name, FluentIcon icon, string png)
    {
        var cell = new Avalonia.Controls.Grid { Children = { icon } };
        cell.Measure(new Size(Canvas, Canvas));
        cell.Arrange(new Rect(0, 0, Canvas, Canvas));
        Dispatcher.UIThread.RunJobs();

        using (var bitmap = new RenderTargetBitmap(new PixelSize(Canvas, Canvas), new Vector(96, 96)))
        {
            bitmap.Render(cell);
            bitmap.Save(png, PngBitmapEncoderOptions.Default);
        }

        return string.Format(CultureInfo.InvariantCulture,
            "name={0} png={1} boxW={2:F1} boxH={3:F1} hAlign={4} vAlign={5}",
            name, Path.GetFileName(png), icon.Width, icon.Height, icon.HorizontalAlignment, icon.VerticalAlignment);
    }

    private static string RenderIconTextRow(string dir)
    {
        var icon = (FluentIcon)Icons.View("refresh", Tokens.IconSize, Palette.Text);
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                icon,
                new TextBlock
                {
                    Text = "样本标签",
                    FontSize = Tokens.FontSmall,
                    Foreground = Palette.Text,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            },
        };

        const int width = 200;
        const int height = 32;
        var cell = new Avalonia.Controls.Grid { Children = { row } };
        cell.Measure(new Size(width, height));
        cell.Arrange(new Rect(0, 0, width, height));
        Dispatcher.UIThread.RunJobs();

        var png = Path.Combine(dir, "icontext-row.png");
        using (var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96)))
        {
            bitmap.Render(cell);
            bitmap.Save(png, PngBitmapEncoderOptions.Default);
        }

        return string.Format(CultureInfo.InvariantCulture,
            "name=icontext-row png={0} boxW={1:F1} boxH={2:F1} hAlign={3} vAlign={4}",
            Path.GetFileName(png), icon.Width, icon.Height, icon.HorizontalAlignment, icon.VerticalAlignment);
    }
}
