using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using DataSurf.Core.Connections;
using DataSurf.Desktop.Schema.Tree.FilterPopup;

namespace DataSurf.Desktop.SelfChecks.Connections;

/// <summary>
/// 树侧数据库筛选浮层截图自检（门控 DS_UI_TREEFILTER=1）。
/// 组装数据源行 + 计数徽标 + 筛选浮层，渲成 1440×900 PNG；产物路径取 DS_UI_TREEFILTER_SHOT。
/// </summary>
internal static class TreeFilterSelfCheck
{
    public static async Task RunAsync(ShellWindow window)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var shot = Environment.GetEnvironmentVariable("DS_UI_TREEFILTER_SHOT");
        if (string.IsNullOrWhiteSpace(shot))
        {
            return;
        }

        try
        {
            var names = new[] { "datasurf_cmp", "datasurf_probe", "postgres" };
            var entries = DatabaseScopeSelection.Build(names, "postgres", null);
            var popup = new DatabaseFilterPopup(entries)
            {
                Margin = new Thickness(180, 76, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
            };

            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                Margin = new Thickness(20, 20, 0, 0),
                Children =
                {
                    new TextBlock { Text = "postgres@10.0.0.10", Foreground = Palette.Text, VerticalAlignment = VerticalAlignment.Center },
                    new TextBlock { Text = "3/5", Foreground = Palette.Faint, VerticalAlignment = VerticalAlignment.Center },
                },
            };

            var root = new Panel
            {
                Background = Palette.Background,
                Children = { row, popup },
            };

            var dialog = new Window
            {
                Width = 1440,
                Height = 900,
                Content = root,
                Background = Palette.Background,
            };
            dialog.Show();
            dialog.Measure(new Size(1440, 900));
            dialog.Arrange(new Rect(0, 0, 1440, 900));

            await Task.Delay(400);
            using var bitmap = new RenderTargetBitmap(new PixelSize(1440, 900), new Vector(96, 96));
            bitmap.Render(dialog);
            Directory.CreateDirectory(Path.GetDirectoryName(shot)!);
            bitmap.Save(shot, PngBitmapEncoderOptions.Default);
            Console.WriteLine("SHOT=" + shot + " 1440x900 treefilter");
        }
        catch (Exception ex)
        {
            Console.WriteLine("SHOT_FAIL=treefilter " + ex.GetType().Name + ":" + ex.Message);
        }
    }
}
