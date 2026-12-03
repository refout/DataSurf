using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop;

/// <summary>
/// 页签条容器：横向排列的按钮，选中项挂 accent 类。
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

    public int Count => _buttons.Count;

    /// <summary>调试用：第一个页签按钮的实际高度。</summary>
    internal Button? FirstButton => _buttons.Count > 0 ? _buttons[0] : null;

    public int SelectedIndex
    {
        get => _selectedIndex;
        set => Select(value, raise: false);
    }

    /// <summary>加一个页签。header 直接放控件，图标 + 文字、纯文字都行。</summary>
    public int Add(Control header)
    {
        // 内边距不设：Fluent 的按钮是"内容决定高度"，自己写 Padding 12,0 会把页签压到 19 高并裁掉文字
        var button = new Button
        {
            Content = header,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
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
            // 选中态只换底色与底边，不借用 FluentAvalonia 的 accent 类，避免出现系统强调色
            var selected = i == index;
            _buttons[i].Background = selected ? Palette.TabActive : Brushes.Transparent;
            _buttons[i].BorderBrush = selected ? Palette.Border : Brushes.Transparent;
            _buttons[i].BorderThickness = new Thickness(0, 0, 0, selected ? 1 : 0);
            _buttons[i].CornerRadius = new CornerRadius(4, 4, 0, 0);
        }

        if (raise)
        {
            SelectedIndexChanged?.Invoke(index);
        }
    }
}
