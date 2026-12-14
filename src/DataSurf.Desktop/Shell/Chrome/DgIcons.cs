using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using DataSurf.Core;
using Path = Avalonia.Controls.Shapes.Path;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// DataGrip 原生几百个图标里，有五个语义在 Fluent System Icons 找不到对应（内省级别、标记色、
/// 变更集预览、转储对话框、作用域切换）。这五个不再拿字符或近似字形凑，直接按 DataGrip
/// 2026.3 安装包里的 SVG 原始路径重绘（资源头写明 Apache-2.0），坐标沿用 16×16 viewBox，
/// 颜色换成本项目 <see cref="Palette"/> 的角色色，主题切换时跟着变色。
/// </summary>
internal static partial class DgIcons
{
    /// <summary>内省级别图标：自动 / 1 / 2 / 3 级，继承态压淡一档。</summary>
    public static Control Level(IntrospectionLevel level, bool inherited = false, double boxSize = 16)
    {
        var canvas = Box(boxSize);
        var inheritedShape = inherited || level == IntrospectionLevel.Inherited;
        var shape = level == IntrospectionLevel.Inherited ? IntrospectionLevel.Level2 : level;
        var brush = inheritedShape ? Palette.Faint : Palette.Muted;
        // DataGrip 的 12×16 级别条在图标框里居中，这里把 x 整体右移 2。
        switch (shape)
        {
            case IntrospectionLevel.Auto:
                canvas.Children.Add(Stroke("M9 2.5H11C11.8284 2.5 12.5 3.17157 12.5 4V12C12.5 12.8284 11.8284 13.5 11 13.5H9C8.17157 13.5 7.5 12.8284 7.5 12V4C7.5 3.17157 8.17157 2.5 9 2.5Z", Palette.Faint));
                canvas.Children.Add(Dot(10, 5, Palette.Faint));
                canvas.Children.Add(Dot(10, 8, Palette.Faint));
                canvas.Children.Add(Dot(10, 11, Palette.Faint));
                break;
            case IntrospectionLevel.Level1:
                canvas.Children.Add(Fill("M7 3H5C4.44772 3 4 3.44772 4 4V12C4 12.5523 4.44772 13 5 13H7C7.55228 13 8 12.5523 8 12V4C8 3.44772 7.55228 3 7 3ZM5 2C3.89543 2 3 2.89543 3 4V12C3 13.1046 3.89543 14 5 14H7C8.10457 14 9 13.1046 9 12V4C9 2.89543 8.10457 2 7 2H5Z", brush, x: 2, y: 0));
                break;
            case IntrospectionLevel.Level2:
                canvas.Children.Add(Fill("M7 3H5C4.44772 3 4 3.44772 4 4V12C4 12.5523 4.44772 13 5 13H7C7.55228 13 8 12.5523 8 12V4C8 3.44772 7.55228 3 7 3ZM5 2C3.89543 2 3 2.89543 3 4V12C3 13.1046 3.89543 14 5 14H7C8.10457 14 9 13.1046 9 12V4C9 2.89543 8.10457 2 7 2H5Z", brush, x: 2, y: 0));
                canvas.Children.Add(Fill("M3 8H9V12C9 13.1046 8.10457 14 7 14H5C3.89543 14 3 13.1046 3 12V8Z", brush, x: 2, y: 0));
                break;
            case IntrospectionLevel.Level3:
                canvas.Children.Add(Fill("M3 4C3 2.89543 3.89543 2 5 2H7C8.10457 2 9 2.89543 9 4V12C9 13.1046 8.10457 14 7 14H5C3.89543 14 3 13.1046 3 12V4Z", brush, x: 2, y: 0));
                break;
            default:
                canvas.Children.Add(Dot(10, 8, brush));
                break;
        }

        return canvas;
    }

    /// <summary>变更集预览：DataGrip <c>icons/previewChanges.svg</c> 的眼睛 + 绿色上箭头。</summary>
    public static Control PreviewChanges(double boxSize = 16)
    {
        var canvas = Box(boxSize);
        canvas.Children.Add(Fill(
            "M1 8C2.10091 5.07333 4.81818 3 8 3C11.1818 3 13.8991 5.07333 15 8C14.8585 8.37617 14.6903 8.73824 14.4978 9.08362L12 6.58579L11.4038 7.18202C11.0351 5.64417 9.65036 4.5 8 4.5C6.068 4.5 4.5 6.068 4.5 8C4.5 9.65036 5.64417 11.0351 7.18202 11.4038L5.89818 12.6876C3.65691 12.0042 1.84844 10.2555 1 8Z",
            Palette.Muted));
        canvas.Children.Add(Fill("M8 6C6.89333 6 6 6.89333 6 8C6 9.10667 6.89333 10 8 10C9.10667 10 10 9.10667 10 8C10 6.89333 9.10667 6 8 6Z", Palette.Muted));
        canvas.Children.Add(Fill("M10.5 12H8L12 8L16 12H13.5V16H10.5V12Z", Palette.Success));
        return canvas;
    }

    /// <summary>转储对话框：DataGrip <c>ShowDumpDialogAction</c> 挂的是 <c>AllIcons.Actions.Execute</c> 绿三角。</summary>
    public static Control DumpDialog(double boxSize = 16)
    {
        var canvas = Box(boxSize);
        canvas.Children.Add(Fill("M4 2L14 8L4 14Z", Palette.Success));
        return canvas;
    }

    /// <summary>作用域切换：DataGrip <c>DataSourceScopeAction</c> 用新 UI 的 export / import 形制。</summary>
    public static Control ScopeSwitch(bool toExport, double boxSize = 16)
    {
        var canvas = Box(boxSize);
        canvas.Children.Add(Fill(
            toExport
                ? "M13.9621 2.30861C13.938 2.25051 13.9026 2.19602 13.8557 2.14857C13.8543 2.14715 13.8528 2.14574 13.8514 2.14433C13.7611 2.05509 13.637 2 13.5 2H13.4999H9.5C9.22386 2 9 2.22386 9 2.5C9 2.77614 9.22386 3 9.5 3H12.2929L7.14645 8.14645C6.95118 8.34171 6.95118 8.65829 7.14645 8.85355C7.34171 9.04882 7.65829 9.04882 7.85355 8.85355L13 3.70711V6.5C13 6.77614 13.2239 7 13.5 7C13.7761 7 14 6.77614 14 6.5V2.50035C14 2.49923 14 2.49812 14 2.497C13.9996 2.43287 13.987 2.3688 13.9621 2.30861Z"
                : "M7.03794 8.69139C7.06198 8.74949 7.09744 8.80398 7.14433 8.85143C7.14574 8.85285 7.14715 8.85426 7.14857 8.85567C7.23888 8.94491 7.36301 9 7.5 9H7.50009H11.5C11.7761 9 12 8.77614 12 8.5C12 8.22386 11.7761 8 11.5 8H8.70711L13.8536 2.85355C14.0488 2.65829 14.0488 2.34171 13.8536 2.14645C13.6583 1.95118 13.3417 1.95118 13.1464 2.14645L8 7.29289V4.5C8 4.22386 7.77614 4 7.5 4C7.22386 4 7 4.22386 7 4.5V8.49965C7 8.50077 7 8.50188 7.00001 8.503C7.00039 8.56713 7.01303 8.6312 7.03794 8.69139Z",
            Palette.Muted));
        canvas.Children.Add(Stroke("M2.5 4.5V12C2.5 12.8284 3.17157 13.5 4 13.5H11.5", Palette.Muted));
        return canvas;
    }

    /// <summary>标记色：DataGrip <c>ColorSelectionItem.getIcon(color)</c> 是按颜色填充的色块，不是字形。</summary>
    public static Control ColorSwatch(Color color, double boxSize = 16)
    {
        var canvas = Box(boxSize);
        var rect = new Rectangle
        {
            Width = 12,
            Height = 12,
            RadiusX = 2,
            RadiusY = 2,
            Fill = new SolidColorBrush(color),
            Stroke = Palette.Border,
            StrokeThickness = 1,
        };
        Canvas.SetLeft(rect, 2);
        Canvas.SetTop(rect, 2);
        canvas.Children.Add(rect);
        return canvas;
    }

    private static Canvas Box(double boxSize) => new()
    {
        Width = boxSize,
        Height = boxSize,
        IsHitTestVisible = false,
    };

    private static Path Fill(string data, IBrush brush, double x = 0, double y = 0) => Position(
        new Path { Data = Geometry.Parse(data), Fill = brush }, x, y);

    private static Path Stroke(string data, IBrush brush, double x = 0, double y = 0) => Position(
        new Path
        {
            Data = Geometry.Parse(data),
            Fill = brush,
            Stroke = brush,
            StrokeThickness = 1,
        }, x, y);

    private static Path Position(Path path, double x, double y)
    {
        if (x != 0)
        {
            Canvas.SetLeft(path, x);
        }

        if (y != 0)
        {
            Canvas.SetTop(path, y);
        }

        return path;
    }

    private static Ellipse Dot(double cx, double cy, IBrush brush)
    {
        var dot = new Ellipse { Width = 2, Height = 2, Fill = brush };
        Canvas.SetLeft(dot, cx - 1);
        Canvas.SetTop(dot, cy - 1);
        return dot;
    }
}
