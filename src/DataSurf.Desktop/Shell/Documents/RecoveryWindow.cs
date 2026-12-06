using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Shell.Documents;
/// <summary>启动时的恢复询问：恢复上次未保存的查询，或丢弃。</summary>
internal sealed class RecoveryWindow : Window
{
    private RecoveryWindow(string headline, string detail)
    {
        Title = "恢复上次会话";
        Width = 520;
        Height = 260;
        CanResize = false;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var discard = new Button { Content = "丢弃", MinWidth = 88 };
        var restore = new Button { Content = "恢复", IsDefault = true, MinWidth = 88 };
        discard.Click += (_, _) => Close(false);
        restore.Click += (_, _) => Close(true);

        Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 12,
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
                        Text = detail,
                        FontFamily = FontFamily.Parse(Palette.MonoFont),
                        FontSize = 12,
                        Foreground = Palette.Text,
                        TextWrapping = TextWrapping.Wrap,
                        MaxHeight = 110,
                    },
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { discard, restore },
                },
            },
        };
    }

    public static Task<bool> ShowAsync(Window owner, string headline, string detail) =>
        new RecoveryWindow(headline, detail).ShowDialog<bool>(owner);
}
