using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace DataSurf.Desktop.Schema.Diagram;

internal sealed partial class DiagramWindow : Window
{
    /// <summary>自检：把当前图像渲成 PNG，并打出统计。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task<string> CaptureForTestAsync(string path)
    {
        // 结构是异步拉的，冷启动时 600ms 可能还没回来；等 Current 落地再截图
        for (var i = 0; i < 40 && Current is null; i++)
        {
            await Task.Delay(150);
        }

        var width = (int)Math.Max(Bounds.Width, 320);
        var height = (int)Math.Max(Bounds.Height, 240);
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        bitmap.Render(this);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
        return "ER_TABLES=" + (Current?.Tables.Count ?? 0) + " ER_EDGES=" + (Current?.Edges.Count ?? 0);
    }

}
