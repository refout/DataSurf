using Avalonia.Controls.Shapes;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using AvaloniaEdit.Editing;
using DataSurf.Desktop.Editors.Gutter;

namespace DataSurf.Desktop.Editors;
/// <summary>
/// 编辑器行号栏（gutter）与当前行高亮的样式集中出口：底色、行号字色、分隔线、当前行画刷
/// 全部取自 <see cref="Palette"/> 登记的 token，不在控件里写裸色值。
/// 折叠边栏在安装后由编辑器接线替换为紧凑边栏；行号边栏在这里替换为 gutter 底色版本。
/// </summary>
internal static class EditorGutterStyle
{
    /// <summary>
    /// 挂接样式：当前行画刷与行号边栏在边栏装配后同步替换；分隔线要等视觉树就绪再遍历。
    /// </summary>
    /// <param name="editor">目标编辑器。</param>
    public static void Attach(TextEditor editor)
    {
        editor.TextArea.TextView.CurrentLineBackground = Palette.CurrentLineBackground;
        ReplaceLineNumberMargin(editor);

        editor.AttachedToVisualTree += (_, _) =>
            Dispatcher.UIThread.Post(() => StyleSeparators(editor), DispatcherPriority.Loaded);
    }

    /// <summary>刷新行栏分隔线的颜色与透明度。</summary>
    /// <param name="editor">目标编辑器。</param>
    public static void Apply(TextEditor editor) => StyleSeparators(editor);

    private static void StyleSeparators(TextEditor editor)
    {
        if (!editor.IsAttachedToVisualTree())
        {
            return;
        }

        foreach (var line in editor.GetVisualDescendants().OfType<Line>())
        {
            line.Stroke = Palette.Muted;
            line.StrokeThickness = 1;
            line.Opacity = 0.35;
        }
    }

    /// <summary>把库默认行号边栏换成自铺 gutter 底色的版本，保持原槽位序号。</summary>
    private static void ReplaceLineNumberMargin(TextEditor editor)
    {
        var margins = editor.TextArea.LeftMargins;
        for (var i = 0; i < margins.Count; i++)
        {
            if (margins[i] is LineNumberMargin and not GutterLineNumberMargin)
            {
                margins.RemoveAt(i);
                margins.Insert(i, new GutterLineNumberMargin());
                break;
            }
        }
    }
}
