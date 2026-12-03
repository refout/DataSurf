using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop;

/// <summary>
/// 页签条容器：横向排列的按钮，选中项换底色与底边。
/// </summary>
internal sealed class DockTabStrip : UserControl
{
    private readonly StackPanel _items = new()
    {
        Orientation = Orientation.Horizontal,
    };

    private readonly List<Button> _buttons = new();
    private int _selectedIndex = -1;

    public DockTabStrip()
    {
        Content = _items;
    }

    public event Action<int>? SelectedIndexChanged;

    /// <summary>点了页签上的关闭叉：参数是当时的页签序号。</summary>
    public event Action<int>? CloseRequested;

    public int Count => _buttons.Count;

    /// <summary>调试用：第一个页签按钮的实际高度。</summary>
    internal Button? FirstButton => _buttons.Count > 0 ? _buttons[0] : null;

    public int SelectedIndex
    {
        get => _selectedIndex;
        set => Select(value, raise: false);
    }

    /// <summary>加一个页签。header 直接放控件，图标 + 文字、纯文字都行。</summary>
    public int Add(Control header, bool closable = false)
    {
        var row = closable
            ? new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { header },
            }
            : null;

        // 左右留白靠 Padding，最小高度锁住 30：Fluent 按钮内容决定高度，太扁会把页签压成一条
        var button = new Button
        {
            Content = row is null ? header : row,
            Padding = new Thickness(10, 0, 10, 0),
            MinHeight = 30,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };

        if (closable)
        {
            var close = new Button
            {
                Content = Icons.View("close", 12, Palette.Faint),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(4, 0, 4, 0),
                MinHeight = 0,
                VerticalAlignment = VerticalAlignment.Center,
            };
            ToolTip.SetTip(close, "关闭");
            close.Click += (_, _) => CloseRequested?.Invoke(_buttons.IndexOf(button));
            row!.Children.Add(close);
        }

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

    /// <summary>去掉一个页签；调用方负责把对应内容也撤掉。</summary>
    public void Remove(int index)
    {
        if (index < 0 || index >= _buttons.Count)
        {
            return;
        }

        _items.Children.Remove(_buttons[index]);
        _buttons.RemoveAt(index);
        if (_selectedIndex >= _buttons.Count)
        {
            _selectedIndex = _buttons.Count - 1;
        }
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
            // 选中态只换底色：不设边框、不改厚度，切换时不会有任何一像素的位移与重排
            var selected = i == index;
            _buttons[i].Background = selected ? Palette.TabActive : Brushes.Transparent;
        }

        if (raise)
        {
            SelectedIndexChanged?.Invoke(index);
        }
    }
}
