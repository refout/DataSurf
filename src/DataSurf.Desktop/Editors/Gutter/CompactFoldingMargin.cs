using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Folding;

namespace DataSurf.Desktop.Editors.Gutter;

/// <summary>
/// 紧凑折叠边栏：AvaloniaEdit 默认按字号等比算折叠列宽（4/3 × 字号），偏宽；
/// 这里收敛到 <see cref="Tokens.EditorFoldingMarginWidth"/> 固定槽位，折叠标记仍在槽位内居中，
/// 并自铺 <see cref="Palette.GutterBackground"/> 底色（库边栏基类未提供 Background 属性）。
/// </summary>
internal sealed class CompactFoldingMargin : FoldingMargin
{
    protected override Size MeasureOverride(Size availableSize) =>
        new(Tokens.EditorFoldingMarginWidth, 0);

    public override void Render(DrawingContext context)
    {
        context.DrawRectangle(Palette.GutterBackground, null, new Rect(Bounds.Size));
        base.Render(context);
    }
}
