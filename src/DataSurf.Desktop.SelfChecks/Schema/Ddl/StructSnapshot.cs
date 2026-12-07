using Avalonia;
using Avalonia.Media.Imaging;

namespace DataSurf.Desktop.SelfChecks.Schema.Ddl;

/// <summary>STRUCT-TOOLS 无人值守截图：离屏渲染视觉到 artifacts\ui-struct 目录。</summary>
internal static class StructSnapshot
{
    private const string Root = @"C:\ds-wt-struct-tools\artifacts\ui-struct";

    /// <summary>渲染指定视觉到 PNG；文件名即场景名。浅色跑自动加 -light 后缀。返回落地路径。</summary>
    public static string Capture(Visual visual, string name, int width = 920, int height = 620)
    {
        Directory.CreateDirectory(Root);
        var suffix = Environment.GetEnvironmentVariable("DS_THEME")?.Equals("light", StringComparison.OrdinalIgnoreCase) == true
            ? "-light"
            : string.Empty;
        var path = Path.Combine(Root, name + suffix + ".png");

        var size = new PixelSize(width, height);
        using var bitmap = new RenderTargetBitmap(size, new Vector(96, 96));
        bitmap.Render(visual);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
        return path;
    }
}
