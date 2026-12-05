using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop;

/// <summary>单行输入窗：重命名 schema/表这类只差一个名字的操作走这里。</summary>
internal sealed class PromptWindow : Window
{
    private readonly TextBox _value;

    private PromptWindow(string title, string label, string value, string submit, string? note)
    {
        Title = title;
        Width = 440;
        Height = 190;
        CanResize = false;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _value = new TextBox
        {
            Text = value,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 80 };
        var ok = new Button { Content = submit, IsDefault = true, MinWidth = 80 };
        cancel.Click += (_, _) => Close(null);
        ok.Click += (_, _) =>
        {
            var text = _value.Text?.Trim();
            Close(string.IsNullOrWhiteSpace(text) ? null : text);
        };

        Content = new StackPanel
        {
            Margin = new Thickness(18, 16),
            Spacing = 8,
            Children =
            {
                new TextBlock
                {
                    Text = label,
                    FontSize = 12,
                    Foreground = Palette.Muted,
                },
                _value,
                new TextBlock
                {
                    Text = note ?? "只改名称，不会复制或移动对象。",
                    FontSize = 11,
                    Foreground = Palette.Faint,
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 10, 0, 0),
                    Children = { cancel, ok },
                },
            },
        };

        Opened += (_, _) =>
        {
            _value.Focus();
            _value.SelectAll();
        };
    }

    public static Task<string?> ShowAsync(
        Window owner,
        string title,
        string label,
        string value,
        string submit = "确定",
        string? note = null) =>
        new PromptWindow(title, label, value, submit, note).ShowDialog<string?>(owner);
}
