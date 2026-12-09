using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Grid.Filtering;
/// <summary>按列分组统计：显示每个值的行数，双击某个值就把结果过滤到该值。</summary>
internal sealed partial class GridGroupWindow : Window
{
    internal sealed record Group(string Value, int Count);

    private readonly ListBox _list = new();

    private GridGroupWindow(string column, IReadOnlyList<Group> groups)
    {
        Title = "分组统计 · " + column;
        Width = 460;
        Height = 520;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var title = new TextBlock
        {
            Text = column,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.Text,
            Margin = new Thickness(12, 12, 12, 2),
        };
        var hint = new TextBlock
        {
            Text = "共 " + groups.Count + " 个值 · 双击过滤",
            FontSize = 11,
            Foreground = Palette.Muted,
            Margin = new Thickness(12, 0, 12, 8),
        };

        _list.Background = Brushes.Transparent;
        _list.ItemsSource = groups;
        _list.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<Group>((item, _) =>
        {
            if (item is null)
            {
                return new Panel();
            }

            return new AvaloniaGrid
            {
                ColumnDefinitions = new ColumnDefinitions("*,90"),
                Margin = new Thickness(4, 2),
                Children =
                {
                    new TextBlock
                    {
                        Text = item.Value,
                        FontSize = 12,
                        Foreground = Palette.Text,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                    CountCell(item.Count),
                },
            };
        });
        _list.DoubleTapped += (_, _) =>
        {
            if (_list.SelectedItem is Group group)
            {
                Close(group.Value);
            }
        };

        var close = new Button { Content = "关闭", IsCancel = true, MinWidth = 80 };
        close.Click += (_, _) => Close(null);
        var footer = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(12, 8, 12, 12),
            Children = { close },
        };

        Content = new DockPanel
        {
            Children =
            {
                title,
                hint,
                footer,
                new ScrollViewer
                {
                    Content = _list,
                    Background = Brushes.Transparent,
                },
            },
        };
        DockPanel.SetDock(title, Dock.Top);
        DockPanel.SetDock(hint, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
    }

    private static Control CountCell(int count)
    {
        var cell = new TextBlock
        {
            Text = count.ToString(System.Globalization.CultureInfo.InvariantCulture),
            FontSize = 12,
            Foreground = Palette.Muted,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AvaloniaGrid.SetColumn(cell, 1);
        return cell;
    }

    public static Task<string?> ShowAsync(Window owner, string column, IReadOnlyList<Group> groups) =>
        new GridGroupWindow(column, groups).ShowDialog<string?>(owner);

}
