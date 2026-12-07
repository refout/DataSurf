using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Windows;

/// <summary>一次性的确认窗口：只在需要人看清一段内容再决定时使用。</summary>
internal sealed class ConfirmWindow : Window
{
    private ConfirmWindow(string title, string headline, string detail, string? note, string confirmText)
    {
        note ??= Ui.T("Confirm Host Note");
        confirmText = string.IsNullOrWhiteSpace(confirmText) ? Ui.T("Confirm and Record") : confirmText;
        Title = title;
        Width = 520;
        Height = 260;
        CanResize = false;
        TransientMaterial.Apply(this);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var cancel = new Button { Content = Ui.T("Cancel"), IsCancel = true, MinWidth = 88, Height = 32 };
        var confirm = new Button { Content = confirmText, IsDefault = true, MinWidth = 104, Height = 32 };
        cancel.Click += (_, _) => Close(false);
        confirm.Click += (_, _) => Close(true);

        var children = new List<Control>
        {
            new TextBlock { Text = headline, FontSize = 13, Foreground = Palette.TextStrong, TextWrapping = TextWrapping.Wrap },
            new Border
            {
                Background = Palette.SurfaceAlt,
                BorderBrush = Palette.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8),
                Child = new SelectableTextBlock
                {
                    Text = detail,
                    FontFamily = FontFamily.Parse(Palette.MonoFont),
                    FontSize = 12,
                    Foreground = Palette.Text,
                    TextWrapping = TextWrapping.Wrap,
                },
            },
        };
        var resolvedNote = note;
        children.Add(new TextBlock
        {
            Text = resolvedNote,
            FontSize = 11,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
        });

        children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { cancel, confirm },
        });

        var content = new StackPanel
        {
            Margin = new Thickness(16, 12, 16, 12),
            Spacing = 12,
        };
        foreach (var child in children)
        {
            content.Children.Add(child);
        }

        Content = new Border { Background = Palette.Surface, Child = content };
    }

    /// <summary>弹出确认框；<paramref name="note"/> 为空时沿用已知主机记录的默认提示。</summary>
    public static Task<bool> ShowAsync(
        Window owner,
        string title,
        string headline,
        string detail,
        string? note = null,
        string? confirmText = null) =>
        new ConfirmWindow(title, headline, detail, note, confirmText ?? string.Empty).ShowDialog<bool>(owner);

    /// <summary>自检截图用：直接构造确认框，不走模态等待。</summary>
    internal static ConfirmWindow Create(
        string title,
        string headline,
        string detail,
        string? note = null,
        string? confirmText = null) =>
        new(title, headline, detail, note, confirmText ?? string.Empty);
}
