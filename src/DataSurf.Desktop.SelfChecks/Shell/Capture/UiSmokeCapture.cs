using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace DataSurf.Desktop.SelfChecks.Shell.Capture;

/// <summary>
/// UI 冒烟截图辅助：把指定控件渲成 PNG 落到产物目录；渲染失败只记日志，不回抛打断主流程。
/// </summary>
internal static class UiSmokeCapture
{
    /// <summary>渲染 <paramref name="target"/> 到 <paramref name="path"/>，返回落盘路径；失败返回 null。</summary>
    public static string? Png(Control? target, string path, string tag)
    {
        if (target is null)
        {
            return null;
        }

        try
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var bounds = target.Bounds;
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                // 控件还没挂到可视根、没走过布局，Bounds 仍是 0。先按声明尺寸补一次 Measure/Arrange，
                // 否则只按最小画布渲染一棵未布局的子树，落盘出来就是一张空白占位图。
                var layoutSize = ResolveDetachedSize(target);
                target.Measure(layoutSize);
                target.Arrange(new Rect(layoutSize));
                bounds = new Rect(layoutSize);
                Console.WriteLine("SMOKE_SHOT_LAYOUT=" + tag + " " + layoutSize.Width + "x" + layoutSize.Height);
            }

            var width = Math.Max(320, (int)Math.Round(bounds.Width));
            var height = Math.Max(240, (int)Math.Round(bounds.Height));
            using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
            bitmap.Render(target);
            bitmap.Save(path, PngBitmapEncoderOptions.Default);
            Console.WriteLine("SHOT=" + path + " " + width + "x" + height + " " + tag);
            return path;
        }
        catch (Exception ex)
        {
            Console.WriteLine("SMOKE_SHOT_FAIL=" + tag + " " + ex.GetType().Name + ":" + ex.Message);
            return null;
        }
    }

    /// <summary>未布局控件的兜底尺寸：优先声明宽高，其次 DesiredSize，最后回退 880×640。</summary>
    private static Size ResolveDetachedSize(Control target)
    {
        var width = double.IsNaN(target.Width) ? target.DesiredSize.Width : target.Width;
        var height = double.IsNaN(target.Height) ? target.DesiredSize.Height : target.Height;
        if (width <= 0)
        {
            width = 880;
        }

        if (height <= 0)
        {
            height = 640;
        }

        return new Size(Math.Max(width, 320), Math.Max(height, 240));
    }
}
