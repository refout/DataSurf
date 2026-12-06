using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Grid.Filtering;

/// <summary>多列排序编辑结果：按生效顺序排列的列与方向。</summary>
internal sealed record GridOrdering(IReadOnlyList<(string Column, bool Descending)> Orders);

/// <summary>
/// 多列排序对话框：对标 DataGrip “编辑排序”。每列选不排序 / 升序 / 降序，
/// 排序优先级按列在结果中的顺序；确认后外壳按该顺序生成 ORDER BY 回库重查。
/// </summary>
internal sealed class GridOrderingDialog : Window
{
    private const int None = 0;
    private const int Asc = 1;
    private const int Desc = 2;

    private readonly IReadOnlyList<string> _columns;
    private readonly ComboBox[] _directions;

    private GridOrderingDialog(IReadOnlyList<string> columns, IReadOnlyList<(string Column, bool Descending)> current)
    {
        _columns = columns;
        Title = "编辑排序";
        Width = 460;
        Height = Math.Min(560, 120 + columns.Count * 34);
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _directions = new ComboBox[columns.Count];
        var list = new StackPanel { Spacing = 6, Margin = new Thickness(16, 16, 16, 8) };
        for (var i = 0; i < columns.Count; i++)
        {
            var combo = new ComboBox
            {
                ItemsSource = new[] { "不排序", "升序 ↑", "降序 ↓" },
                SelectedIndex = None,
                MinWidth = 120,
            };
            var existing = current.FirstOrDefault(order =>
                order.Column.Equals(columns[i], StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrEmpty(existing.Column))
            {
                combo.SelectedIndex = existing.Descending ? Desc : Asc;
            }

            _directions[i] = combo;
            var row = new AvaloniaGrid { ColumnDefinitions = new ColumnDefinitions("*,140"), Height = 30 };
            var name = new TextBlock
            {
                Text = columns[i],
                FontSize = 12,
                Foreground = Palette.Text,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            AvaloniaGrid.SetColumn(name, 0);
            AvaloniaGrid.SetColumn(combo, 1);
            row.Children.Add(name);
            row.Children.Add(combo);
            list.Children.Add(row);
        }

        var ok = new Button { Content = "排序", MinWidth = 88, IsDefault = true };
        ok.Click += (_, _) => Confirm();
        var cancel = new Button { Content = "取消", MinWidth = 80, IsCancel = true };
        cancel.Click += (_, _) => Close(null);
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(16, 0, 16, 16),
            Children = { ok, cancel },
        };

        var root = new DockPanel();
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(actions);
        var scroll = new ScrollViewer { Content = list };
        root.Children.Add(scroll);
        Content = root;
    }

    public static Task<GridOrdering?> ShowAsync(
        Window owner,
        IReadOnlyList<string> columns,
        IReadOnlyList<(string Column, bool Descending)> current) =>
        new GridOrderingDialog(columns, current).ShowDialog<GridOrdering?>(owner);

    private void Confirm()
    {
        var orders = new List<(string Column, bool Descending)>();
        for (var i = 0; i < _columns.Count; i++)
        {
            var selected = _directions[i].SelectedIndex;
            if (selected is Asc or Desc)
            {
                orders.Add((_columns[i], selected == Desc));
            }
        }

        Close(new GridOrdering(orders));
    }
}
