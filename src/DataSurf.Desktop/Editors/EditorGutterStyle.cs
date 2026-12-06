using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;

namespace DataSurf.Desktop.Editors;
/// <summary>
/// AvaloniaEdit 行号栏右侧的分隔线默认用硬编码 Gray，深色主题下会突兀。
/// 改成主题里的次级文字色并压低透明度，和面板分隔线保持同一套灰阶。
/// </summary>
internal static class EditorGutterStyle
{
    public static void Attach(TextEditor editor)
    {
        editor.AttachedToVisualTree += (_, _) =>
            Dispatcher.UIThread.Post(() => Apply(editor), DispatcherPriority.Loaded);
    }

    public static void Apply(TextEditor editor)
    {
        if (!editor.IsAttachedToVisualTree())
        {
            return;
        }

        foreach (var line in editor.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Line>())
        {
            line.Stroke = Palette.Muted;
            line.StrokeThickness = 1;
            line.Opacity = 0.35;
        }
    }
}
