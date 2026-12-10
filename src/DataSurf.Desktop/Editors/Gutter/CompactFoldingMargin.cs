using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using AvaloniaEdit.Folding;

namespace DataSurf.Desktop.Editors.Gutter;

/// <summary>
/// 紧凑折叠边栏：AvaloniaEdit 默认按字号等比算折叠列宽（4/3 × 字号），偏宽；
/// 这里收敛到 <see cref="Tokens.EditorFoldingMarginWidth"/> 固定槽位，折叠标记仍在槽位内居中，
/// 并自铺 <see cref="Palette.GutterBackground"/> 底色（库边栏基类未提供 Background 属性）。
/// 标记三态画刷全部取自 <see cref="Palette"/>：常态框线 <see cref="Palette.Muted"/>，常态底
/// <see cref="Palette.GutterBackground"/>；悬停框线与字形笔 <see cref="Palette.TextStrong"/>，
/// 悬停底 <see cref="Palette.RowHover"/>，不自创色值。
/// </summary>
internal sealed class CompactFoldingMargin : FoldingMargin
{
    public CompactFoldingMargin()
    {
        FoldingMarkerBrush = Palette.Muted;
        FoldingMarkerBackgroundBrush = Palette.GutterBackground;
        SelectedFoldingMarkerBrush = Palette.TextStrong;
        SelectedFoldingMarkerBackgroundBrush = Palette.RowHover;
    }

    /// <summary>自检回读：当前挂到边栏上的折叠标记（命中区即各标记 <see cref="Control.Bounds"/>）。</summary>
    internal IReadOnlyList<Control> MarkersForTest => VisualChildren.OfType<Control>().ToList();

    protected override Size MeasureOverride(Size availableSize) =>
        new(Tokens.EditorFoldingMarginWidth, 0);

    public override void Render(DrawingContext context)
    {
        context.DrawRectangle(Palette.GutterBackground, null, new Rect(Bounds.Size));
        base.Render(context);
    }
}
