using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;

namespace DataSurf.Desktop.Grid.Editing;

/// <summary>
/// 最大化编辑器顶部的布局/定位条：上一条/下一条、首条/末条、布局方向（底部/右侧）、
/// 隐藏已删行开关与退出。回调由宿主（网格）接入，控件本身不持有数据。
/// </summary>
internal sealed class CellMaximizedBar : StackPanel
{
    private readonly TextBlock _position = new()
    {
        FontSize = 11,
        Foreground = Palette.Muted,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(4, 0, 8, 0),
    };

    private readonly ToggleButton _hideDeleted = new()
    {
        Content = "隐藏已删行",
        FontSize = 11,
        MinHeight = 28,
    };

    private readonly Button _layout = new()
    {
        Content = "面板：右侧",
        FontSize = 11,
        MinWidth = 96,
        MinHeight = 28,
    };

    public CellMaximizedBar()
    {
        Orientation = Orientation.Horizontal;
        Spacing = 6;
        Background = Palette.SurfaceAlt;
        Margin = new Thickness(10, 4, 10, 4);

        var previous = NavButton("chevron-left", "上一条", () => Previous?.Invoke());
        var next = NavButton("chevron-right", "下一条", () => Next?.Invoke());
        var first = NavButton(null, "首条", () => First?.Invoke());
        var last = NavButton(null, "末条", () => Last?.Invoke());

        _layout.Click += (_, _) => ToggleLayout?.Invoke();
        _hideDeleted.IsCheckedChanged += (_, _) => HideDeletedToggled?.Invoke(_hideDeleted.IsChecked == true);

        var close = new Button { Content = "退出", MinHeight = 28, MinWidth = 72 };
        close.Click += (_, _) => CloseRequested?.Invoke();

        Children.Add(_position);
        Children.Add(first);
        Children.Add(previous);
        Children.Add(next);
        Children.Add(last);
        Children.Add(_layout);
        Children.Add(_hideDeleted);
        Children.Add(close);
    }

    public Action? Previous { get; set; }

    public Action? Next { get; set; }

    public Action? First { get; set; }

    public Action? Last { get; set; }

    public Action? ToggleLayout { get; set; }

    public Action<bool>? HideDeletedToggled { get; set; }

    public Action? CloseRequested { get; set; }

    public string PositionText { set => _position.Text = value; }

    public bool HideDeletedRows
    {
        set => _hideDeleted.IsChecked = value;
    }

    public bool HorizontalLayout
    {
        set => _layout.Content = value ? "面板：底部" : "面板：右侧";
    }

    private static Button NavButton(string? iconName, string label, Action handler)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (iconName is not null)
        {
            panel.Children.Add(Icons.View(iconName, 11, Palette.Muted));
        }

        panel.Children.Add(new TextBlock { Text = label, FontSize = 11, VerticalAlignment = VerticalAlignment.Center });
        var button = new Button { Content = panel, FontSize = 11, MinHeight = 28 };
        button.Click += (_, _) => handler();
        return button;
    }
}
