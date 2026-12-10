using System.Globalization;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentIcons.Avalonia.Fluent;
using IO = System.IO;

namespace DataSurf.Desktop.SelfChecks.Shell.TabSpec;

/// <summary>
/// #31 页签规格取证自检：把常态页签条、关闭钮悬停态、溢出页签条与溢出下拉条目分别离屏渲染成 PNG，
/// 回读页签行高、关闭钮热区边长、关闭图标边长、隐藏页签数、下拉条目数与条目高。
/// 门控 DS_UI_TAB_SPEC=1；PNG 落 artifacts/tab-spec-31/（可用 DS_UI_TAB_SPEC_DIR 覆盖）。
/// 像素热区边长与条目高由 tools/measure_tab_spec_31.py 对落盘 PNG 实测，本自检只回读控件几何与画刷实例。
/// </summary>
internal static class TabSpecSelfCheck
{
    private const int StripWidth = 900;
    private const int StripHeight = 44;
    private const int CloseShotSize = 44;
    private const int ItemShotWidth = 260;
    private const int ItemShotHeight = 28;

    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var dir = Environment.GetEnvironmentVariable("DS_UI_TAB_SPEC_DIR") ?? "artifacts/tab-spec-31";
        Directory.CreateDirectory(dir);

        var records = new List<StateRecord>();
        try
        {
            var normalTitles = new[] { "query-table-01", "query-table-02", "query-view-03", "query-table-04" };
            records.Add(RenderStrip(dir, "strip-normal", normalTitles, StripWidth, StripHeight));

            records.Add(RenderCloseHover(dir, "close-hover"));

            var overflowTitles = new[]
            {
                "query-very-long-table-name-00", "query-very-long-table-name-01",
                "query-very-long-table-name-02", "query-very-long-table-name-03",
                "query-very-long-table-name-04", "query-very-long-table-name-05",
                "query-very-long-table-name-06", "query-very-long-table-name-07",
                "query-very-long-table-name-08", "query-very-long-table-name-09",
                "query-very-long-table-name-10", "query-very-long-table-name-11",
            };
            records.Add(RenderStrip(dir, "overflow-strip", overflowTitles, 300, StripHeight));

            records.Add(RenderOverflowItem(dir, "overflow-item", "query-very-long-table-name-05"));
            records.Add(RenderTruncated(dir, "truncated-tab"));
        }
        finally
        {
            var detail = IO.Path.Combine(dir, "tab-spec.detail.txt");
            var tokenLine = string.Format(
                CultureInfo.InvariantCulture,
                "tokenTabHeight={0} tokenTabCloseHotSize={1} tokenTabCloseIconSize={2} tokenTabMaxWidth={3}",
                Tokens.TabHeight, Tokens.TabCloseHotSize, Tokens.TabCloseIconSize, Tokens.TabMaxWidth);
            await File.WriteAllLinesAsync(detail, new[] { tokenLine }.Concat(records.Select(record => record.Line)),
                System.Text.Encoding.UTF8);
            foreach (var record in records)
            {
                Console.WriteLine("TAB-SPEC " + record.Line);
            }

            Console.WriteLine("TAB-SPEC-DONE dir=" + dir);
            desktop.Shutdown(0);
        }
    }

    private static StateRecord RenderStrip(string dir, string name, string[] titles, int width, int height)
    {
        var strip = new DockTabStrip();
        foreach (var title in titles)
        {
            strip.Add(new TextBlock { Text = title }, closable: true);
        }

        var host = new Window { Content = strip };
        host.Show();
        host.Measure(new Size(width, height));
        host.Arrange(new Rect(0, 0, width, height));
        Dispatcher.UIThread.RunJobs();

        var close = strip.CloseButtonAt(0);
        var icon = close?.GetVisualDescendants().OfType<FluentIcon>().FirstOrDefault();
        var png = IO.Path.Combine(dir, name + ".png");
        SaveHostPng(host, png, width, height);

        var line = string.Format(
            CultureInfo.InvariantCulture,
            "state={0} png={1} rowHeight={2:F1} closeHotW={3:F1} closeHotH={4:F1} closeIconW={5:F1} closeIconH={6:F1} hiddenCount={7} flyoutItemCount={8}",
            name, IO.Path.GetFileName(png),
            strip.FirstButton?.Bounds.Height ?? 0,
            close?.Bounds.Width ?? 0, close?.Bounds.Height ?? 0,
            icon?.Bounds.Width ?? 0, icon?.Bounds.Height ?? 0,
            strip.HiddenCount, strip.OverflowFlyout.Items.Count);
        return new StateRecord(line, png);
    }

    private static StateRecord RenderCloseHover(string dir, string name)
    {
        var strip = new DockTabStrip();
        strip.Add(new TextBlock { Text = "query-table-01" }, closable: true);

        var host = new Window { Content = strip };
        host.Show();
        host.Measure(new Size(StripWidth, StripHeight));
        host.Arrange(new Rect(0, 0, StripWidth, StripHeight));
        Dispatcher.UIThread.RunJobs();

        var close = strip.CloseButtonAt(0);
        if (close is not null)
        {
            ForcePseudo(close, ":pointerover");
            Dispatcher.UIThread.RunJobs();
        }

        var icon = close?.GetVisualDescendants().OfType<FluentIcon>().FirstOrDefault();
        var png = IO.Path.Combine(dir, name + ".png");
        SaveHostPng(close, png, CloseShotSize, CloseShotSize);

        var line = string.Format(
            CultureInfo.InvariantCulture,
            "state={0} png={1} closeHotW={2:F1} closeHotH={3:F1} closeIconW={4:F1} closeIconH={5:F1}",
            name, IO.Path.GetFileName(png),
            close?.Bounds.Width ?? 0, close?.Bounds.Height ?? 0,
            icon?.Bounds.Width ?? 0, icon?.Bounds.Height ?? 0);
        return new StateRecord(line, png);
    }

    private static StateRecord RenderOverflowItem(string dir, string name, string title)
    {
        var item = new MenuItem
        {
            Header = title,
            VerticalAlignment = VerticalAlignment.Top,
        };
        var host = new Window { Content = item };
        host.Show();
        host.Measure(new Size(ItemShotWidth, ItemShotHeight));
        host.Arrange(new Rect(0, 0, ItemShotWidth, ItemShotHeight));
        Dispatcher.UIThread.RunJobs();

        var png = IO.Path.Combine(dir, name + ".png");
        SaveHostPng(item, png, ItemShotWidth, ItemShotHeight);

        var line = string.Format(
            CultureInfo.InvariantCulture,
            "state={0} png={1} itemHeight={2:F1} desiredHeight={3:F1} minHeight={4}",
            name, IO.Path.GetFileName(png), item.Bounds.Height, item.DesiredSize.Height,
            item.MinHeight.ToString(CultureInfo.InvariantCulture));
        return new StateRecord(line, png);
    }

    private static StateRecord RenderTruncated(string dir, string name)
    {
        var strip = new DockTabStrip();
        strip.Add(new TextBlock { Text = "a-very-long-query-table-name-that-should-be-truncated" }, closable: true);

        var host = new Window { Content = strip };
        host.Show();
        host.Measure(new Size(260, StripHeight));
        host.Arrange(new Rect(0, 0, 260, StripHeight));
        Dispatcher.UIThread.RunJobs();

        var header = strip.HeaderAt(0) as TextBlock;
        var png = IO.Path.Combine(dir, name + ".png");
        SaveHostPng(host, png, 260, StripHeight);

        var line = string.Format(
            CultureInfo.InvariantCulture,
            "state={0} png={1} maxWidth={2:F1} trimming={3}",
            name, IO.Path.GetFileName(png), header?.MaxWidth ?? 0, header?.TextTrimming);
        return new StateRecord(line, png);
    }

    private static void SaveHostPng(Control? host, string png, int width, int height)
    {
        if (host is null)
        {
            return;
        }

        try
        {
            using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
            bitmap.Render(host);
            bitmap.Save(png, PngBitmapEncoderOptions.Default);
        }
        catch (Exception ex)
        {
            Console.WriteLine("TAB-SHOT_FAIL=" + IO.Path.GetFileName(png) + " " + ex.GetType().Name + ":" + ex.Message);
        }
    }

    /// <summary>经反射把伪类写到控件的 PseudoClasses 集合，强制渲染悬停视觉态（同自检钩子链路）。</summary>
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
