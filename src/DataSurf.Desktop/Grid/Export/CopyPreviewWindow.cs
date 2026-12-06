using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Grid.Export;
/// <summary>复制为语句前先看一眼：列出全部语句，确认后进剪贴板。</summary>
internal sealed class CopyPreviewWindow : Window
{
    private readonly TaskCompletionSource<bool> _result = new();

    public CopyPreviewWindow(IReadOnlyList<string> statements)
    {
        Title = "复制为语句";
        Width = 640;
        Height = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Palette.Background;
        ShowInTaskbar = false;

        var heading = new TextBlock
        {
            Text = statements.Count + " 条语句",
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
        };

        var hint = new TextBlock
        {
            Text = statements.Count > 3 ? "预览全文，确认后写入剪贴板；不会执行。" : "确认后写入剪贴板；不会执行。",
            FontSize = 11,
            Foreground = Palette.Faint,
            Margin = new Thickness(0, 4, 0, 8),
        };

        var text = new TextBox
        {
            Text = string.Join(Environment.NewLine, statements),
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace"),
            FontSize = 12,
            AcceptsTab = false,
        };

        var cancel = new Button { Content = "取消", MinWidth = 80 };
        cancel.Click += (_, _) => Finish(false);

        var copy = new Button { Content = "复制", MinWidth = 80 };
        copy.Click += (_, _) => Finish(true);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0),
            Children = { cancel, copy },
        };

        var body = new DockPanel { Margin = new Thickness(16, 14, 16, 14) };
        DockPanel.SetDock(actions, Dock.Bottom);
        body.Children.Add(actions);
        DockPanel.SetDock(hint, Dock.Top);
        body.Children.Add(hint);
        DockPanel.SetDock(heading, Dock.Top);
        body.Children.Add(heading);
        body.Children.Add(text);

        Content = body;
        Closed += (_, _) => Finish(false);
    }

    public Task<bool> Result => _result.Task;

    private void Finish(bool confirmed)
    {
        if (_result.TrySetResult(confirmed))
        {
            Close();
        }
    }
}
