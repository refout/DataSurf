using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 页签条容器：横向排列的按钮，选中项换底色；宽度放不下的页签收进右侧溢出下拉。
/// 底色画在按钮里那层 Border 上，按钮自己始终透明：
/// Fluent 按钮的悬停/按下会给内容层刷一层背景，直接改按钮 Background 会和它互相覆盖，切换时看着像闪。
/// </summary>
internal sealed class DockTabStrip : UserControl
{
    private readonly TabItemsPanel _items = new();
    private readonly MenuFlyout _overflowFlyout = new();
    private readonly Button _overflowButton;

    private readonly List<Button> _buttons = new();
    private readonly List<Border> _surfaces = new();
    private readonly List<Border> _indicators = new();
    private readonly List<Control> _headers = new();
    private int _selectedIndex = -1;

    public DockTabStrip()
    {
        _overflowButton = new Button
        {
            Classes = { "tab", "tab-overflow" },
            Content = Icons.View("chevron-down", Tokens.Icon, Palette.Muted),
            Flyout = _overflowFlyout,
            IsVisible = false,
        };
        DockPanel.SetDock(_overflowButton, Dock.Right);

        var root = new DockPanel();
        root.Children.Add(_overflowButton);
        root.Children.Add(_items);
        Content = root;

        _items.OverflowStateChanged += RebuildOverflowFlyout;
    }

    /// <summary>选中页签变化时触发，参数为新的页签下标。</summary>
    public event Action<int>? SelectedIndexChanged;

    /// <summary>点了页签上的关闭叉：参数是当时的页签序号。</summary>
    public event Action<int>? CloseRequested;

    /// <summary>页签总数。</summary>
    public int Count => _buttons.Count;

    /// <summary>调试用：第一个页签按钮的实际高度。</summary>
    internal Button? FirstButton => _buttons.Count > 0 ? _buttons[0] : null;

    /// <summary>放不下、收进溢出下拉的页签数量。</summary>
    internal int HiddenCount => _items.HiddenCount;

    /// <summary>放不下、收进溢出下拉的页签下标（按顺序）。</summary>
    internal IReadOnlyList<int> HiddenIndexes => _items.HiddenIndexes;

    /// <summary>溢出下拉浮层：条目对应隐藏页签，点击切到对应页签。</summary>
    internal MenuFlyout OverflowFlyout => _overflowFlyout;

    /// <summary>当前选中页签下标，-1 表示无选中。</summary>
    public int SelectedIndex
    {
        get => _selectedIndex;
        set => Select(value, raise: false);
    }

    /// <summary>加一个页签。header 直接放控件，图标 + 文字、纯文字都行。</summary>
    public int Add(Control header, bool closable = false)
    {
        ApplyMaxWidth(header);

        StackPanel? row = null;
        if (closable)
        {
            row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = Tokens.Space3,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { header },
            };
        }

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
        stack.Children.Add(row ?? header);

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
            MinHeight = Tokens.TabHeight,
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
                Classes = { "tab", "tab-close" },
                Content = Icons.View("close", Tokens.TabCloseIconSize, Palette.Faint),
                MinHeight = 0,
                VerticalAlignment = VerticalAlignment.Center,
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
        _headers.Add(header);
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
        var header = _headers[from];
        _buttons.RemoveAt(from);
        _surfaces.RemoveAt(from);
        _indicators.RemoveAt(from);
        _headers.RemoveAt(from);
        _buttons.Insert(to, button);
        _surfaces.Insert(to, surface);
        _indicators.Insert(to, indicator);
        _headers.Insert(to, header);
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
        _items.Forget(_buttons[index]);
        _buttons.RemoveAt(index);
        _surfaces.RemoveAt(index);
        _indicators.RemoveAt(index);
        _headers.RemoveAt(index);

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
    /// <param name="raise">是否触发 <see cref="SelectedIndexChanged"/> 事件。</param>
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

    /// <summary>取指定页签的关闭钮；越界返回 <see langword="null"/>。</summary>
    internal Button? CloseButtonAt(int index)
    {
        if (index < 0 || index >= _buttons.Count)
        {
            return null;
        }

        return _buttons[index].GetVisualDescendants()
            .OfType<Button>()
            .FirstOrDefault(button => button.Classes.Contains("tab-close"));
    }

    /// <summary>取指定页签的头部控件；越界返回 <see langword="null"/>。</summary>
    internal Control? HeaderAt(int index) =>
        index >= 0 && index < _headers.Count ? _headers[index] : null;

    private static void ApplyMaxWidth(Control header)
    {
        if (header is TextBlock text)
        {
            text.MaxWidth = Tokens.TabMaxWidth;
            text.TextTrimming = TextTrimming.CharacterEllipsis;
            return;
        }

        header.MaxWidth = Tokens.TabMaxWidth;
    }

    private void RebuildOverflowFlyout()
    {
        _overflowFlyout.Items.Clear();
        foreach (var index in _items.HiddenIndexes)
        {
            var captured = index;
            var item = new MenuItem { Header = TitleOf(_headers[captured]) };
            item.Click += (_, _) => Select(captured, raise: true);
            _overflowFlyout.Items.Add(item);
        }

        _overflowButton.IsVisible = _items.HiddenCount > 0;
    }

    private static string TitleOf(Control header)
    {
        if (header is TextBlock direct && !string.IsNullOrEmpty(direct.Text))
        {
            return direct.Text;
        }

        var texts = header.GetVisualDescendants()
            .OfType<TextBlock>()
            .Select(text => text.Text)
            .Where(text => !string.IsNullOrEmpty(text));
        return string.Join(" ", texts);
    }

    /// <summary>
    /// 页签横向排布面板：按可用宽度放下能容纳的页签，放不下的置隐合并进溢出下拉。
    /// 几何来自真实 Measure/Arrange 后的 DesiredSize/Bounds，不读控件声明值。
    /// </summary>
    private sealed class TabItemsPanel : Panel
    {
        private readonly List<int> _hidden = new();
        private readonly Dictionary<Control, double> _naturalWidth = new();

        /// <summary>排布完成后触发，供外层刷新溢出下拉条目与入口可见性。</summary>
        public event Action? OverflowStateChanged;

        /// <summary>放不下、被置隐的页签数量。</summary>
        public int HiddenCount => _hidden.Count;

        /// <summary>放不下、被置隐的页签下标（按顺序）。</summary>
        public IReadOnlyList<int> HiddenIndexes => _hidden;

        /// <summary>丢弃已移除页签的自然宽度缓存，避免字典随关闭滞留。</summary>
        internal void Forget(Control child) => _naturalWidth.Remove(child);

        protected override Size MeasureOverride(Size availableSize)
        {
            double width = 0;
            double height = 0;
            foreach (var child in Children)
            {
                // 宽度按无限约束量出自然内容宽（受 MaxWidth 收口），缓存起来；
                // 置隐子项的 DesiredSize 会归零，排布不能直接读它，否则会来回振荡。
                child.Measure(new Size(double.PositiveInfinity, availableSize.Height));
                var natural = child.DesiredSize.Width;
                if (natural > 0)
                {
                    _naturalWidth[child] = natural;
                }

                width += _naturalWidth.TryGetValue(child, out var cached) ? cached : natural;
                height = Math.Max(height, child.DesiredSize.Height);
            }

            return new Size(width, height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            _hidden.Clear();
            double x = 0;
            for (var i = 0; i < Children.Count; i++)
            {
                var child = Children[i];
                var width = _naturalWidth.TryGetValue(child, out var cached) ? cached : child.DesiredSize.Width;
                if (x + width <= finalSize.Width + 0.5)
                {
                    child.IsVisible = true;
                    child.Arrange(new Rect(x, 0, width, finalSize.Height));
                    x += width;
                }
                else
                {
                    child.IsVisible = false;
                    _hidden.Add(i);
                }
            }

            OverflowStateChanged?.Invoke();
            return new Size(Math.Min(x, finalSize.Width), finalSize.Height);
        }
    }
}
