using Avalonia;
using Avalonia.Media.Imaging;

namespace DataSurf.Desktop.SelfChecks.Shell.Capture;

/// <summary>B13 无人值守截图：把窗口 / 控件离屏渲染成 PNG，落到 artifacts\ui-b13 目录。</summary>
internal static class Tree5bSnapshot
{
    private const string Root = @"C:\ds-wt-b13\artifacts\ui-b13";

    /// <summary>渲染指定视觉到 PNG；文件名即场景名。返回落地绝对路径。</summary>
    public static string Capture(Visual visual, string name, int width = 920, int height = 620)
    {
        Directory.CreateDirectory(Root);
        var path = Path.Combine(Root, name + ".png");

        var size = new PixelSize(width, height);
        using var bitmap = new RenderTargetBitmap(size, new Vector(96, 96));
        bitmap.Render(visual);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
        return path;
    }
}
