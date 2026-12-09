using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;

namespace DataSurf.Desktop.SelfChecks.Shell.RenderBands;

/// <summary>
/// 右缘竖带 / 底部横带取证自检：记录主窗 Bounds、ClientSize、RenderSize，遍历视觉树找出越出客户区的控件，
/// 再把窗口自身渲染成 PNG。门控 DS_UI_RENDERBAND=1，截图路径走 DS_UI_SHOT。
/// </summary>
internal static class RenderBandSelfCheck
{
    public static async Task RunAsync(ShellWindow window, IClassicDesktopStyleApplicationLifetime desktop, string shotPath)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        window.ApplyLightThemeForTest();
        await Task.Delay(600);

        var bounds = window.Bounds;
        var client = window.ClientSize;
        var scale = window.RenderScaling;
        Console.WriteLine(
            "RB-METRIC bounds=" + F(bounds.X) + "," + F(bounds.Y) + "," + F(bounds.Width) + "," + F(bounds.Height) +
            " client=" + F(client.Width) + "," + F(client.Height) +
            " scaling=" + F(scale));

        var frameX = bounds.Width - client.Width;
        var frameY = bounds.Height - client.Height;
        Console.WriteLine("RB-FRAME dx=" + F(frameX) + " dy=" + F(frameY));

        if (window.Content is Control root)
        {
            Console.WriteLine(
                "RB-ROOT type=" + root.GetType().Name +
                " desired=" + F(root.DesiredSize.Width) + "," + F(root.DesiredSize.Height) +
                " bounds=" + F(root.Bounds.X) + "," + F(root.Bounds.Y) + "," + F(root.Bounds.Width) + "," + F(root.Bounds.Height));
        }

        var oob = new List<string>();
        var descendants = window.GetVisualDescendants().OfType<Control>().ToList();
        foreach (var control in descendants)
        {
            var topLeft = control.TranslatePoint(new Point(0, 0), window);
            if (topLeft is null)
            {
                continue;
            }

            var right = topLeft.Value.X + control.Bounds.Width;
            var bottom = topLeft.Value.Y + control.Bounds.Height;
            if (right > client.Width + 0.5 || bottom > client.Height + 0.5)
            {
                var parent = control.GetVisualParent()?.GetType().Name ?? "-";
                oob.Add(
                    "type=" + control.GetType().Name +
                    " name=[" + control.Name + "]" +
                    " classes=[" + string.Join(",", control.Classes) + "]" +
                    " parent=" + parent +
                    " at=" + F(topLeft.Value.X) + "," + F(topLeft.Value.Y) +
                    " size=" + F(control.Bounds.Width) + "," + F(control.Bounds.Height) +
                    " right=" + F(right) + " bottom=" + F(bottom));
            }
        }

        Console.WriteLine("RB-OOB count=" + oob.Count);
        foreach (var line in oob)
        {
            Console.WriteLine("RB-OOB " + line);
        }

        foreach (var control in window.GetVisualDescendants().OfType<Control>())
        {
            var topLeft = control.TranslatePoint(new Point(0, 0), window);
            if (topLeft is null)
            {
                continue;
            }

            if (topLeft.Value.X >= 1380 && topLeft.Value.Y is >= 40 and <= 100)
            {
                Console.WriteLine(
                    "RB-REGION type=" + control.GetType().Name +
                    " name=[" + control.Name + "]" +
                    " bg=" + BackgroundHex(control) +
                    " child=" + ((control as ContentControl)?.Content?.GetType().Name ?? "-") +
                    " at=" + F(topLeft.Value.X) + "," + F(topLeft.Value.Y) +
                    " size=" + F(control.Bounds.Width) + "," + F(control.Bounds.Height));
            }
        }

        foreach (var visual in window.GetVisualDescendants())
        {
            var topLeft = visual.TranslatePoint(new Point(0, 0), window);
            if (topLeft is null)
            {
                continue;
            }

            var right = topLeft.Value.X + visual.Bounds.Width;
            var bottom = topLeft.Value.Y + visual.Bounds.Height;
            if (right > 1428 && topLeft.Value.Y < 95 && bottom > 55)
            {
                Console.WriteLine(
                    "RB-VISUAL type=" + visual.GetType().Name +
                    " parent=" + (visual.GetVisualParent()?.GetType().Name ?? "-") +
                    " at=" + F(topLeft.Value.X) + "," + F(topLeft.Value.Y) +
                    " size=" + F(visual.Bounds.Width) + "," + F(visual.Bounds.Height));
            }
        }

        foreach (var button in window.GetVisualDescendants().OfType<Button>())
        {
            var topLeft = button.TranslatePoint(new Point(0, 0), window);
            if (topLeft is null)
            {
                continue;
            }

            Console.WriteLine(
                "RB-BUTTON type=" + button.GetType().Name +
                " bg=" + BackgroundHex(button) +
                " at=" + F(topLeft.Value.X) + "," + F(topLeft.Value.Y) +
                " size=" + F(button.Bounds.Width) + "," + F(button.Bounds.Height));
        }

        var width = Math.Max(320, (int)Math.Round(bounds.Width));
        var height = Math.Max(240, (int)Math.Round(bounds.Height));
        try
        {
            var directory = Path.GetDirectoryName(shotPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
            bitmap.Render(window);
            bitmap.Save(shotPath, PngBitmapEncoderOptions.Default);
            Console.WriteLine("RB-SHOT path=" + shotPath + " " + width + "x" + height);
        }
        catch (Exception ex)
        {
            Console.WriteLine("RB-SHOT_FAIL=" + ex.GetType().Name + ":" + ex.Message);
        }

        Console.WriteLine("RB-DONE");
        desktop.Shutdown(0);
    }

    private static string F(double value) => value.ToString("F1", CultureInfo.InvariantCulture);

    private static string BackgroundHex(Control control)
    {
        IBrush? brush = control switch
        {
            Border border => border.Background,
            Button button => button.Background,
            _ => null,
        };

        return brush?.ToString() ?? "-";
    }
}
