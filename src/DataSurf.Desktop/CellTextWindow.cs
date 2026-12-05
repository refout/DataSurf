using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop;

/// <summary>单元格最大化：长文本按窗口宽度换行，只读，复制走系统剪贴板。</summary>
internal sealed class CellTextWindow : Window
{
    private readonly string _text;

    private CellTextWindow(string title, string text)
    {
        _text = text;
        Title = title;
        Width = 760;
        Height = 560;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var body = new TextBox
        {
            Text = text,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace"),
            FontSize = 12,
            Background = Palette.Surface,
            Foreground = Palette.Text,
            Margin = new Thickness(12),
        };

        var copy = new Button { Content = "复制" };
        copy.Click += async (_, _) =>
        {
            await ClipboardText.SetAsync(this, _text);
        };
        var close = new Button { Content = "关闭", IsCancel = true };
        close.Click += (_, _) => Close();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(12, 0, 12, 12),
            Children = { copy, close },
        };

        var root = new DockPanel();
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(actions);
        root.Children.Add(body);
        Content = root;
    }

    public static void ShowFor(string column, int row, string text, Window owner) =>
        new CellTextWindow("单元格 · " + column + " · 第 " + row + " 行", text).Show(owner);
}
