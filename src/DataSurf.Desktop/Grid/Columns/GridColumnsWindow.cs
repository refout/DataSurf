using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Grid.Columns;
/// <summary>列表面板：逐列勾选可见性，并可复制列名或列名加类型。</summary>
internal sealed class GridColumnsWindow : Window
{
    private readonly ResultGridView _grid;
    private readonly TextBlock _summary = new();
    private readonly StackPanel _rows = new();

    private GridColumnsWindow(ResultGridView grid)
    {
        _grid = grid;
        Title = "列";
        Width = 420;
        Height = 560;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Content = BuildLayout();
        Rebuild();
    }

    public static void ShowFor(ResultGridView grid, Window owner) => new GridColumnsWindow(grid).Show(owner);

    internal static GridColumnsWindow ForTest(ResultGridView grid) => new GridColumnsWindow(grid);

    private Control BuildLayout()
    {
        _summary.FontSize = 11;
        _summary.Foreground = Palette.Muted;
        _summary.Margin = new Thickness(12, 12, 12, 6);

        var showAll = new Button { Content = "全部显示" };
        showAll.Click += (_, _) =>
        {
            _grid.ShowAllColumns();
            Rebuild();
        };
        var copyNames = new Button { Content = "复制列名" };
        copyNames.Click += async (_, _) =>
        {
            if (await ClipboardText.SetAsync(this, _grid.ColumnNamesText()))
            {
                _summary.Text = "已复制 " + _grid.ColumnCount + " 个列名";
            }
        };
        var copyTypes = new Button { Content = "复制列名与类型" };
        copyTypes.Click += async (_, _) =>
        {
            if (await ClipboardText.SetAsync(this, _grid.ColumnNamesAndTypesText()))
            {
                _summary.Text = "已复制 " + _grid.ColumnCount + " 列的名称与类型";
            }
        };

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(12, 0, 12, 8),
            Children = { showAll, copyNames, copyTypes },
        };

        var root = new DockPanel();
        DockPanel.SetDock(_summary, Dock.Top);
        DockPanel.SetDock(actions, Dock.Top);
        root.Children.Add(_summary);
        root.Children.Add(actions);
        root.Children.Add(new ScrollViewer
        {
            Content = _rows,
            Margin = new Thickness(12, 0, 12, 12),
            Background = Brushes.Transparent,
        });
        return root;
    }

    private void Rebuild()
    {
        _rows.Children.Clear();
        for (var index = 0; index < _grid.ColumnCount; index++)
        {
            var captured = index;
            var check = new CheckBox
            {
                Content = _grid.ColumnNameAt(index),
                IsChecked = _grid.IsColumnVisible(index),
                FontSize = 12,
                Margin = new Thickness(0, 2, 0, 2),
            };
            check.Click += (_, _) =>
            {
                _grid.SetColumnVisible(captured, check.IsChecked == true);
                _summary.Text = "已隐藏 " + _grid.HiddenColumnCount + " 列";
            };
            var pin = new Button { Content = "固定到此列", MinWidth = 84, FontSize = 11 };
            pin.Click += (_, _) => _grid.FreezeThroughColumn(captured);
            var rowPanel = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(pin, Dock.Right);
            rowPanel.Children.Add(pin);
            rowPanel.Children.Add(check);
            _rows.Children.Add(rowPanel);
        }

        _summary.Text = "共 " + _grid.ColumnCount + " 列 · 已隐藏 " + _grid.HiddenColumnCount + " 列";
    }
}
