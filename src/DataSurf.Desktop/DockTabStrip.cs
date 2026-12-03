using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace DataSurf.Desktop;

/// <summary>
/// 页签条。以前结果区和编辑区各拼一套 Border + TextBlock，悬停、焦点、键盘切换全没有；
/// 现在统一成一个控件：每个页签是真正的 Button（拿到 hover/pressed/focus 与键盘），
/// 选中态用类切换，高度、内边距、字号只在这里定义一次。
/// Avalonia 12 没有独立的 TabStrip，TabControl 又会自带一块内容区，
/// 而我们的页签条右边还要挂统计和加号，所以自己封一层是必要的。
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
            Theme = (ControlTheme)Application.Current!.FindResource("DockTab")!,
            Content = header,
            Height = Tokens.Tab,
            Padding = new Thickness(12, 0),
            MinHeight = 0,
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
            _buttons[i].Classes.Set("selected", i == index);
        }

        if (raise)
        {
            SelectedIndexChanged?.Invoke(index);
        }
    }
}
