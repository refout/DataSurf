using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 页签条容器：横向排列的按钮，选中项换底色。
/// 底色画在按钮里那层 Border 上，按钮自己始终透明：
/// Fluent 按钮的悬停/按下会给内容层刷一层背景，直接改按钮 Background 会和它互相覆盖，切换时看着像闪。
/// </summary>
internal sealed class DockTabStrip : UserControl
{
    private readonly StackPanel _items = new()
    {
        Orientation = Orientation.Horizontal,
    };

    private readonly List<Button> _buttons = new();
    private readonly List<Border> _surfaces = new();
    private readonly List<Border> _indicators = new();
    private int _selectedIndex = -1;

    public DockTabStrip()
    {
        Content = _items;
    }

    /// <summary>选中页签变化时触发，参数为新的页签下标。</summary>
    public event Action<int>? SelectedIndexChanged;

    /// <summary>点了页签上的关闭叉：参数是当时的页签序号。</summary>
    public event Action<int>? CloseRequested;

    /// <summary>页签总数。</summary>
    public int Count => _buttons.Count;

    /// <summary>调试用：第一个页签按钮的实际高度。</summary>
    internal Button? FirstButton => _buttons.Count > 0 ? _buttons[0] : null;

    /// <summary>当前选中页签下标，-1 表示无选中。</summary>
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

        // 选中态画两层：底色落在 surface 上，底部再压一条强调色细线
        var indicator = new Border
        {
            Height = 2,
            Background = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Bottom,
        };

        var stack = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(indicator, Dock.Bottom);
        stack.Children.Add(indicator);
        stack.Children.Add(row is null ? header : row);

        var surface = new Border
        {
            Background = Brushes.Transparent,
            Child = stack,
        };

        // 左右留白靠 Padding，最小高度锁住 28 px：Fluent 按钮内容决定高度，太扁会把页签压成一条
        var button = new Button
        {
            Content = surface,
            Padding = new Thickness(10, 0, 10, 0),
            MinHeight = 28,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Classes = { "tab" },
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
                // 和页签本身同一套透明样式，别在选中底色上盖出一块
                Classes = { "tab" },
            };
            ToolTip.SetTip(close, Ui.T("Close"));
            close.Click += (_, _) => CloseRequested?.Invoke(_buttons.IndexOf(button));
            row!.Children.Add(close);
        }

        var index = _buttons.Count;
        button.Click += (_, _) => Select(index, raise: true);
        _buttons.Add(button);
        _surfaces.Add(surface);
        _indicators.Add(indicator);
        _items.Children.Add(button);

        if (_selectedIndex < 0)
        {
            Select(0, raise: false);
        }

        return index;
    }

    /// <summary>移动页签位置，选中项跟着走。</summary>
    public void Move(int from, int to)
    {
        if (from < 0 || from >= _buttons.Count || to < 0 || to >= _buttons.Count || from == to)
        {
            return;
        }

        var button = _buttons[from];
        var surface = _surfaces[from];
        var indicator = _indicators[from];
        _buttons.RemoveAt(from);
        _surfaces.RemoveAt(from);
        _indicators.RemoveAt(from);
        _buttons.Insert(to, button);
        _surfaces.Insert(to, surface);
        _indicators.Insert(to, indicator);
        _items.Children.RemoveAt(from);
        _items.Children.Insert(to, button);

        if (_selectedIndex == from)
        {
            _selectedIndex = to;
        }
        else if (from < _selectedIndex && to >= _selectedIndex)
        {
            _selectedIndex--;
        }
        else if (from > _selectedIndex && to <= _selectedIndex)
        {
            _selectedIndex++;
        }

        Select(Math.Clamp(_selectedIndex, 0, _buttons.Count - 1), raise: false);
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
        _surfaces.RemoveAt(index);
        _indicators.RemoveAt(index);

        if (_selectedIndex >= _buttons.Count)
        {
            _selectedIndex = _buttons.Count - 1;
        }

        if (_buttons.Count == 0)
        {
            _selectedIndex = -1;
            return;
        }

        // 删掉的是前面的页签时，选中项整体左移，底色要跟着重画
        Select(Math.Clamp(_selectedIndex, 0, _buttons.Count - 1), raise: false);
    }

    /// <summary>切到指定页签并重画高亮；<paramref name="raise"/> 为 <see langword="true"/> 时触发选中变化事件。</summary>
    /// <param name="index">目标页签下标，越界时忽略。</param>
    /// <param name="raise">是否触发 <see cref="SelectedIndexChanged"/>。</param>
    public void Select(int index, bool raise)
    {
        if (index < 0 || index >= _buttons.Count)
        {
            return;
        }

        _selectedIndex = index;
        for (var i = 0; i < _surfaces.Count; i++)
        {
            // 只改底部细线：不刷底色、不动尺寸，切换时没有任何一像素的位移
            _surfaces[i].Background = Brushes.Transparent;
            _indicators[i].Background = i == index ? Palette.Accent : Brushes.Transparent;
        }

        if (raise)
        {
            SelectedIndexChanged?.Invoke(index);
        }
    }
}
