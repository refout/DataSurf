using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Schema.Windows;
/// <summary>删除 schema/表前的确认。红字写出对象全名，避免点错。</summary>
internal sealed class DropConfirmWindow : Window
{
    private DropConfirmWindow(string title, string headline, string objectName, string detail)
    {
        Title = title;
        Width = 480;
        Height = 250;
        CanResize = false;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 80 };
        var drop = new Button { Content = "删除", MinWidth = 80, Foreground = Palette.Error };
        cancel.Click += (_, _) => Close(false);
        drop.Click += (_, _) => Close(true);

        Content = new StackPanel
        {
            Margin = new Thickness(20, 18),
            Spacing = 10,
            Children =
            {
                new TextBlock
                {
                    Text = headline,
                    FontSize = 13,
                    Foreground = Palette.TextStrong,
                    TextWrapping = TextWrapping.Wrap,
                },
                new Border
                {
                    Background = Palette.SurfaceAlt,
                    BorderBrush = Palette.Border,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(10, 8),
                    Child = new SelectableTextBlock
                    {
                        Text = objectName,
                        FontFamily = FontFamily.Parse(Palette.MonoFont),
                        FontSize = 13,
                        Foreground = Palette.Error,
                        TextWrapping = TextWrapping.Wrap,
                    },
                },
                new TextBlock
                {
                    Text = detail,
                    FontSize = 11,
                    Foreground = Palette.Muted,
                    TextWrapping = TextWrapping.Wrap,
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 8, 0, 0),
                    Children = { cancel, drop },
                },
            },
        };
    }

    public static Task<bool> ShowAsync(Window owner, string title, string headline, string objectName, string detail) =>
        new DropConfirmWindow(title, headline, objectName, detail).ShowDialog<bool>(owner);
}
