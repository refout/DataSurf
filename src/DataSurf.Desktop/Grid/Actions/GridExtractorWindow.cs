using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Grid.Actions;
/// <summary>提取器视图：一行数据按“列 = 值”纵向展开，可逐行翻阅并整块复制。</summary>
internal sealed class GridExtractorWindow : Window
{
    private readonly string[] _columns;
    private readonly IReadOnlyList<string[]> _rows;
    private readonly TextBlock _label = new();
    private readonly TextBox _body = new();
    private int _index;

    private GridExtractorWindow(string title, string[] columns, IReadOnlyList<string[]> rows, int index)
    {
        _columns = columns;
        _rows = rows;
        _index = Math.Clamp(index, 0, Math.Max(0, rows.Count - 1));
        Title = "提取器 · " + title;
        Width = 640;
        Height = 560;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _body.IsReadOnly = true;
        _body.AcceptsReturn = true;
        _body.TextWrapping = TextWrapping.NoWrap;
        _body.FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace");
        _body.FontSize = 12;
        _body.Background = Palette.Surface;
        _body.Foreground = Palette.Text;
        _body.Margin = new Thickness(12);

        var prev = new Button { Content = "上一行" };
        prev.Click += (_, _) => Move(-1);
        var next = new Button { Content = "下一行" };
        next.Click += (_, _) => Move(1);
        var copy = new Button { Content = "复制全部" };
        copy.Click += async (_, _) => await ClipboardText.SetAsync(this, _body.Text ?? string.Empty);
        var close = new Button { Content = "关闭", IsCancel = true };
        close.Click += (_, _) => Close();

        _label.VerticalAlignment = VerticalAlignment.Center;
        _label.Foreground = Palette.Muted;
        _label.FontSize = 11;

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 12, 0),
            Children = { prev, next, _label },
        };
        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { copy, close },
        };
        var bar = new DockPanel { Margin = new Thickness(12, 8, 12, 10), Height = 30 };
        DockPanel.SetDock(right, Dock.Right);
        bar.Children.Add(right);
        bar.Children.Add(actions);

        var root = new DockPanel();
        DockPanel.SetDock(bar, Dock.Bottom);
        root.Children.Add(bar);
        root.Children.Add(_body);
        Content = root;

        Render();
    }

    private void Move(int delta)
    {
        if (_rows.Count == 0)
        {
            return;
        }

        _index = Math.Clamp(_index + delta, 0, _rows.Count - 1);
        Render();
    }

    private void Render()
    {
        if (_rows.Count == 0)
        {
            _body.Text = "没有可展示的行";
            _label.Text = "0 / 0";
            return;
        }

        var values = _rows[_index];
        _body.Text = string.Join("\n", _columns.Select((column, position) =>
            column + " = " + (position < values.Length ? values[position] : string.Empty)));
        _label.Text = (_index + 1) + " / " + _rows.Count;
    }

    internal string SummaryForTest =>
        "EXTRACTOR row=" + (_index + 1) + "/" + _rows.Count
        + " cols=" + _columns.Length
        + " first=" + (_columns.Length > 0 ? _columns[0] : "-");

    public static void ShowFor(
        Window owner,
        string title,
        string[] columns,
        IReadOnlyList<string[]> rows,
        int index) =>
        new GridExtractorWindow(title, columns, rows, index).Show(owner);

    internal static GridExtractorWindow ForTest(
        string title,
        string[] columns,
        IReadOnlyList<string[]> rows,
        int index = 0) =>
        new GridExtractorWindow(title, columns, rows, index);
}
