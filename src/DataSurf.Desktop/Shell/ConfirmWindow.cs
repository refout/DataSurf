using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Shell;
/// <summary>一次性的确认窗口：只在需要人看清一段内容再决定时使用。</summary>
internal sealed class ConfirmWindow : Window
{
    private ConfirmWindow(string title, string headline, string detail)
    {
        Title = title;
        Width = 520;
        Height = 260;
        CanResize = false;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 88 };
        var confirm = new Button { Content = "确认并记录", IsDefault = true, MinWidth = 104 };
        cancel.Click += (_, _) => Close(false);
        confirm.Click += (_, _) => Close(true);

        Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = headline, FontSize = 13, Foreground = Palette.TextStrong, TextWrapping = TextWrapping.Wrap },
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
                    },
                },
                new TextBlock
                {
                    Text = "确认后会写入已知主机记录；指纹变化时一律拒绝连接。",
                    FontSize = 11,
                    Foreground = Palette.Muted,
                    TextWrapping = TextWrapping.Wrap,
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { cancel, confirm },
                },
            },
        };
    }

    public static Task<bool> ShowAsync(Window owner, string title, string headline, string detail) =>
        new ConfirmWindow(title, headline, detail).ShowDialog<bool>(owner);
}
