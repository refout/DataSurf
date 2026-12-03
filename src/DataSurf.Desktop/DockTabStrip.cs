using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop;

/// <summary>
/// 页签条。Avalonia 12 没有独立 TabStrip（TabControl 自带内容区，FluentAvalonia 的 TabView
/// 也是「页签 + 内容」的整体容器），而 DataGrip 的页签条下面是单独一条工具条，
/// 所以这里只封一层条状容器，页签本身仍是库的 Button：
/// 悬停、按下、焦点、键盘切换都由库的模板给，我们只声明宽度、内边距和选中配色。
/// </summary>
internal sealed class DockTabStrip : UserControl
{
    private readonly StackPanel _items = new()
    {
        Orientation = Orientation.Horizontal,
        VerticalAlignment = VerticalAlignment.Bottom,
    };

    private readonly List<Button> _buttons = new();
    private int _selectedIndex = -1;

    public DockTabStrip()
    {
        Content = _items;
        VerticalAlignment = VerticalAlignment.Bottom;
    }

    public event Action<int>? SelectedIndexChanged;

    public int Count => _buttons.Count;

    public int SelectedIndex
    {
        get => _selectedIndex;
        set => Select(value, raise: false);
    }

    /// <summary>加一个页签。header 直接放控件，图标 + 文字、纯文字都行。</summary>
    public int Add(Control header)
    {
        var button = new Button
        {
            Content = header,
            Height = Tokens.Tab,
            MinHeight = 0,
            Padding = new Thickness(12, 0),
            CornerRadius = new CornerRadius(3, 3, 0, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            BorderBrush = Brushes.Transparent,
            FontSize = 12,
            Foreground = Palette.Muted,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };

        // 悬停只改底色，选中态仍然是 Select 里那一档，两者不打架
        button.PointerEntered += (_, _) =>
        {
            if (!button.Classes.Contains("selected"))
            {
                button.Background = Palette.TabHover;
            }
        };
        button.PointerExited += (_, _) =>
        {
            if (!button.Classes.Contains("selected"))
            {
                button.Background = Brushes.Transparent;
            }
        };

        var index = _buttons.Count;
        button.Click += (_, _) => Select(index, raise: true);
        _buttons.Add(button);
        _items.Children.Add(button);

        if (_selectedIndex < 0)
        {
            Select(0, raise: false);
        }

        return index;
    }

    public void Select(int index, bool raise)
    {
        if (index < 0 || index >= _buttons.Count)
        {
            return;
        }

        _selectedIndex = index;
        for (var i = 0; i < _buttons.Count; i++)
        {
            var selected = i == index;
            _buttons[i].Classes.Set("selected", selected);
            _buttons[i].Background = selected ? Palette.TabActive : Brushes.Transparent;
            _buttons[i].BorderBrush = Brushes.Transparent;
            _buttons[i].Foreground = selected ? Palette.TextStrong : Palette.Muted;
        }

        if (raise)
        {
            SelectedIndexChanged?.Invoke(index);
        }
    }
}
