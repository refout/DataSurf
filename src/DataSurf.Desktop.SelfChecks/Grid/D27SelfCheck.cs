using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.SelfChecks.Grid;

/// <summary>
/// D27 离屏实拍：「更改显示类型」子菜单与本地筛选器变体面板。
/// 门控 <c>DS_UI_D27=1</c>；两张图路径分别取 <c>DS_UI_D27_TYPE_SHOT</c> 与 <c>DS_UI_D27_FILTER_SHOT</c>。
/// 样本结果离线构造，不连库；面板/菜单内容均由真实网格目录与既有筛选链渲染。
/// </summary>
internal static class D27SelfCheck
{
    private static readonly Guid SampleGuid = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e");

    internal static async Task RunAsync(ShellWindow window)
    {
        if (Environment.GetEnvironmentVariable("DS_UI_D27") != "1")
        {
            return;
        }

        var typeShot = Environment.GetEnvironmentVariable("DS_UI_D27_TYPE_SHOT");
        var filterShot = Environment.GetEnvironmentVariable("DS_UI_D27_FILTER_SHOT");
        if (string.IsNullOrWhiteSpace(typeShot) && string.IsNullOrWhiteSpace(filterShot))
        {
            return;
        }

        try
        {
            var grid = new ResultGridView();
            var host = new Window
            {
                Width = 900,
                Height = 600,
                Content = grid,
            };
            host.Show();
            grid.SetResult(Sample());
            await Task.Delay(200);
            host.Measure(new Size(900, 600));
            host.Arrange(new Rect(0, 0, 900, 600));

            if (!string.IsNullOrWhiteSpace(typeShot))
            {
                var menu = grid.DebugDisplayTypeMenu(1);
                await CaptureControlAsync(menu, typeShot, 320, 200);
            }

            if (!string.IsNullOrWhiteSpace(filterShot))
            {
                var panel = grid.DebugFilterPanel(3);
                await CaptureControlAsync(panel, filterShot, 320, 420);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("D27_SHOT_FAIL=" + ex.GetType().Name + ":" + ex.Message);
        }
    }

    private static async Task CaptureControlAsync(Control control, string shot, int width, int height)
    {
        var shotWindow = new Window
        {
            Width = width,
            Height = height,
            Content = control,
            Padding = new Thickness(0),
        };
        shotWindow.Show();
        await Task.Delay(200);
        shotWindow.Measure(new Size(width, height));
        shotWindow.Arrange(new Rect(0, 0, width, height));

        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        bitmap.Render(shotWindow);
        bitmap.Save(shot, PngBitmapEncoderOptions.Default);
        Console.WriteLine("SHOT=" + shot + " " + width + "x" + height + " d27");
        shotWindow.Close();
    }

    private static QueryResult Sample() => new(
        new[]
        {
            new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true),
            new ColumnInfo("payload", "bytea", true, 1),
            new ColumnInfo("uid", "uuid", true, 2),
            new ColumnInfo("name", "text", true, 3),
        },
        new List<object?[]>
        {
            new object?[] { 1L, new byte[] { 1, 2, 3, 4 }, SampleGuid, "apple" },
            new object?[] { 2L, new byte[] { 255, 255 }, SampleGuid, "apricot" },
            new object?[] { 3L, new byte[] { 9, 9, 9 }, SampleGuid, "banana" },
        },
        3,
        TimeSpan.Zero,
        null);
}
