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

            var width = Math.Max(320, (int)Math.Round(target.Bounds.Width));
            var height = Math.Max(240, (int)Math.Round(target.Bounds.Height));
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
}
