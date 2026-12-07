using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using AvaloniaEdit.Editing;

namespace DataSurf.Desktop.Editors.Gutter;

/// <summary>
/// 行号边栏：AvaloniaEdit 边栏基类未提供 Background 属性，这里在 <see cref="LineNumberMargin"/>
/// 渲染时先铺 <see cref="Palette.GutterBackground"/> 底色，再交回基类画行号；行号字色取
/// <see cref="Palette.RowNumber"/>。
/// </summary>
internal sealed class GutterLineNumberMargin : LineNumberMargin
{
    public GutterLineNumberMargin()
    {
        SetValue(TextBlock.ForegroundProperty, Palette.RowNumber);
    }

    public override void Render(DrawingContext context)
    {
        context.DrawRectangle(Palette.GutterBackground, null, new Rect(Bounds.Size));
        base.Render(context);
    }
}
