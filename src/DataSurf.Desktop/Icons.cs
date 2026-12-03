using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Controls;
using ShapePath = Avalonia.Controls.Shapes.Path;
using Avalonia.Media;

namespace DataSurf.Desktop;

/// <summary>
/// 线性图标集，路径取自 Lucide（ISC 许可），24×24 网格、1.4px 描边。
/// 用内联几何而不是图标字体：AOT 下不依赖字体回退，单文件也不用附带字体资源，
/// 颜色跟随 Foreground 传进来的画刷，深色主题不用另做一套。
/// </summary>
internal static class Icons
{
    private static readonly Dictionary<string, string> Data = new(StringComparer.Ordinal)
    {
        ["play"] = "M6 3.5 21 12 6 20.5z",
        ["stop"] = "M7 7h10v10H7z",
        ["plug"] = "M12 22v-4M9 8V2M15 8V2M18 8v3a6 6 0 0 1-12 0V8z",
        ["unplug"] = "M18.36 6.64a9 9 0 1 1-12.73 0M12 2v10",
        ["database"] = "M12 8c4.4 0 8-1.3 8-3s-3.6-3-8-3-8 1.3-8 3 3.6 3 8 3zM4 5v14c0 1.7 3.6 3 8 3s8-1.3 8-3V5M4 12c0 1.7 3.6 3 8 3s8-1.3 8-3",
        ["table"] = "M3 5h18v14H3zM3 10h18M9 10v9M15 10v9",
        ["view"] = "M3 5h18v14H3zM3 10h18",
        ["folder"] = "M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z",
        ["column"] = "M4 4h4v16H4zM10 4h4v16h-4zM16 4h4v16h-4z",
        ["refresh"] = "M20.5 12a8.5 8.5 0 1 1-2.8-6.3M21 4v5h-5",
        ["plus"] = "M12 5v14M5 12h14",
        ["close"] = "M6 6l12 12M18 6 6 18",
        ["search"] = "M11 19a8 8 0 1 0 0-16 8 8 0 0 0 0 16zM21 21l-4.3-4.3",
        ["terminal"] = "M4 17l6-6-6-6M12 19h8",
        ["download"] = "M12 3v12M7 10l5 5 5-5M5 21h14",
        ["filter"] = "M3 5h18l-7 8v6l-4 2v-8z",
        ["settings"] = "M4 7h16M4 12h16M4 17h16M8 4v6M15 9v6M10 14v6",
        ["history"] = "M3 12a9 9 0 1 0 2.6-6.4M3 3v6h6M12 8v4.5l3 2",
        ["chevron-right"] = "M9 5l7 7-7 7",
        ["chevron-down"] = "M5 9l7 7 7-7",
        ["activity"] = "M3 12h4l3-8 4 16 3-8h4",
        ["file-text"] = "M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8zM14 3v5h5M9 13h6M9 17h4",
        ["users"] = "M16 20v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2M9 10a4 4 0 1 0 0-8 4 4 0 0 0 0 8zM22 20v-2a4 4 0 0 0-3-3.9M16 3.1a4 4 0 0 1 0 7.8",
        ["lock"] = "M5 11h14v10H5zM8 11V7a4 4 0 0 1 8 0v4",
        ["dot"] = "M12 17a5 5 0 1 0 0-10 5 5 0 0 0 0 10z",
        ["check"] = "M4 12.5l5 5L20 6.5",
        ["undo"] = "M9 14l-5-5 5-5M4 9h10.5a5.5 5.5 0 0 1 0 11H10",
        ["align"] = "M4 6h16M4 11h10M4 16h13M4 21h7",
        ["sort-up"] = "M8 18V6M4.5 9.5L8 6l3.5 3.5M14 7h6M14 12h4M14 17h2",
        ["sort-down"] = "M8 6v12M4.5 14.5L8 18l3.5-3.5M14 17h6M14 12h4M14 7h2",
        ["columns"] = "M3 5h18v14H3zM9 5v14M15 5v14",
    };

    private static readonly ConcurrentDictionary<string, Geometry> Cache = new(StringComparer.Ordinal);

    public static Geometry GeometryOf(string name) =>
        Cache.GetOrAdd(name, static key => Avalonia.Media.Geometry.Parse(Data[key]));

    /// <summary>
    /// 取一个图标控件。所有图标都画在同一个 24×24 网格里再整体缩放，
    /// 而不是把各自的可见包围盒拉伸到 16——后者会让窄图标（播放三角）显大、
    /// 宽图标显小，同一行图标的中心和笔画重量全对不上。
    /// </summary>
    public static Control View(string name, double size = 16, IBrush? brush = null, double thickness = 1.6) =>
        new IconView(GeometryOf(name), size, brush ?? Palette.Muted, thickness);

    /// <summary>
    /// 实心图标。DataGrip 的执行键是一枚填满的三角，描边版在 16px 下只剩一个空框，
    /// 描边和填充不能共用同一份画法。
    /// </summary>
    public static Control Solid(string name, double size = 16, IBrush? brush = null) =>
        new IconView(GeometryOf(name), size, brush ?? Palette.Muted, 0) { Filled = true };
}

/// <summary>
/// 一个图标。几何体保留 Lucide 的 24 网格坐标，绘制前整体缩放到目标尺寸，
/// 描边厚度按比例折回去，所以 16 号图标无论什么形状都是同一条 1.6px 的线。
/// </summary>
internal sealed class IconView : Control
{
    private readonly Geometry _geometry;
    private readonly IBrush _brush;
    private readonly IPen? _pen;
    private readonly double _scale;

    public IconView(Geometry geometry, double size, IBrush brush, double thickness)
    {
        // 把墨迹的几何中心挪到 24 网格的 (12,12)：Lucide 各图标的留白不对称，
        // 不归一化的话，同一行图标的中心会差 1~2px，看上去就是“没对齐”。
        var bounds = geometry.Bounds;
        var centered = geometry.Clone();
        centered.Transform = new TranslateTransform(12 - bounds.Center.X, 12 - bounds.Center.Y);
        _geometry = centered;
        _brush = brush;
        _scale = size / 24.0;
        _pen = thickness <= 0
            ? null
            : new Pen(brush, thickness / _scale, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);

        Width = size;
        Height = size;
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        IsHitTestVisible = false;
    }

    /// <summary>实心图标：只填充，不描边。</summary>
    public bool Filled { get; init; }

    public override void Render(DrawingContext context)
    {
        using var state = context.PushTransform(Matrix.CreateScale(_scale, _scale));
        context.DrawGeometry(Filled ? _brush : null, _pen, _geometry);
    }
}
