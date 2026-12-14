using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DataSurf.Abstractions;
using IO = System.IO;

namespace DataSurf.Desktop.SelfChecks.Shell.Grid;

/// <summary>
/// 表头 / 分页条图标墨迹取证自检（门控 <c>DS_UI_HEADER_INK=1</c>）。
/// 在可运行宿主里用真实 Skia 后端把 <see cref="ResultGridView"/> 离屏渲成 PNG，再按控件在窗口内的
/// 实测矩形裁出九个图标小图（类型字形、漏斗、排序箭头、未排序槽、分页条六钮），交给
/// <c>tools/measure_header_icon_ink.py</c> 按像素阈值量墨迹外接框。
/// 本自检只落盘真实渲染帧与几何，不把控件声明宽高当作墨迹证据；弱态（Opacity&lt;1）图标只量报、不判失败。
/// </summary>
internal static class HeaderIconInkSelfCheck
{
    private const int ShotWidth = 760;
    private const int ShotHeight = 300;
    private const int CropPadding = 4;

    /// <summary>自检入口：环境变量 <c>DS_UI_HEADER_INK=1</c> 触发，出图后退出宿主。</summary>
    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var dir = Environment.GetEnvironmentVariable("DS_UI_HEADER_INK_OUT");
        if (string.IsNullOrWhiteSpace(dir))
        {
            dir = IO.Path.Combine("artifacts", "header-icon-ink");
        }

        Directory.CreateDirectory(dir);
        var records = Render(dir);

        var lines = new List<string>
        {
            "capture=offscreen-rtb-skia",
            "zoom=100",
            "width=" + ShotWidth.ToString(CultureInfo.InvariantCulture),
            "height=" + ShotHeight.ToString(CultureInfo.InvariantCulture),
            "cropPadding=" + CropPadding.ToString(CultureInfo.InvariantCulture),
        };
        lines.AddRange(records);

        var inkPath = IO.Path.Combine(dir, "ink-rects.txt");
        await IO.File.WriteAllLinesAsync(inkPath, lines, Encoding.UTF8);

        foreach (var line in records)
        {
            Console.WriteLine("HEADER_INK " + line);
        }

        Console.WriteLine("HEADER_INK_READY dir=" + dir);
        desktop.Shutdown(0);
    }

    private static List<string> Render(string dir)
    {
        var records = new List<string>();

        var host = new Window
        {
            Width = ShotWidth,
            Height = ShotHeight,
            Background = Brushes.White,
        };
        var grid = new ResultGridView();
        host.Content = grid;
        host.Show();

        ResultGridView.ZoomPercent = 100;
        grid.SortOrders = new[] { ("id", false) };
        grid.SetResult(SampleResult());
        host.Measure(new Size(ShotWidth, ShotHeight));
        host.Arrange(new Rect(0, 0, ShotWidth, ShotHeight));
        Dispatcher.UIThread.RunJobs();

        using var shot = new RenderTargetBitmap(
            new PixelSize(ShotWidth, ShotHeight),
            new Vector(96, 96));
        shot.Render(host);
        var fullPath = IO.Path.Combine(dir, "grid-header-100.png");
        shot.Save(fullPath, PngBitmapEncoderOptions.Default);
        records.Add("full=grid-header-100.png");

        var nav = grid.PagingNavigationButtonsForTest;
        var pagingIcons = new[]
        {
            nav.First, nav.Previous, nav.Next, nav.Last, nav.Reload, grid.PagingCustomizeButtonForTest,
        };

        var targets = new List<(string Name, Control? Control)>
        {
            ("header-type-glyph", grid.HeaderTypeGlyphForTest(0)),
            ("header-funnel", grid.HeaderFunnelIconForTest(0)),
            ("header-sort-arrow", IconWithTag(grid.SortSlotContentForTest(0), "sort-arrow")),
            ("header-sort-idle", grid.SortSlotContentForTest(1)),
        };
        for (var i = 0; i < pagingIcons.Length; i++)
        {
            targets.Add(("paging-" + i.ToString(CultureInfo.InvariantCulture),
                pagingIcons[i]?.Content as Control ?? pagingIcons[i]));
        }

        foreach (var (name, control) in targets)
        {
            var rect = RectOf(host, control);
            if (rect is null)
            {
                records.Add(name + " missing");
                continue;
            }

            var pixels = ToPixels(rect.Value);
            using var crop = new RenderTargetBitmap(
                new PixelSize(pixels.Width, pixels.Height),
                new Vector(96, 96));
            using (var context = crop.CreateDrawingContext())
            {
                context.DrawImage(
                    shot,
                    new Rect(pixels.X, pixels.Y, pixels.Width, pixels.Height),
                    new Rect(0, 0, pixels.Width, pixels.Height));
            }

            crop.Save(IO.Path.Combine(dir, name + ".png"), PngBitmapEncoderOptions.Default);
            records.Add(name + " rect=" + pixels.X.ToString(CultureInfo.InvariantCulture)
                        + "," + pixels.Y.ToString(CultureInfo.InvariantCulture)
                        + "," + pixels.Width.ToString(CultureInfo.InvariantCulture)
                        + "," + pixels.Height.ToString(CultureInfo.InvariantCulture));
        }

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

        var size = control.Bounds.Size;
        return new Rect(origin.Value, size);
    }

    private static Control? IconWithTag(Control? content, string tag)
    {
        if (content is null)
        {
            return null;
        }

        return new[] { content }
            .Concat(content.GetVisualDescendants())
            .OfType<Control>()
            .FirstOrDefault(control => control.Tag as string == tag);
    }

    private static QueryResult SampleResult() => new(
        new[]
        {
            new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true),
            new ColumnInfo("name", "text", true, 1),
            new ColumnInfo("amount", "numeric", true, 2),
        },
        new List<object?[]> { new object?[] { 1L, "x", 10m } },
        1,
        TimeSpan.Zero,
        null);
}
