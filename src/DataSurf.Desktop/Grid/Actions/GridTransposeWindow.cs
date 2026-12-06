using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Grid.Actions;
/// <summary>转置视图：原列名变行标签，原行号变列标题；只读，不写回结果。</summary>
internal sealed class GridTransposeWindow : Window
{
    private readonly string _text;

    private GridTransposeWindow(ResultGridView grid)
    {
        _text = grid.TransposeText();
        Title = "转置视图";
        Width = 860;
        Height = 560;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var summary = new TextBlock
        {
            Text = _text.Length == 0
                ? "当前结果为空"
                : "可见行 " + grid.VisibleRowCount + " · " + grid.ColumnCount + " 列 · 转置后只读",
            FontSize = 11,
            Foreground = Palette.Muted,
            Margin = new Thickness(12, 10, 12, 0),
        };

        var body = new TextBox
        {
            Text = _text,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace"),
            FontSize = 12,
            Background = Palette.Surface,
            Foreground = Palette.Text,
            Margin = new Thickness(12, 6, 12, 8),
        };

        var copy = new Button { Content = "复制" };
        copy.Click += async (_, _) => await ClipboardText.SetAsync(this, _text);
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
        DockPanel.SetDock(summary, Dock.Top);
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(summary);
        root.Children.Add(actions);
        root.Children.Add(body);
        Content = root;
    }

    public static void ShowFor(ResultGridView grid, Window owner) => new GridTransposeWindow(grid).Show(owner);

    internal static GridTransposeWindow ForTest(ResultGridView grid) => new GridTransposeWindow(grid);

    internal string TextForTest => _text;
}
