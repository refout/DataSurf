using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using DataSurf.Core;
using LayoutGrid = Avalonia.Controls.Grid;
using DataSurf.Desktop.Shell.Chrome;
using IO = System.IO;

namespace DataSurf.Desktop.SelfChecks.Shell.IconEvidence;

/// <summary>
/// 五个 DataGrip 原生图标重绘件的取证自检（门控 <c>DS_UI_DGICONS=1</c>）。
/// 真实 Skia 后端离屏渲成 PNG，浅色 / 深色各一帧，并按控件实测矩形裁出每个图标的小图，
/// 交给 <c>tools/measure_dg_icons.py</c> 用像素阈值量墨迹外接框；不拿声明宽高当证据。
/// </summary>
internal static class DgIconSetSelfCheck
{
    private const int ShotWidth = 420;
    private const int ShotHeight = 420;
    private const int CropPadding = 2;

    private sealed record Row(string Name, Control Icon);

    /// <summary>自检入口：环境变量 <c>DS_UI_DGICONS=1</c> 触发，出图后退出宿主。</summary>
    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var dir = Environment.GetEnvironmentVariable("DS_UI_DGICONS_OUT");
        if (string.IsNullOrWhiteSpace(dir))
        {
            dir = IO.Path.Combine("artifacts", "dg-icons");
        }

        Directory.CreateDirectory(dir);

        var light = Render(dir, "light", dark: false);
        var dark = Render(dir, "dark", dark: true);

        var lines = new List<string>
        {
            "capture=offscreen-rtb-skia",
            "width=" + ShotWidth.ToString(CultureInfo.InvariantCulture),
            "height=" + ShotHeight.ToString(CultureInfo.InvariantCulture),
            "cropPadding=" + CropPadding.ToString(CultureInfo.InvariantCulture),
        };
        lines.AddRange(light);

        await IO.File.WriteAllLinesAsync(IO.Path.Combine(dir, "dg-icons-rects.txt"), lines, Encoding.UTF8);
        foreach (var line in light)
        {
            Console.WriteLine("DGICONS " + line);
        }

        foreach (var line in dark)
        {
            Console.WriteLine("DGICONS_DARK " + line);
        }

        Console.WriteLine("DGICONS_READY dir=" + dir);
        desktop.Shutdown(0);
    }

    private static List<string> Render(string dir, string theme, bool dark)
    {
        Palette.Apply(dark);

        var host = new Window
        {
            Width = ShotWidth,
            Height = ShotHeight,
            Background = Palette.Background,
        };

        var rows = new List<Row>
        {
            new("level-auto", DgIcons.Level(IntrospectionLevel.Auto)),
            new("level-1", DgIcons.Level(IntrospectionLevel.Level1)),
            new("level-2", DgIcons.Level(IntrospectionLevel.Level2)),
            new("level-3", DgIcons.Level(IntrospectionLevel.Level3)),
            new("level-inherited", DgIcons.Level(IntrospectionLevel.Inherited)),
            new("preview-changes", DgIcons.PreviewChanges()),
            new("dump-dialog", DgIcons.DumpDialog()),
            new("scope-import", DgIcons.ScopeSwitch(toExport: false)),
            new("scope-export", DgIcons.ScopeSwitch(toExport: true)),
            new("color-swatch", DgIcons.ColorSwatch(Color.Parse("#DB5C5C"))),
        };

        var grid = new LayoutGrid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            RowDefinitions = new RowDefinitions(string.Join(",", Enumerable.Repeat("Auto", rows.Count))),
            Margin = new Thickness(16),
        };

        for (var i = 0; i < rows.Count; i++)
        {
            var icon = rows[i].Icon;
            icon.Margin = new Thickness(0, 0, 12, 8);
            LayoutGrid.SetColumn(icon, 0);
            LayoutGrid.SetRow(icon, i);
            grid.Children.Add(icon);

            var label = new TextBlock
            {
                Text = rows[i].Name,
                Foreground = Palette.Text,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 8),
            };
            LayoutGrid.SetColumn(label, 1);
            LayoutGrid.SetRow(label, i);
            grid.Children.Add(label);
        }

        host.Content = grid;
        host.Show();
        host.Measure(new Size(ShotWidth, ShotHeight));
        host.Arrange(new Rect(0, 0, ShotWidth, ShotHeight));
        Dispatcher.UIThread.RunJobs();

        using var shot = new RenderTargetBitmap(new PixelSize(ShotWidth, ShotHeight), new Vector(96, 96));
        shot.Render(host);
        var full = "dg-icons-" + theme + "-100.png";
        shot.Save(IO.Path.Combine(dir, full), PngBitmapEncoderOptions.Default);

        var records = new List<string> { theme + "-full=" + full };

        foreach (var row in rows)
        {
            var rect = RectOf(host, row.Icon);
            if (rect is null)
            {
                records.Add(theme + " " + row.Name + " missing");
                continue;
            }

            var pixels = ToPixels(rect.Value);
            using var crop = new RenderTargetBitmap(new PixelSize(pixels.Width, pixels.Height), new Vector(96, 96));
            using (var context = crop.CreateDrawingContext())
            {
                context.DrawImage(shot, new Rect(pixels.X, pixels.Y, pixels.Width, pixels.Height), new Rect(0, 0, pixels.Width, pixels.Height));
            }

            var file = theme + "-" + row.Name + ".png";
            crop.Save(IO.Path.Combine(dir, file), PngBitmapEncoderOptions.Default);
            records.Add(theme + " " + row.Name + " file=" + file
                        + " rect=" + pixels.X.ToString(CultureInfo.InvariantCulture)
                        + "," + pixels.Y.ToString(CultureInfo.InvariantCulture)
                        + "," + pixels.Width.ToString(CultureInfo.InvariantCulture)
                        + "," + pixels.Height.ToString(CultureInfo.InvariantCulture));
        }

        host.Close();
        return records;
    }

    private static PixelRect ToPixels(Rect rect)
    {
        var x = Math.Max(0, (int)Math.Floor(rect.X) - CropPadding);
        var y = Math.Max(0, (int)Math.Floor(rect.Y) - CropPadding);
        var right = Math.Min(ShotWidth, (int)Math.Ceiling(rect.Right) + CropPadding);
        var bottom = Math.Min(ShotHeight, (int)Math.Ceiling(rect.Bottom) + CropPadding);
        return new PixelRect(x, y, Math.Max(1, right - x), Math.Max(1, bottom - y));
    }

    private static Rect? RectOf(Window host, Control? control)
    {
        if (control is null || !control.IsEffectivelyVisible)
        {
            return null;
        }

        var origin = control.TranslatePoint(new Point(0, 0), host);
        if (origin is null)
        {
            return null;
        }

        return new Rect(origin.Value, control.Bounds.Size);
    }
}
