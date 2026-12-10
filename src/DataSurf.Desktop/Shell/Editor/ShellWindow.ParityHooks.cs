using System.Globalization;
using Avalonia.Controls;
using Avalonia.Media;
using DataSurf.Desktop.Editors.Gutter;

namespace DataSurf.Desktop.Shell.Chrome;

internal sealed partial class ShellWindow
{
    /// <summary>
    /// PARITY 取证回读：编辑器行号栏、当前行高亮、光标颜色、折叠数量、行号栏宽度、缩进参考线与折叠标记三态画刷/尺寸。
    /// 只读产品编辑器既有状态，不替它开/关功能。
    /// </summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string ParityEditorStateForTest()
    {
        var textArea = _editor.TextArea;
        var gutterWidth = 0.0;
        var marginCount = 0;
        var marginParts = new List<string>();
        foreach (var margin in textArea.LeftMargins)
        {
            marginCount += 1;
            gutterWidth += margin.DesiredSize.Width;
            marginParts.Add(
                $"{margin.GetType().Name}:{margin.DesiredSize.Width.ToString("F1", CultureInfo.InvariantCulture)}");
        }

        var guide = textArea.TextView.BackgroundRenderers.OfType<EditorIndentGuideRenderer>().FirstOrDefault();
        var guideAttached = guide is not null ? 1 : 0;

        var foldMargin = textArea.LeftMargins.OfType<CompactFoldingMargin>().FirstOrDefault();
        var foldMarkers = foldMargin?.MarkersForTest.ToList() ?? new List<Control>();
        var firstMarker = foldMarkers.FirstOrDefault();
        var markerBounds = firstMarker is null
            ? "none"
            : $"{firstMarker.Bounds.Width.ToString("F1", CultureInfo.InvariantCulture)}x{firstMarker.Bounds.Height.ToString("F1", CultureInfo.InvariantCulture)}";

        return string.Join(
            "\n",
            [
                $"lineCount={_editor.Document.LineCount}",
                $"showLineNumbers={_editor.ShowLineNumbers}",
                $"marginCount={marginCount}",
                $"gutterWidth={gutterWidth.ToString("F1", CultureInfo.InvariantCulture)}",
                $"margins={string.Join(";", marginParts)}",
                $"gutterBackground={BrushHex(Palette.GutterBackground)}",
                $"currentLineHighlight={_editor.Options.HighlightCurrentLine}",
                $"currentLineBackground={BrushHex(textArea.TextView.CurrentLineBackground)}",
                $"viewBackground={BrushHex(_editor.Background)}",
                $"caretColor={BrushHex(textArea.Caret.CaretBrush)}",
                $"foldingCount={EditorFoldingCountForTest}",
                $"foldMarkerCount={foldMarkers.Count}",
                $"foldMarkerBrush={BrushHex(foldMargin?.FoldingMarkerBrush)}",
                $"foldMarkerBackground={BrushHex(foldMargin?.FoldingMarkerBackgroundBrush)}",
                $"foldHoverBrush={BrushHex(foldMargin?.SelectedFoldingMarkerBrush)}",
                $"foldHoverBackground={BrushHex(foldMargin?.SelectedFoldingMarkerBackgroundBrush)}",
                $"foldMarkerBounds={markerBounds}",
                $"indentGuides={guideAttached}",
                $"guideBrush={BrushHex(Palette.IndentGuide)}",
            ]);
    }

    private static string BrushHex(IBrush? brush) =>
        brush is SolidColorBrush solid
            ? $"#{solid.Color.R:X2}{solid.Color.G:X2}{solid.Color.B:X2}"
            : "none";
}
