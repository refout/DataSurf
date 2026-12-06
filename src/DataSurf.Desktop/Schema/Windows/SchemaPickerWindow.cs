using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Schema.Windows;
/// <summary>
/// 选择这条连接要显示哪些 schema。DataGrip 把这项放在数据源属性的 Schemas 页签里，
/// 这里做成一个可复用的多选窗，勾选结果按连接名落到设置里。
/// </summary>
internal sealed class SchemaPickerWindow : Window
{
    private readonly List<(string Name, CheckBox Box)> _items = new();

    private SchemaPickerWindow(string connection, IReadOnlyList<string> all, IReadOnlyList<string> hidden)
    {
        Title = "选择 schema · " + connection;
        Width = 440;
        Height = 540;
        MinHeight = 360;
        CanResize = true;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var heading = new TextBlock
        {
            Text = "显示哪些 schema",
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
        };

        var hint = new TextBlock
        {
            Text = "取消勾选的 schema 不会出现在左侧结构树里，设置按连接保存。",
            FontSize = 11,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 10),
        };

        var list = new StackPanel { Spacing = 2 };
        foreach (var name in all.OrderBy(static name => name, StringComparer.OrdinalIgnoreCase))
        {
            var box = new CheckBox
            {
                Content = name,
                FontSize = 12,
                IsChecked = !hidden.Contains(name, StringComparer.OrdinalIgnoreCase),
                Margin = new Thickness(2, 1),
            };
            _items.Add((name, box));
            list.Children.Add(box);
        }

        if (_items.Count == 0)
        {
            list.Children.Add(new TextBlock
            {
                Text = "这个数据源没有可选的 schema。",
                FontSize = 12,
                Foreground = Palette.Muted,
            });
        }

        var selectAll = new CheckBox
        {
            Content = "全选",
            FontSize = 12,
            IsChecked = _items.All(static item => item.Box.IsChecked == true),
            Margin = new Thickness(2, 0, 2, 6),
        };
        selectAll.IsCheckedChanged += (_, _) =>
        {
            var value = selectAll.IsChecked == true;
            foreach (var (_, box) in _items)
            {
                box.IsChecked = value;
            }
        };

        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 80 };
        var apply = new Button { Content = "应用", IsDefault = true, MinWidth = 80 };
        cancel.Click += (_, _) => Close(null);
        apply.Click += (_, _) => Close(Collect());

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0),
            Children = { cancel, apply },
        };

        var scroll = new ScrollViewer
        {
            Content = list,
            MaxHeight = 380,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };

        var body = new DockPanel { Margin = new Thickness(18, 16, 18, 16) };
        DockPanel.SetDock(actions, Dock.Bottom);
        body.Children.Add(actions);
        body.Children.Add(new StackPanel
        {
            Children =
            {
                heading,
                hint,
                selectAll,
                new Border
                {
                    Background = Palette.Background,
                    BorderBrush = Palette.Border,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(8, 6),
                    Child = scroll,
                },
            },
        });
        Content = body;
    }

    public static Task<IReadOnlyList<string>?> ShowAsync(
        Window owner,
        string connection,
        IReadOnlyList<string> all,
        IReadOnlyList<string> hidden) =>
        new SchemaPickerWindow(connection, all, hidden).ShowDialog<IReadOnlyList<string>?>(owner);

    internal static SchemaPickerWindow ForTest(
        string connection,
        IReadOnlyList<string> all,
        IReadOnlyList<string> hidden) =>
        new(connection, all, hidden);

    private IReadOnlyList<string> Collect() =>
        _items.Where(static item => item.Box.IsChecked != true)
            .Select(static item => item.Name)
            .ToArray();
}
