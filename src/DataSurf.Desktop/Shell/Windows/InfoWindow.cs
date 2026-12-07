using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Windows;
/// <summary>
/// 只读说明窗：快捷键、版本信息这类不需要编辑的内容走这里。
/// 主菜单的“帮助”项用它，避免为了两段文字再造两个专用窗口。
/// </summary>
internal sealed class InfoWindow : Window
{
    public InfoWindow(string title, string headline, string detail)
    {
        Title = title;
        Width = 560;
        Height = 380;
        MinWidth = 420;
        MinHeight = 260;
        TransientMaterial.Apply(this);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var close = new Button
        {
            Content = Ui.T("Close"),
            IsDefault = true,
            MinWidth = 88,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        close.Click += (_, _) => Close();

        var body = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new TextBlock
                {
                    Text = headline,
                    FontSize = 16,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = Palette.TextStrong,
                },
                new Border
                {
                    Background = Palette.SurfaceAlt,
                    BorderBrush = Palette.Border,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(12, 10),
                    Child = new ScrollViewer
                    {
                        Content = new SelectableTextBlock
                        {
                            Text = detail,
                            FontFamily = FontFamily.Parse(Palette.MonoFont),
                            FontSize = 12,
                            Foreground = Palette.Text,
                            TextWrapping = TextWrapping.Wrap,
                        },
                    },
                },
            },
        };

        var root = new DockPanel { Margin = new Thickness(20, 16, 20, 16), Background = Palette.Surface };
        DockPanel.SetDock(close, Dock.Bottom);
        close.Margin = new Thickness(0, 12, 0, 0);
        root.Children.Add(close);
        root.Children.Add(body);
        Content = root;
    }
}
