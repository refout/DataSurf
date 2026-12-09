using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Grid.Actions;
/// <summary>反向引用选择窗：列出指向当前表的子表，双击把生成的 SELECT 放进新查询页。</summary>
internal sealed partial class ReferencingWindow : Window
{
    internal sealed record Option(string Label, string Sql);

    private readonly ListBox _list = new();

    private ReferencingWindow(IReadOnlyList<Option> options)
    {
        Title = "引用当前行的表";
        Width = 520;
        Height = 460;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var hint = new TextBlock
        {
            Text = "共 " + options.Count + " 处引用 · 双击打开并执行",
            FontSize = 11,
            Foreground = Palette.Muted,
            Margin = new Thickness(12, 12, 12, 8),
        };

        _list.Background = Brushes.Transparent;
        _list.ItemsSource = options;
        _list.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<Option>((item, _) =>
        {
            if (item is null)
            {
                return new Panel();
            }

            return new StackPanel
            {
                Spacing = 2,
                Margin = new Thickness(4, 4),
                Children =
                {
                    new TextBlock
                    {
                        Text = item.Label,
                        FontSize = 12,
                        Foreground = Palette.Text,
                    },
                    new TextBlock
                    {
                        Text = item.Sql,
                        FontSize = 10,
                        Foreground = Palette.Faint,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                    },
                },
            };
        });
        _list.DoubleTapped += (_, _) =>
        {
            if (_list.SelectedItem is Option option)
            {
                Close(option.Sql);
            }
        };

        var open = new Button { Content = "打开并执行", IsDefault = true, MinWidth = 100 };
        open.Click += (_, _) =>
        {
            if (_list.SelectedItem is Option option)
            {
                Close(option.Sql);
            }
        };
        var close = new Button { Content = "取消", IsCancel = true, MinWidth = 80 };
        close.Click += (_, _) => Close(null);
        var footer = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(12, 8, 12, 12),
            Children = { close, open },
        };

        Content = new DockPanel
        {
            Children =
            {
                hint,
                footer,
                new ScrollViewer { Content = _list, Background = Brushes.Transparent },
            },
        };
        DockPanel.SetDock(hint, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
    }

    public static Task<string?> ShowAsync(Window owner, IReadOnlyList<Option> options) =>
        new ReferencingWindow(options).ShowDialog<string?>(owner);

}
