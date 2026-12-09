using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Grid.Actions;
/// <summary>记录视图：把当前结果行按列纵向展开，长文本不再被列宽截断。</summary>
internal sealed partial class GridRecordWindow : Window
{
    private readonly ResultGridView _grid;
    private readonly ListBox _list = new();
    private readonly TextBlock _position = new();

    private GridRecordWindow(ResultGridView grid)
    {
        _grid = grid;
        Title = "记录视图";
        Width = 620;
        Height = 560;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        Content = BuildLayout();
        Opened += (_, _) => Refresh();
    }

    public static void ShowFor(ResultGridView grid, Window owner) => new GridRecordWindow(grid).Show(owner);


    private Control BuildLayout()
    {
        _position.FontSize = 12;
        _position.Foreground = Palette.Muted;
        _position.VerticalAlignment = VerticalAlignment.Center;

        var previous = new Button { Content = "上一行" };
        previous.Click += (_, _) =>
        {
            _grid.GoToPreviousRow();
            Refresh();
        };
        var next = new Button { Content = "下一行" };
        next.Click += (_, _) =>
        {
            _grid.GoToNextRow();
            Refresh();
        };
        var copy = new Button { Content = "复制本行" };
        copy.Click += async (_, _) =>
        {
            if (await ClipboardText.SetAsync(this, _grid.CurrentRowText()))
            {
                _position.Text = "已复制当前行";
            }
        };

        var header = new DockPanel { Margin = new Thickness(12, 12, 12, 8) };
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { previous, next, copy },
        };
        DockPanel.SetDock(actions, Dock.Right);
        header.Children.Add(actions);
        header.Children.Add(_position);

        _list.Background = Brushes.Transparent;
        _list.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<RowValue>((item, _) =>
        {
            if (item is null)
            {
                return new Panel();
            }

            return new AvaloniaGrid
            {
                ColumnDefinitions = new ColumnDefinitions("180,*"),
                Children =
                {
                    new TextBlock
                    {
                        Text = item.Column,
                        Foreground = Palette.Muted,
                        FontSize = 11,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        Margin = new Thickness(0, 2, 8, 2),
                    },
                    new TextBlock
                    {
                        [AvaloniaGrid.ColumnProperty] = 1,
                        Text = item.Value,
                        Foreground = Palette.Text,
                        FontSize = 12,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 2, 0, 2),
                    },
                },
            };
        });

        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        root.Children.Add(_list);
        return root;
    }

    private void Refresh()
    {
        var values = _grid.CurrentRowValues();
        _position.Text = "第 " + _grid.CurrentRowNumber + " 行 / 共 " + _grid.TotalRowCount + " 行 · " + values.Count + " 列";
        _list.ItemsSource = values.Select(static pair => new RowValue(pair.Column, pair.Value)).ToArray();
    }

    private sealed record RowValue(string Column, string Value);
}
