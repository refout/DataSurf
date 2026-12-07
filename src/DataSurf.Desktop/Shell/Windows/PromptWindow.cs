using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Windows;
/// <summary>单行输入窗：重命名 schema/表这类只差一个名字的操作走这里。</summary>
internal sealed class PromptWindow : Window
{
    private readonly TextBox _value;

    private PromptWindow(string title, string label, string value, string submit, string? note)
    {
        note ??= Ui.T("Rename Note");
        submit = string.IsNullOrWhiteSpace(submit) ? Ui.T("Submit") : submit;
        Title = title;
        Width = 440;
        Height = 190;
        CanResize = false;
        TransientMaterial.Apply(this);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _value = new TextBox
        {
            Text = value,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

        var cancel = new Button { Content = Ui.T("Cancel"), IsCancel = true, MinWidth = 80 };
        var ok = new Button { Content = submit, IsDefault = true, MinWidth = 80 };
        cancel.Click += (_, _) => Close(null);
        ok.Click += (_, _) =>
        {
            var text = _value.Text?.Trim();
            Close(string.IsNullOrWhiteSpace(text) ? null : text);
        };

        var body = new StackPanel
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
                    Text = note,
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

        Content = new Border { Background = Palette.Surface, Child = body };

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
        string? submit = null,
        string? note = null) =>
        new PromptWindow(title, label, value, submit ?? string.Empty, note).ShowDialog<string?>(owner);

    /// <summary>自检截图用：直接构造输入框，不走模态等待。</summary>
    internal static PromptWindow Create(string title, string label, string value, string? submit = null, string? note = null) =>
        new(title, label, value, submit ?? string.Empty, note);
}
