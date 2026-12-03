using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace DataSurf.Desktop;

/// <summary>
/// 页签条。Avalonia 12 没有独立 TabStrip（TabControl 自带内容区，FluentAvalonia 的 TabView
/// 也是「页签 + 内容」的整体容器），而工具条要单独占一行，所以这里只封一层条状容器。
/// 页签本身是库的 Button：未选中用常规样式，选中挂库自带的 accent 类，
/// 颜色、悬停、按下、焦点一律不覆盖。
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
            _buttons[i].Classes.Set("accent", i == index);
        }

        if (raise)
        {
            SelectedIndexChanged?.Invoke(index);
        }
    }
}
