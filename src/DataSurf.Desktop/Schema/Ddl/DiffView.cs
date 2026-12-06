using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Ddl;

/// <summary>
/// DDL 行级差异展示：相同行走正文，左侧独有标红，右侧独有标绿。
/// 只渲染 <see cref="SchemaDdlDiff"/> 算出的行，不自己做比较。
/// </summary>
internal sealed class DiffView : Border
{
    public DiffView(IReadOnlyList<DiffLine> lines)
    {
        Background = Palette.Background;
        BorderBrush = Palette.Border;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(4);

        var panel = new StackPanel { Margin = new Thickness(8, 6) };
        foreach (var line in lines)
        {
            panel.Children.Add(new TextBlock
            {
                FontFamily = FontFamily.Parse(Palette.MonoFont),
                FontSize = 12,
                Text = Prefix(line.Side) + line.Text,
                Foreground = ColorFor(line.Side),
                TextWrapping = TextWrapping.NoWrap,
            });
        }

        Child = new ScrollViewer { Content = panel };
    }

    private static string Prefix(string side) => side switch
    {
        "left" => "- ",
        "right" => "+ ",
        _ => "  ",
    };

    private static IBrush ColorFor(string side) => side switch
    {
        "left" => Palette.Error,
        "right" => Palette.Success,
        _ => Palette.Code,
    };
}
